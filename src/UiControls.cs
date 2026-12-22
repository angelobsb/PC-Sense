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
    sealed class BufferedPanel : Panel {
        public BufferedPanel() { DoubleBuffered = true; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }
    }
    sealed class BufferedTable : TableLayoutPanel {
        public BufferedTable() { DoubleBuffered = true; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }
    }
    static class RoundedGeometry {
        public static GraphicsPath Path(RectangleF r,float radius) {
            var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(d<=1){p.AddRectangle(r);return p;}
            p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        public static void Apply(Control c,float radius) {
            if(c.Width<2||c.Height<2)return;
            using(var path=Path(new RectangleF(0,0,c.Width,c.Height),radius)){
                Region previous=c.Region;c.Region=new Region(path);if(previous!=null)previous.Dispose();
            }
        }
    }
    sealed class FluentLogo : Control {
        public FluentLogo(){AccessibleName="NitroSense Lite";SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent==null?NitroTheme.Surface:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            float d=Math.Min(Width,Height);if(d<4)return;
            using(var path=RoundedGeometry.Path(new RectangleF((Width-d)/2,(Height-d)/2,d,d),8*d/36))
            using(var b=new SolidBrush(NitroTheme.Primary))g.FillPath(b,path);
            GraphicsState state=g.Save();g.TranslateTransform((Width-d)/2,(Height-d)/2);g.ScaleTransform(d/36,d/36);
            using(var p=new Pen(Color.White,1.8f)){p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                g.DrawPolygon(p,new[]{new PointF(18,8),new PointF(26,12.5f),new PointF(26,23.5f),new PointF(18,28),new PointF(10,23.5f),new PointF(10,12.5f)});
                g.DrawLine(p,18,14,18,22);g.DrawLine(p,14.5f,16,21.5f,20);g.DrawLine(p,21.5f,16,14.5f,20);
            }g.Restore(state);
        }
    }
    sealed class RoundedPanel : Panel {
        public RoundedPanel(){DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);}
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);RoundedGeometry.Apply(this,12);}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Width<3||Height<3)return;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=RoundedGeometry.Path(new RectangleF(.5f,.5f,Width-1,Height-1),12))using(var pen=new Pen(NitroTheme.Edge))e.Graphics.DrawPath(pen,path);}
    }
    static class Glyphs {
        public static void Draw(Graphics g,string key,Color color,float x,float y,float size){
            GraphicsState state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/20,size/20);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.5f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                if(key=="home"){g.DrawLines(p,new[]{new PointF(2,9),new PointF(10,2),new PointF(18,9)});g.DrawLines(p,new[]{new PointF(4,8),new PointF(4,18),new PointF(8,18),new PointF(8,12),new PointF(12,12),new PointF(12,18),new PointF(16,18),new PointF(16,8)});}
                else if(key=="close"){g.DrawLine(p,4,4,16,16);g.DrawLine(p,16,4,4,16);}
                else if(key=="settings"){
                    // Eight short, broad teeth; rounded joins and a circular bore.
                    p.Width=1.65f;
                    using(var gear=new GraphicsPath()){
                        var points=new System.Collections.Generic.List<PointF>();
                        for(int tooth=0;tooth<8;tooth++){
                            float[] offsets={-22.5f,-13f,-10f,10f,13f,22.5f};
                            for(int j=0;j<offsets.Length;j++){
                                double a=(tooth*45+offsets[j]-90)*Math.PI/180;
                                float radius=j==2||j==3?8.6f:6.45f;
                                points.Add(new PointF(10+radius*(float)Math.Cos(a),10+radius*(float)Math.Sin(a)));
                            }
                        }
                        gear.AddPolygon(points.ToArray());g.DrawPath(p,gear);
                    }
                    g.DrawEllipse(p,7,7,6,6);
                }
                else if(key=="speed"){g.DrawArc(p,2,4,16,15,180,180);g.DrawLine(p,10,12,15,7);g.DrawEllipse(p,9,11,2,2);g.DrawLine(p,3,13,17,13);}
                else if(key=="battery"){g.DrawRectangle(p,2,5,14,10);g.DrawLine(p,18,8,18,12);g.DrawLines(p,new[]{new PointF(9,7),new PointF(7,10),new PointF(11,10),new PointF(9,13)});}
                else if(key=="keyboard"){g.DrawRectangle(p,1.5f,4,17,12);for(int i=0;i<4;i++)for(int j=0;j<2;j++)g.DrawLine(p,4+i*3.5f,7+j*3,5+i*3.5f,7+j*3);g.DrawLine(p,5,13,15,13);}
                else if(key=="fan"){g.DrawEllipse(p,8,8,4,4);for(int i=0;i<3;i++){GraphicsState blade=g.Save();g.TranslateTransform(10,10);g.RotateTransform(i*120);g.DrawBezier(p,0,-2,-6,-9,7,-12,3,-3);g.Restore(blade);}}
                else if(key=="cpu"){g.DrawRectangle(p,5,5,10,10);g.DrawRectangle(p,8,8,4,4);for(int i=7;i<=13;i+=3){g.DrawLine(p,i,2,i,5);g.DrawLine(p,i,15,i,18);g.DrawLine(p,2,i,5,i);g.DrawLine(p,15,i,18,i);}}
                else if(key=="gpu"){g.DrawRectangle(p,2,4,15,12);g.DrawEllipse(p,5,7,6,6);g.DrawLine(p,18,7,18,13);g.DrawLine(p,2,17,15,17);}
                else if(key=="ram"){g.DrawRectangle(p,1,5,18,10);for(int i=0;i<3;i++)g.DrawRectangle(p,3+i*5,7,4,5);for(int i=3;i<18;i+=3)g.DrawLine(p,i,15,i,17);}
                else if(key=="network"){g.DrawArc(p,1,3,18,15,225,90);g.DrawArc(p,4,7,12,11,225,90);g.DrawArc(p,7,11,6,6,225,90);g.DrawEllipse(p,9.5f,15,1,1);}
                else if(key=="temperature"){g.DrawLine(p,10,3,10,12);g.DrawEllipse(p,7,11,6,6);g.DrawLine(p,7,4,7,11);g.DrawLine(p,13,4,13,11);g.DrawArc(p,7,1,6,6,180,180);}
                else {g.DrawLines(p,new[]{new PointF(1,11),new PointF(5,11),new PointF(8,4),new PointF(12,16),new PointF(15,9),new PointF(19,9)});}
            }g.Restore(state);
        }
    }
    sealed class DashboardNavButton : Button {
        readonly string glyph;
        public DashboardNavButton(string glyph){this.glyph=glyph;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaint(PaintEventArgs e){
            Color fill=Enabled&&ClientRectangle.Contains(PointToClient(System.Windows.Forms.Cursor.Position))?FlatAppearance.MouseOverBackColor:BackColor;
            e.Graphics.Clear(Parent==null?NitroTheme.Surface:Parent.BackColor);
            if(Width<4||Height<4)return;
            using(var path=RoundedGeometry.Path(new RectangleF(1,1,Width-2,Height-2),6))
            using(var brush=new SolidBrush(fill))e.Graphics.FillPath(brush,path);
            float scale=e.Graphics.DpiX/96f;
            Color fore=Enabled?ForeColor:NitroTheme.DisabledText;
            Glyphs.Draw(e.Graphics,glyph,fore,8*scale,(Height-17*scale)/2,17*scale);
            int x=(int)Math.Round(32*scale);
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(x,0,Math.Max(0,Width-x-4),Height),fore,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(2,2,Width-4,Height-4));
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    }
    sealed class IconHeading : Label {
        readonly string glyph;
        public IconHeading(string key){glyph=key;Padding=new Padding(27,0,0,0);}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);float sc=e.Graphics.DpiX/96f;float size=18*sc;Glyphs.Draw(e.Graphics,glyph,ForeColor,2*sc,(Height-size)/2,size);}
    }
    // Windows-style switch. AutoCheck is disabled: the visible state comes only
    // from the confirmed hardware state (or the monitoring controller).
    sealed class WindowsSwitch : CheckBox {
        public WindowsSwitch() {
            AutoCheck = false; ThreeState = true; CheckState = CheckState.Indeterminate;
            AccessibleRole = AccessibleRole.CheckButton; TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        public bool Compact {get;set;}
        bool pending;
        public void SetConfirmed(bool? state, bool available, bool applying=false) {
            if(pending!=applying){pending=applying;Invalidate();}
            CheckState next = !state.HasValue ? CheckState.Indeterminate : state.Value ? CheckState.Checked : CheckState.Unchecked;
            if(CheckState != next) { CheckState = next; Invalidate(); }
            if(Enabled != available) { Enabled = available; Invalidate(); }
            Cursor desired = available ? Cursors.Hand : Cursors.Default;
            if(Cursor != desired) Cursor = desired;
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Compact&&Parent!=null?Parent.BackColor:BackColor);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool known = CheckState != CheckState.Indeterminate;
            bool on = CheckState == CheckState.Checked;
            float scale = e.Graphics.DpiX / 96f;
            int w = Math.Min((int)Math.Round((Compact?36:44)*scale), Math.Max(2,Width-(Compact?0:8)));
            int h = Math.Min((int)Math.Round((Compact?20:24)*scale), Math.Max(2,Height-(Compact?0:8)));
            if(w < h || h < 8 || Height < 10) return;
            int x = Compact?(Width-w)/2:Width-w-5, y = (Height-h)/2;
            Color track = on ? (Compact||Enabled ? NitroTheme.SwitchOn : NitroTheme.SwitchOnDisabled) : NitroTheme.SwitchOff;
            Color edge = on ? track : NitroTheme.SwitchOffEdge;
            using(var path = new System.Drawing.Drawing2D.GraphicsPath()) {
                path.AddArc(x,y,h,h,90,180); path.AddArc(x+w-h,y,h,h,270,180); path.CloseFigure();
                using(var brush = new SolidBrush(track)) e.Graphics.FillPath(brush,path);
                using(var pen = new Pen(edge,Math.Max(1f,scale))) e.Graphics.DrawPath(pen,path);
            }
            int pad=Math.Max(1,(int)Math.Round((Compact?2:4)*scale)), d=Math.Max(1,h-2*pad);
            int kx = !known ? x+(w-d)/2 : on ? x+w-pad-d : x+pad;
            using(var thumb = new SolidBrush(Compact&&known?Color.White:NitroTheme.SwitchThumb(on,known))) e.Graphics.FillEllipse(thumb,kx,y+pad,d,d);
            string caption = pending ? "Aguarde" : !known ? "Indefinido" : on ? "Ligado" : "Desligado";
            AccessibleDescription=caption+(!Enabled&&known?" · edição bloqueada":"");
            if(!Compact)TextRenderer.DrawText(e.Graphics,caption,Font,new Rectangle(2,0,Math.Max(0,x-9),Height),Enabled?ForeColor:NitroTheme.DisabledText,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,1,Math.Max(0,Width-2),Math.Max(0,Height-2)));
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }


    // Native Windows fonts: use the actual Semibold face, not simulated bold.
    // Metric geometry uses logical 96-DPI pixels; GDI text is emitted in device pixels.
    static class FluentFonts {
        static readonly System.Collections.Generic.Dictionary<string,Font> scaled=new System.Collections.Generic.Dictionary<string,Font>();
        static FluentFonts(){AppDomain.CurrentDomain.ProcessExit+=delegate{foreach(var f in scaled.Values)f.Dispose();};}
        internal static Font Create(string role,float size,GraphicsUnit unit=GraphicsUnit.Pixel){
            float minimum=unit==GraphicsUnit.Point?8.25f:11f;
            string family=role=="Title"||role=="Label"||role=="NumberStrong"?"Segoe UI Semibold":"Segoe UI";
            var font=new Font(family,Math.Max(size,minimum),FontStyle.Regular,unit);
            if(!String.Equals(font.Name,family,StringComparison.OrdinalIgnoreCase)){
                font.Dispose();font=new Font("Segoe UI",Math.Max(size,minimum),FontStyle.Regular,unit);
            }
            return font;
        }
        internal static Font DeviceFont(Font logical,float scale){
            if(Math.Abs(scale-1)<.001f)return logical;
            string key=logical.Name+"|"+logical.Size.ToString("R",CultureInfo.InvariantCulture)+"|"+scale.ToString("R",CultureInfo.InvariantCulture);
            Font result;
            if(!scaled.TryGetValue(key,out result)){
                result=new Font(logical.Name,logical.Size*scale,FontStyle.Regular,GraphicsUnit.Pixel);
                scaled.Add(key,result);
            }
            return result;
        }
    }
    static class FluentText {
        const TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.PreserveGraphicsClipping;
        internal static Rectangle DeviceRectangle(RectangleF r,float scale){
            return Rectangle.FromLTRB((int)Math.Round(r.Left*scale),(int)Math.Round(r.Top*scale),(int)Math.Round(r.Right*scale),(int)Math.Round(r.Bottom*scale));
        }
        internal static float Measure(Graphics g,string text,Font font){
            float sc=g.DpiX/96f;var state=g.Save();
            try{g.ResetTransform();return TextRenderer.MeasureText(g,text,FluentFonts.DeviceFont(font,sc),new Size(Int32.MaxValue,Int32.MaxValue),Flags).Width/sc;}
            finally{g.Restore(state);}
        }
        internal static void Draw(Graphics g,string text,Font font,Color color,RectangleF r,StringAlignment alignment){
            float sc=g.DpiX/96f;var state=g.Save();
            try{
                g.ResetTransform();var bounds=DeviceRectangle(r,sc);
                if(bounds.Width<=0||bounds.Height<=0)return;
                var horizontal=alignment==StringAlignment.Center?TextFormatFlags.HorizontalCenter:alignment==StringAlignment.Far?TextFormatFlags.Right:TextFormatFlags.Left;
                TextRenderer.DrawText(g,text??"",FluentFonts.DeviceFont(font,sc),bounds,color,Flags|horizontal|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            }finally{g.Restore(state);}
        }
    }
    sealed class FluentSegmentPanel : TableLayoutPanel {
        public FluentSegmentPanel(){DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Parent==null?NitroTheme.Surface:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            if(Width<2||Height<2)return;
            using(var p=RoundedGeometry.Path(new RectangleF(.5f,.5f,Width-1,Height-1),8*e.Graphics.DpiX/96))
            using(var brush=new SolidBrush(NitroTheme.Tile))using(var pen=new Pen(NitroTheme.Edge,e.Graphics.DpiX/96)){
                e.Graphics.FillPath(brush,p);e.Graphics.DrawPath(pen,p);
            }
        }
    }
    static class FluentCommandPaint {
        internal static Color TextColor(bool selected,bool enabled){return selected?Color.White:enabled?NitroTheme.Muted:NitroTheme.DisabledText;}
        internal static void Paint(ButtonBase control,PaintEventArgs e,bool selected,string glyph=null){
            Graphics g=e.Graphics;g.Clear(glyph==null?NitroTheme.Tile:control.Parent==null?NitroTheme.Surface:control.Parent.BackColor);
            float sc=g.DpiX/96f;RectangleF r=new RectangleF(.5f,.5f,control.Width-1,control.Height-1);
            if(r.Width<2||r.Height<2)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            bool hover=control.Enabled&&control.ClientRectangle.Contains(control.PointToClient(Cursor.Position));
            Color fill=selected?NitroTheme.Selected:hover?NitroTheme.Hover:glyph==null?NitroTheme.Tile:NitroTheme.Panel;
            Color text=TextColor(selected,control.Enabled);
            using(var path=RoundedGeometry.Path(r,(glyph==null?6:8)*sc))using(var brush=new SolidBrush(fill)){
                g.FillPath(brush,path);
                if(glyph!=null||control.Focused)using(var pen=new Pen(control.Focused?NitroTheme.Primary:hover?NitroTheme.Board:NitroTheme.Edge,sc))g.DrawPath(pen,path);
            }
            if(glyph!=null)Glyphs.Draw(g,glyph,hover?NitroTheme.Text:text,(control.Width-18*sc)/2,(control.Height-18*sc)/2,18*sc);
            else TextRenderer.DrawText(g,control.Text,control.Font,control.ClientRectangle,text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);

        }
    }
    sealed class FanModeButton : Button {
        public bool Selected {get;set;}
        public FanModeButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaint(PaintEventArgs e){FluentCommandPaint.Paint(this,e,Selected);}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
    }
    sealed class IntervalRadioButton : RadioButton {
        public bool Selected {get;set;}
        public IntervalRadioButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaint(PaintEventArgs e){FluentCommandPaint.Paint(this,e,Selected);}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
    }
    sealed class FluentIconButton : Button {
        readonly string glyph;
        public FluentIconButton(string glyph){this.glyph=glyph;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override bool ShowFocusCues {get{return false;}}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e){FluentCommandPaint.Paint(this,e,false,glyph);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
    }

    static class NitroTheme {
        static readonly Color[] DarkPalette={Color.FromArgb(13,16,21),Color.FromArgb(19,23,30),Color.FromArgb(23,28,36),Color.FromArgb(29,36,48),Color.FromArgb(48,56,68),Color.FromArgb(255,116,0),Color.FromArgb(255,150,58),Color.FromArgb(34,211,238),Color.FromArgb(50,213,131),Color.FromArgb(245,247,250),Color.FromArgb(170,180,195),Color.FromArgb(68,211,180),Color.FromArgb(126,178,255)};
        static readonly Color[] LightPalette={
            Color.FromArgb(0xF3,0xF5,0xF8),Color.White,Color.FromArgb(0xF8,0xFA,0xFC),Color.FromArgb(0xEE,0xF2,0xF6),Color.FromArgb(0xDC,0xE3,0xEC),
            Color.FromArgb(0xB8,0x40,0),Color.FromArgb(0xD0,0x4B,0),Color.FromArgb(0x0F,0x52,0xBA),Color.FromArgb(0,0x6A,0x61),
            Color.FromArgb(0x0F,0x17,0x2A),Color.FromArgb(0x47,0x55,0x69),Color.FromArgb(0,0x6A,0x61),Color.FromArgb(0x94,0xA3,0xB8)};
        public static bool IsLight { get; private set; }
        static Color Get(int index){return (IsLight?LightPalette:DarkPalette)[index];}
        public static void SetLight(bool light){IsLight=light;}
        public static Color Translate(Color color,bool wasLight){
            Color[] previous=wasLight?LightPalette:DarkPalette;
            for(int i=0;i<previous.Length;i++)if(color.ToArgb()==previous[i].ToArgb())return Get(i);
            return color;
        }
        public static Color Background { get { return Get(0); } }
        public static Color Surface { get { return Get(1); } }
        public static Color Panel { get { return Get(2); } }
        public static Color Tile { get { return Get(3); } }
        public static Color Edge { get { return Get(4); } }
        public static Color Orange { get { return Get(5); } }
        public static Color OrangeLight { get { return Get(6); } }
        public static Color Cyan { get { return Get(7); } }
        public static Color Green { get { return Get(8); } }
        public static Color Text { get { return Get(9); } }
        public static Color Muted { get { return Get(10); } }
        public static Color Fan { get { return Get(11); } }
        public static Color Board { get { return Get(12); } }
        public static Color Hover { get { return IsLight?Color.FromArgb(213,224,237):Edge; } }
        public static Color Pressed { get { return IsLight?Color.FromArgb(195,213,233):Color.FromArgb(53,66,81); } }
        public static Color Primary { get { return IsLight?Color.FromArgb(0x0F,0x52,0xBA):Color.FromArgb(110,169,255); } }
        public static Color Selected { get { return IsLight?Primary:Color.FromArgb(24,65,100); } }
        public static Color SelectedEdge { get { return IsLight?Color.FromArgb(0x0F,0x52,0xBA):Color.FromArgb(65,156,231); } }
        public static Color SwitchOn { get { return IsLight?Primary:Color.FromArgb(0,120,212); } }
        public static Color SwitchOnDisabled { get { return IsLight?Color.FromArgb(103,139,169):Color.FromArgb(44,85,119); } }
        public static Color SwitchOff { get { return IsLight?Color.FromArgb(225,231,239):Color.FromArgb(49,53,60); } }
        public static Color SwitchOffEdge { get { return IsLight?Color.FromArgb(105,121,142):Color.FromArgb(129,136,146); } }
        public static Color SwitchThumb(bool on,bool known){
            if(!known)return IsLight?Color.FromArgb(107,121,140):Color.FromArgb(155,160,169);
            return IsLight&&!on?Color.FromArgb(63,79,99):Color.FromArgb(245,247,250);
        }
        public static Color DisabledText { get { return IsLight?Color.FromArgb(91,103,119):Color.FromArgb(179,184,193); } }
        static string FontOr(string preferred,string fallback){
            try{using(var font=new FontFamily(preferred))return font.Name;}catch(ArgumentException){return fallback;}
        }
        public static readonly string Ui=FontOr("Instrument Sans","Segoe UI");
        public static readonly string Display=FontOr("Red Hat Display","Segoe UI");
        public static readonly string Mono=FontOr("Red Hat Mono","Consolas");
        public static readonly string[] Names={"Intel ESIF","GPU","Sensor auxiliar","Ventoinha CPU","Ventoinha GPU"};
        public static Color Series(int i) { return i==0?OrangeLight:i==1?Cyan:i==2?Board:Fan; }
        // Display-only color bands, not hardware safety limits. System sensor stays neutral.
        public static Color ThermalColor(int i,int? value){if(i>=2||!value.HasValue)return Series(i);int t=value.Value;return t>=90?(IsLight?Color.FromArgb(183,29,43):Color.FromArgb(255,82,82)):t>=75?(IsLight?Color.FromArgb(153,93,0):Color.FromArgb(245,196,81)):Green;}
        public static string Unit(int i) { return i<3?"°C":"RPM"; }
        public static string Value(int? v,int i) { return v.HasValue?v.Value.ToString(CultureInfo.CurrentCulture)+" "+Unit(i):"Indisponível"; }
    }
}
