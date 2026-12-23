using System;

namespace NitroControleLite {
    // Separated from WMI access so compatibility decisions can be tested without hardware.
    static class FanIdentity {
        public static bool IsCompatible(Reading reading,bool hasAcerWmi) {
            return reading!=null && hasAcerWmi &&
                String.Equals(reading.Model,"Nitro ANV15-52",StringComparison.OrdinalIgnoreCase) &&
                String.Equals(reading.Bios,"V1.60",StringComparison.OrdinalIgnoreCase) &&
                String.Equals(reading.Instance,@"ACPI\PNP0C14\APGe_0",StringComparison.OrdinalIgnoreCase);
        }
    }
}
