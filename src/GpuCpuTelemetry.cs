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
    // Read the OS-reported most recent PCI device power state without opening a GPU context.
    // D3 is evidence of suspension, not a temperature measurement or a guarantee of cold hardware.
    static class GpuPowerState {
        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Format; public uint Id; }
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint CM_Locate_DevNodeW(out uint node,string instance,uint flags);
        [DllImport("cfgmgr32.dll",ExactSpelling=true)]
        static extern uint CM_Get_DevNode_PropertyW(uint node,ref PropertyKey key,out uint type,[Out] byte[] buffer,ref uint size,uint flags);
        static string instance;
        internal static string NvidiaName { get; private set; }
        internal static string IntelName { get; private set; }
        static long nextLocate;
        public static void Reset(){instance=null;nextLocate=0;}
        internal static bool IsNvidiaAdapter(string id) {
            return id!=null&&id.StartsWith(@"PCI\VEN_10DE&",StringComparison.OrdinalIgnoreCase);
        }
        public static int Read() {
            try {
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(now>=nextLocate) {
                    instance=null;nextLocate=now+30*System.Diagnostics.Stopwatch.Frequency;
                    int count=0,intelCount=0;string nvidia=null,intel=null;
                    using(var search=new ManagementObjectSearcher(@"root\CIMV2","SELECT Name,PNPDeviceID FROM Win32_VideoController")) {
                        search.Options.Timeout=TimeSpan.FromSeconds(2);
                        using(var items=search.Get())foreach(ManagementObject item in items)using(item) {
                            string name=item["Name"] as string,id=item["PNPDeviceID"] as string;
                            if(name!=null&&id!=null&&id.StartsWith(@"PCI\VEN_8086&",StringComparison.OrdinalIgnoreCase)){intelCount++;intel=name;}
                            if(name==null||!IsNvidiaAdapter(id))continue;
                            count++;instance=id;nvidia=name;
                        }
                    }
                    NvidiaName=count==1?nvidia:null;IntelName=intelCount==1?intel:null;
                    if(count!=1)instance=null;
                    else nextLocate=Int64.MaxValue; // Keep the verified PCI identity until invalidated or reset.
                }
                if(instance==null)return -1;
                uint node;if(CM_Locate_DevNodeW(out node,instance,0)!=0){instance=null;nextLocate=0;return -1;}
                var key=new PropertyKey{Format=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),Id=32};
                byte[] data=new byte[128];uint size=(uint)data.Length,type;
                if(CM_Get_DevNode_PropertyW(node,ref key,out type,data,ref size,0)!=0||type!=0x1003||size<12||size>data.Length)return -1;
                uint declared=BitConverter.ToUInt32(data,0),state=BitConverter.ToUInt32(data,4);
                if(declared<12||declared>size||state<1||state>4)return -1;
                return (int)state-1; // DEVICE_POWER_STATE: D0=1 ... D3=4.
            }catch{return -1;}
        }
    }

    // Independent temperature sources. Called only by the serialized sensor worker.
    // The Intel participant is identified by its exact instance from the local diagnostic.
    // Its identity as CPU Package is not confirmed; never fall back to the Acer 25 C reading.
    // Diagnostic only: system busy time, not CPU Package temperature or power.
    // GetSystemTimes includes idle in kernel time; no WMI query or new driver.
    static class CpuActivity {
        [StructLayout(LayoutKind.Sequential)] struct FileTime {
            public uint Low,High;
            public ulong Value {get{return ((ulong)High<<32)|Low;}}
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
        static ulong prevIdle,prevKernel,prevUser;
        static long prevTick;
        public static string Read() {
            FileTime idle,kernel,user;
            long tick=System.Diagnostics.Stopwatch.GetTimestamp();
            if(!GetSystemTimes(out idle,out kernel,out user)){prevTick=0;return "?";}
            ulong i=idle.Value,k=kernel.Value,u=user.Value;
            string result="?";
            if(prevTick>0&&tick>prevTick&&tick-prevTick<=10*System.Diagnostics.Stopwatch.Frequency&&i>=prevIdle&&k>=prevKernel&&u>=prevUser) {
                double total=(double)(k-prevKernel)+(double)(u-prevUser),inactive=i-prevIdle;
                if(total>0&&inactive<=total)result=(100.0*(total-inactive)/total).ToString("0.0",CultureInfo.InvariantCulture)+"%";
            }
            prevIdle=i;prevKernel=k;prevUser=u;prevTick=tick;
            return result;
        }
    }

}
