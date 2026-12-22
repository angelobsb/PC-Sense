using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NitroControleLite {
    // Included only by the local test build. No hardware or fan calls here.
    static class DevSession {
        const string Prefix = @"Local\NitroSenseLite.Dev.Exit.";
        public static string Build {
            get { return Path.GetFileNameWithoutExtension(Application.ExecutablePath); }
        }
        public static string LogFolder {
            get {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                             "NitroSenseLite", "Testes", "Logs");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }
        public static void Listen(Form owner, Action exit) {
            var request = new EventWaitHandle(false, EventResetMode.AutoReset,
                                              Prefix + Process.GetCurrentProcess().Id);
            var timer = new System.Windows.Forms.Timer { Interval = 750 };
            timer.Tick += delegate {
                if (request.WaitOne(0)) exit();
            };
            owner.Disposed += delegate { timer.Dispose(); request.Dispose(); };
            timer.Start();
        }
        // The caller has already compiled and tested this binary and accepted UAC.
        public static bool Replace() {
            string[] args = Array.FindAll(Environment.GetCommandLineArgs(), arg=>arg!="--install-login" && arg!="--login" && arg!="--prefer-smart");
            if (args.Length == 1) return true;
            int id;
            if (args.Length != 3 || args[1] != "--replace" || !Int32.TryParse(args[2], out id)) return false;
            Process previous;
            try { previous = Process.GetProcessById(id); }
            catch (ArgumentException) { return true; }
            using (previous) {
                if (previous.SessionId != Process.GetCurrentProcess().SessionId ||
                    !previous.ProcessName.StartsWith("NitroSenseLite_", StringComparison.OrdinalIgnoreCase)) return false;
                try {
                    using (var signal = EventWaitHandle.OpenExisting(Prefix + id)) signal.Set();
                } catch (WaitHandleCannotBeOpenedException) {
                    MessageBox.Show("Na versão anterior, use Sair no ícone perto do relógio. Depois clique em OK. A versão antiga não será forçada a fechar.",
                                    "NitroSense Lite | Primeira troca");
                }
                return previous.WaitForExit(45000);
            }
        }
    }
}
