"""Synthetic tests for v5 delta compatibility; no hardware."""
import unittest
from compact_replay import iter_samples, SCHEMA_V3

class DeltaTest(unittest.TestCase):
    def test_roundtrip_and_rotation(self):
        fields = ["123"] * 28
        changed = fields.copy()
        changed[27] = "?"
        rows = list(iter_samples(["LOG_ORIGIN | 1000", "D;1;" + ";".join(fields),
            "E;2;8000000;?", "E;3;0", "LOG_ORIGIN | 2000", "D;4;" + ";".join(fields)]))
        self.assertEqual(rows[0], dict(zip(SCHEMA_V3, ["S", "1001"] + fields)))
        self.assertEqual(rows[1], dict(zip(SCHEMA_V3, ["S", "1002"] + changed)))
        self.assertEqual(rows[2], dict(zip(SCHEMA_V3, ["S", "1003"] + changed)))
        self.assertEqual(rows[3]["utc_ms"], "2004")

    def test_reject_invalid(self):
        anchor = "D;1;" + ";".join(["?"] * 28)
        for lines in (["LOG_ORIGIN | 1000", "E;1;0"],
                      ["LOG_ORIGIN | 1000", anchor, "E;2;1"],
                      ["LOG_ORIGIN | 1000", anchor, "E;2;10000000;?"],
                      ["LOG_ORIGIN | 1000", anchor, "LOG_ORIGIN | 2000", "E;2;0"]):
            with self.assertRaises(ValueError):
                list(iter_samples(lines))

    def test_v3_v4(self):
        fields = ["?"] * 28
        self.assertEqual(list(iter_samples(["S;1001;" + ";".join(fields)])),
                         list(iter_samples(["LOG_ORIGIN | 1000", "D;1;" + ";".join(fields)])))

if __name__ == "__main__":
    unittest.main()
