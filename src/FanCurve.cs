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
    // Independent targets; percentages are firmware requests, not measured RPM.
    static class ProgressiveFanCurve {
        public const int Minimum=25;
        static int BasePercent(int t) {
            if(t<=50)return 25;
            if(t<=55)return 30;
            if(t<=60)return 40;
            if(t<=65)return 50;
            if(t<=70)return 55;
            if(t<=75)return 65;
            if(t<=80)return 75;
            if(t<85)return 85;
            if(t<90)return 95;
            return 100;
        }
        public static int CpuTarget(int? cpu,int? gpu,bool independent,bool dormant,bool fresh) {
            if(!fresh||!cpu.HasValue)return 100;
            if(cpu.Value>=95||(gpu.HasValue&&gpu.Value>=78))return 100;
            int speed=BasePercent(cpu.Value);
            if(gpu.HasValue)speed=Math.Max(speed,Math.Max(Minimum,BasePercent(gpu.Value)-15));
            return independent||dormant?speed:Math.Max(speed,70);
        }
        public static int GpuTarget(int? gpu,int? cpu,bool independent,bool dormant,bool fresh) {
            if(!fresh||!cpu.HasValue||cpu.Value>=95||(gpu.HasValue&&gpu.Value>=78))return 100;
            if(!dormant&&(!independent||!gpu.HasValue))return 100;
            int cross=Math.Max(Minimum,BasePercent(cpu.Value)-10);
            return gpu.HasValue?Math.Max(cross,BasePercent(gpu.Value)):cross;
        }
        public static int Step(int previous,int desired,bool coolEnough) {
            if(desired>=previous)return desired;
            if(!coolEnough)return previous;
            // Never skip the 40,35,30,25 calibration stages.
            if(previous>40)return Math.Max(Math.Max(40,desired),previous-10);
            return Math.Max(desired,previous-5);
        }

    }

}
