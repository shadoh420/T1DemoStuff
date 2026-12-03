"""Run this test after a Release build."""

import json
from pathlib import Path
import struct
import subprocess
import tempfile
import unittest


def message_packet(arguments):
    bits = []

    def field(value, width):
        bits.extend((value >> n) & 1 for n in range(width))

    field(0, 2)
    field(1, 1)
    field(1, 1)
    field(0, 1)
    field(1032 - 1024, 7)
    field(len(arguments), 5)
    for argument in arguments:
        data = argument.encode("ascii")
        field(0, 1)
        field(len(data), 8)
        for byte in data:
            field(byte, 8)
    field(0, 3)
    packet = bytearray((len(bits) + 7) // 8)
    for i, bit in enumerate(bits):
        packet[i // 8] |= bit << (i % 8)
    return packet


class IndexTest(unittest.TestCase):
    def test_server_reports(self):
        recording = bytearray(8)
        reports = [("MidAirDisc", "Ada", "Bea", "1.2"), ("MidAirNade", "Bea", "Ada"),
                   ("KillUpdate", "Bea", "Ada", "Disc"), ("FlagCaptured", "0", "Ada")]
        for index, args in enumerate(reports, 1):
            packet = message_packet(args)
            recording.extend(struct.pack("<IBH", 100 * index, 255, len(packet)) + packet)
        recording.extend(struct.pack("<I", 0xffffffff))
        project = Path(__file__).resolve().parents[1]
        with tempfile.TemporaryDirectory() as folder:
            rec = Path(folder) / "events.rec"
            rec.write_bytes(recording)
            result = json.loads(subprocess.check_output(["dotnet", str(project / "bin/Release/net8.0/T1DemoStudio.dll"),
                                                        "--index", str(rec)]))
        self.assertEqual(result["Decoded"], 4)
        self.assertIsNone(result["Warning"])
        self.assertEqual([m["Kind"] for m in result["Marks"]], ["Midair", "Midair", "Kill", "Capture"])
        self.assertEqual([m["Ms"] for m in result["Marks"]], [100, 200, 300, 400])
        self.assertIn("Ada → Bea", result["Marks"][2]["Text"])


if __name__ == "__main__":
    unittest.main()
