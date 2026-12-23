using System;
namespace System.Management {
    public class ManagementObjectCollection {
        public int Count { get { return 1; } }
    }
    public class ManagementObjectSearcher : IDisposable {
        public ManagementObjectSearcher(string scope,string query) { }
        public ManagementObjectCollection Get() { return new ManagementObjectCollection(); }
        public void Dispose() { }
    }
}
