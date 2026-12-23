"""Synthetic tests for v5 delta compatibility; no hardware."""
import unittest
from compact_replay import iter_samples, parse, SCHEMA, SCHEMA_V3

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

    def test_compact_invalid_fields_preserve_messages(self):
        for line, origin, message in (
            ("S;1;?", None, "SAMPLE v3 invalid field count"),
            ("D;1;?", 1000, "SAMPLE v4 invalid field count"),
            ("D;1;?", None, "SAMPLE v4 without LOG_ORIGIN"),
            ("t | SAMPLE | v2;?", None, "SAMPLE v2 invalid field count"),
        ):
            with self.subTest(line=line, origin=origin):
                with self.assertRaisesRegex(ValueError, "^" + message + "$"):
                    parse(line, origin)

    def test_compact_schema_order_and_trailing_whitespace(self):
        fields = [str(i) for i in range(28)]
        row = parse("S;1001;" + ";".join(fields) + " \r\n")
        self.assertEqual(list(row), SCHEMA_V3)
        self.assertEqual(list(row.values()), ["S", "1001"] + fields)
        self.assertEqual(parse("D;1;" + ";".join(fields), 1000), row)

    def test_v2_and_legacy_samples(self):
        fields = ["v2"] + [str(i) for i in range(len(SCHEMA) - 1)]
        self.assertEqual(parse("t | SAMPLE | " + ";".join(fields)), dict(zip(SCHEMA, fields)))
        legacy = parse("t | SAMPLE | Intel=50,5 | GPU=60 | CPUfan=1234 | CPUuso=0,5")
        self.assertEqual(legacy["ESIF_C"], "50.5")
        self.assertEqual(legacy["GPU_C"], "60")
        self.assertEqual(legacy["CPU_RPM"], "1234")
        self.assertEqual(legacy["CPU_pct"], "0.5")
        self.assertEqual(legacy["GPU_RPM"], "?")

    def test_non_sample_and_invalid_offset(self):
        self.assertIsNone(parse("t | START | exemplo"))
        line = "D;invalid;" + ";".join(["?"] * 28)
        with self.assertRaises(ValueError) as error:
            parse(line, 1000)
        self.assertEqual(str(error.exception), "invalid literal for int() with base 10: 'invalid'")

if __name__ == "__main__":
    unittest.main()
