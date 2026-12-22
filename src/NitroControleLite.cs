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
[assembly: AssemblyTitle("PC Sense")]
[assembly: AssemblyVersion("3.7.41.0")]

namespace NitroControleLite {
    static class Program {
        [STAThread] static void Main() {
            AssemblyResolver.Register();

            try {
#if DEV_TEST
                if (!DevSession.Replace()) { Environment.ExitCode=10; return; }
#endif
                RunApplication();
            }
            catch(Exception ex) {
                MessageBox.Show("Não foi possível iniciar o NitroSense Lite.\r\n" + ex.Message, "NitroSense Lite "+DiagnosticLog.AppVersion, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.ExitCode = 1;
            }
        }
        static void RunApplication() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using(var mutex = new Mutex(true, @"Local\NitroBatteryLite_01", out created)) {
                if(!created) { if(Array.IndexOf(Environment.GetCommandLineArgs(),"--login")>=0)return; MessageBox.Show("Encerre a versão anterior do NitroSense Lite pelo ícone perto do relógio.", "NitroSense Lite", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                bool created09;
                using(var mutex09 = new Mutex(true, @"Local\NitroControleLite_09", out created09)) {
                if(!created09) { if(Array.IndexOf(Environment.GetCommandLineArgs(),"--login")>=0)return; MessageBox.Show("Encerre a versão 0.9 pelo ícone perto do relógio.", "NitroSense Lite", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                DiagnosticLog.Start();
                ProcessResourceLog resources=null;
                try {
                try{resources=new ProcessResourceLog();}catch(Exception ex){DiagnosticLog.Write("APP_RESOURCE_ERROR",ex.GetType().Name);}
                using(var context = new ApplicationContext())
                using(var form = new MainForm()) {
                    IntPtr handle = form.Handle;
                    form.FormClosed += delegate { context.ExitThread(); };
#if DEV_TEST
                    DevSession.Listen(form, form.RequestDevExit);
#endif
                    form.QueueStartup();
                    Application.Run(context);
                }
                } catch(Exception ex){DiagnosticLog.Write("FATAL",ex.Message);throw;} finally {if(resources!=null)try{resources.Dispose();}catch(Exception ex){DiagnosticLog.Write("APP_RESOURCE_ERROR",ex.GetType().Name);}DiagnosticLog.Write("END","Sessão encerrada");DiagnosticLog.Close();try{DiagnosticLog.RequestDriveCopy().Wait(2500);}catch{}}
                }
            }
        }
    }
}
