using System;
using System.Collections.Generic;

namespace NitroControleLite {
    // Read-only selection. Identical priority is ambiguous; enumeration order is not evidence.
    internal sealed class SensorCandidate {
        public string Name;
        public float? Value;
        public SensorCandidate(string name, float? value) { Name=name; Value=value; }
    }
    internal static class SensorSelection {
        // Presentation only. This does not prove D0 or authorize hardware control.
        public static bool ShowGpuTemperature(bool independent, int power, bool genericReading) {
            return independent && (power==0 || genericReading);
        }
        public static SensorCandidate Select(IEnumerable<SensorCandidate> candidates, string[] preferredNames, float min, float max) {
            SensorCandidate chosen=null;
            int best=Int32.MaxValue, count=0;
            foreach(SensorCandidate item in candidates) {
                if(item==null || !item.Value.HasValue || Single.IsNaN(item.Value.Value) || Single.IsInfinity(item.Value.Value) || item.Value.Value<min || item.Value.Value>max) continue;
                int rank=Int32.MaxValue;
                for(int i=0;i<preferredNames.Length;i++) {
                    if(String.Equals(item.Name,preferredNames[i],StringComparison.OrdinalIgnoreCase)) { rank=i; break; }
                }
                if(rank==Int32.MaxValue) continue;
                if(rank<best) { best=rank; chosen=item; count=1; }
                else if(rank==best) count++;
            }
            return count==1 ? chosen : null;
        }
    }
}
