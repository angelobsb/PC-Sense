using System;
using System.IO;
using System.Reflection;

namespace NitroControleLite
{
    internal static class AssemblyResolver
    {
        private static bool registered;
        public static void Register()
        {
            if (registered) return;
            registered = true;
            AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
        }
        private static Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string name = new AssemblyName(args.Name).Name + ".dll";
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string p1 = Path.Combine(baseDir, name);
                if (File.Exists(p1)) return Assembly.LoadFrom(p1);
                string p2 = Path.Combine(Path.Combine(baseDir, "lib"), name);
                if (File.Exists(p2)) return Assembly.LoadFrom(p2);
            }
            catch { }
            return null;
        }
    }
}