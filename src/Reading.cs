namespace NitroControleLite {
    sealed class Reading {
        public string Model, Bios, Instance;
        public int Limit, Calibration, Functions;
        public string Identity { get { return Model + "|" + Bios + "|" + Instance; } }
        public bool BatteryLimitKnown { get { return (Functions & 1) != 0 && (Limit == 80 || Limit == 100); } }
    }
}
