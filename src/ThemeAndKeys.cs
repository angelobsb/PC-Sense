using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Reflection;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace NitroControleLite {
    enum ThemePreference { Dark, Light, Automatic }
    static class ThemeSettings {
        const string AppKey=@"HKEY_CURRENT_USER\Software\NitroSense Lite";
        const string WindowsKey=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public static ThemePreference Load(){
            try {
                object value=Registry.GetValue(AppKey,"Theme","Dark");
                string name=value as string;
                if(name=="Light")return ThemePreference.Light;
                if(name=="Automatic")return ThemePreference.Automatic;
            } catch { }
            return ThemePreference.Dark;
        }
        public static bool WindowsIsLight(bool fallback){
            try {
                object value=Registry.GetValue(WindowsKey,"AppsUseLightTheme",1);
                if(value is int)return (int)value!=0;
                // Missing personalization key: Windows' default app theme is light.
                if(value==null)return true;
            } catch { }
            return fallback;
        }
    }
    // Only menus owned by the application; native Windows dialogs keep their OS appearance.
    sealed class ThemeMenuColors : ProfessionalColorTable {
        public override Color ToolStripDropDownBackground {get{return NitroTheme.Surface;}}
        public override Color ImageMarginGradientBegin {get{return NitroTheme.Surface;}}
        public override Color ImageMarginGradientMiddle {get{return NitroTheme.Surface;}}
        public override Color ImageMarginGradientEnd {get{return NitroTheme.Surface;}}
        public override Color MenuBorder {get{return NitroTheme.Edge;}}
        public override Color MenuItemBorder {get{return NitroTheme.Edge;}}
        public override Color MenuItemSelected {get{return NitroTheme.Hover;}}
        public override Color MenuItemSelectedGradientBegin {get{return NitroTheme.Hover;}}
        public override Color MenuItemSelectedGradientEnd {get{return NitroTheme.Hover;}}
        public override Color CheckBackground {get{return NitroTheme.Hover;}}
        public override Color CheckSelectedBackground {get{return NitroTheme.Pressed;}}
        public override Color CheckPressedBackground {get{return NitroTheme.Pressed;}}
        public override Color SeparatorDark {get{return NitroTheme.Edge;}}
        public override Color SeparatorLight {get{return NitroTheme.Surface;}}
    }
    sealed class ThemeMenuRenderer : ToolStripProfessionalRenderer {
        public ThemeMenuRenderer():base(new ThemeMenuColors()){RoundedEdges=false;}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            e.TextColor=e.Item.Enabled?NitroTheme.Text:NitroTheme.DisabledText;base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
            e.ArrowColor=e.Item.Enabled?NitroTheme.Text:NitroTheme.DisabledText;base.OnRenderArrow(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){
            Rectangle r=e.ImageRectangle;if(r.Width<8||r.Height<8)return;using(var p=new Pen(NitroTheme.Text,2)){
                e.Graphics.DrawLines(p,new[]{new Point(r.Left+3,r.Top+r.Height/2),new Point(r.Left+r.Width/2-1,r.Bottom-4),new Point(r.Right-3,r.Top+4)});
            }
        }
    }

    // Passive Raw Input subscription for the Acer launch key only.
    // No hooks, key suppression, text conversion, polling or general key logging.
    static class NitroKeyInput {
        internal const int InputMessage=0x00FF;
        const ushort NitroScan=0x75, BreakFlag=1, ExtendedFlag=2;
        const uint InputSink=0x100, Remove=1, RidInput=0x10000003, KeyboardType=1;
        [StructLayout(LayoutKind.Sequential)] struct Device {
            public ushort UsagePage,Usage;
            public uint Flags;
            public IntPtr Target;
        }
        [StructLayout(LayoutKind.Sequential)] struct Header {
            public uint Type,Size;
            public IntPtr Device,WParam;
        }
        [StructLayout(LayoutKind.Sequential)] struct Packet {
            public Header Header;
            public ushort MakeCode,Flags,Reserved,VKey;
            public uint Message,ExtraInformation;
            public uint Padding1,Padding2; // full RAWINPUT union
        }
        static readonly uint HeaderSize=(uint)Marshal.SizeOf(typeof(Header));
        static readonly uint PacketSize=(uint)Marshal.SizeOf(typeof(Packet));
        [DllImport("user32.dll",SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
        [DllImport("user32.dll",SetLastError=true)]
        static extern uint GetRawInputData(IntPtr input,uint command,ref Packet packet,ref uint size,uint headerSize);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal static bool LayoutSupported() {
            return HeaderSize==(IntPtr.Size==8?24u:16u) &&
                Marshal.OffsetOf(typeof(Packet),"MakeCode").ToInt32()==(int)HeaderSize &&
                PacketSize>=HeaderSize+16;
        }
        internal static bool Register(IntPtr target,bool enable) {
            if(!LayoutSupported())return false;
            var device=new Device {UsagePage=1,Usage=6,Flags=enable?InputSink:Remove,Target=enable?target:IntPtr.Zero};
            return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(Device)));
        }
        internal static bool NewPress(ushort scan,ushort flags,double now,ref double lastEvent) {
            // Some Nitro keyboards report E0 75; RI_KEY_E0 is independent of RI_KEY_BREAK.
            if(scan!=NitroScan || (flags & ~(BreakFlag | ExtendedFlag))!=0)return false;
            if((flags & BreakFlag)!=0){lastEvent=-1;return false;}
            // Handle auto-repeat and keyboards that omit a release event.
            bool fresh=lastEvent<0 || now-lastEvent>=1.5;
            lastEvent=now;
            return fresh;
        }
        internal static bool Read(IntPtr input,double now,ref double lastEvent) {
            var packet=new Packet();
            uint size=PacketSize;
            uint read=GetRawInputData(input,RidInput,ref packet,ref size,HeaderSize);
            if(read==UInt32.MaxValue || read<HeaderSize+16 || read>PacketSize ||
                packet.Header.Type!=KeyboardType || packet.Header.Size!=read)return false;
            if(!NewPress(packet.MakeCode,packet.Flags,now,ref lastEvent))return false;
            // Leave modifier combinations (including the OEM overlay shortcut) alone.
            bool plain=!Down(0x10)&&!Down(0x11)&&!Down(0x12)&&!Down(0x5B)&&!Down(0x5C);
            DiagnosticLog.Write("NITRO_KEY","Candidato 0x75; flags=0x"+packet.Flags.ToString("X")+
                (plain?"; aceito":"; ignorado por modificador"));
            return plain;
        }
        static bool Down(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
    }

}
