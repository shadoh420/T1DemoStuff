// Read server packets and player input from a client recording.
using System;
using System.Collections.Generic;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Wire
{
    public sealed class TribesRecording
    {
        public struct Packet { public uint TimeMs; public int Offset; public byte[] Data; }
        public struct Move { public uint TimeMs; public float Forward, Back, Left, Right, Turn, Pitch; public byte Jet, Crouch, Jump, Trigger; public int UseItem; }

        public uint ManagerId, StreamId;
        public byte VersionMajor = 1, VersionMinor;
        public readonly List<Packet> Packets = new List<Packet>();
        public readonly List<Move> Moves = new List<Move>();
        public int Actions;
        public bool Truncated;
        public readonly List<(int Offset, int Length)> Damage = new List<(int, int)>();

        public static TribesRecording Parse(byte[] bytes)
        {
            var rec = new TribesRecording();
            var s = new BinaryReader(new MemoryStream(bytes));
            try
            {
                rec.ManagerId = s.ReadUInt32();
                uint stream = s.ReadUInt32();
                if ((stream & 0x80000000u) != 0)
                {
                    rec.VersionMajor = s.ReadByte();
                    rec.VersionMinor = s.ReadByte();
                    stream &= 0x7fffffffu;
                }
                rec.StreamId = stream;
                long lastTime = -1; // no record yet: any start time is plausible
                for (;;)
                {
                    int offset = (int)s.BaseStream.Position;
                    // A damaged span: skip to the next offset where two records in a row read cleanly.
                    // A record that reads by itself is kept when no clean record starts inside it: then the garbage
                    // follows it. One overlapping a clean record has a damaged length and is skipped.
                    if (offset + 4 <= bytes.Length && !PlausibleAt(bytes, offset, lastTime, 2))
                    {
                        // Resync candidates must read whole: a stray time and 0xff with a length past the end, or
                        // a few trailing garbage bytes, would otherwise pass as a cut-off record.
                        int next = offset + 1;
                        while (next < bytes.Length && !PlausibleAt(bytes, next, lastTime, 2, strict: true)) next++;
                        if (!(PlausibleAt(bytes, offset, lastTime, 1) && next >= RecordEnd(bytes, offset)))
                        {
                            rec.Damage.Add((offset, next - offset));
                            if (next >= bytes.Length) break;
                            s.BaseStream.Position = offset = next;
                        }
                    }
                    uint time = s.ReadUInt32();
                    if (time != 0xffffffffu) lastTime = time;
                    if (time == 0xffffffffu)
                    {
                        // Only a tail too short to check reaches here unchecked: garbage, not a record.
                        if (s.BaseStream.Position != bytes.Length) rec.Damage.Add((offset, bytes.Length - offset));
                        break;
                    }
                    byte dest = s.ReadByte();
                    if (dest == 0xff)
                    {
                        int length = s.ReadUInt16();
                        byte[] data = s.ReadBytes(length);
                        if (data.Length != length) throw new EndOfStreamException();
                        rec.Packets.Add(new Packet { TimeMs = time, Offset = offset, Data = data });
                    }
                    else if (dest == 1)
                    {
                        byte kind = s.ReadByte();
                        if (kind == 0)
                        {
                            s.ReadSingle();
                            s.ReadInt32();
                            rec.Actions++;
                        }
                        else if (kind == 1)
                        {
                            var m = new Move { TimeMs = time };
                            m.Forward = s.ReadSingle(); m.Back = s.ReadSingle(); m.Left = s.ReadSingle(); m.Right = s.ReadSingle();
                            m.Jet = s.ReadByte(); m.Crouch = s.ReadByte(); m.Jump = s.ReadByte(); m.Trigger = s.ReadByte();
                            m.UseItem = s.ReadInt32();
                            m.Turn = s.ReadSingle(); m.Pitch = s.ReadSingle();
                            rec.Moves.Add(m);
                        }
                        else { rec.Damage.Add((offset, bytes.Length - offset)); break; }
                    }
                    else { rec.Damage.Add((offset, bytes.Length - offset)); break; }
                }
            }
            catch (EndOfStreamException)
            {
                // Cut off inside a record: stock playback ends the demo there, so keep what came before.
                rec.Truncated = true;
            }
            if (rec.Packets.Count == 0 && rec.Moves.Count == 0 && (rec.Truncated || rec.Damage.Count > 0))
                throw new InvalidDataException("no readable records");
            return rec;
        }

        // A record starts here, within 5 s before and 10 minutes after the last record's time,
        // and (depth > 1) the record after it does too. A record cut off by the end of the file counts.
        // A cut-off record's time, destination and kind must still read right as far as they reach.
        // Strict (resync candidates): the record must end inside the file, and the one after it may be cut off
        // but not before its time and destination.
        static bool PlausibleAt(byte[] b, int at, long lastTime, int depth, bool strict = false)
        {
            if (at + 4 > b.Length) return !strict;
            uint time = BitConverter.ToUInt32(b, at);
            if (time == 0xffffffffu) return at + 4 == b.Length;
            if (lastTime >= 0 && (time + 5000L < lastTime || time > lastTime + 600_000L)) return false;
            if (at + 5 > b.Length) return !strict;
            byte dest = b[at + 4];
            if (dest != 0xff && dest != 1) return false;
            if (at + 6 > b.Length) return !strict;
            if (dest == 1 && b[at + 5] > 1) return false;
            if (at + 7 > b.Length) return !strict;
            int end = RecordEnd(b, at);
            if (end > b.Length) return !strict;
            return depth == 1 || end == b.Length ||
                ((!strict || end + 5 <= b.Length || (end + 4 == b.Length && BitConverter.ToUInt32(b, end) == 0xffffffffu)) &&
                 PlausibleAt(b, end, time, depth - 1));
        }

        static int RecordEnd(byte[] b, int at) =>
            at + 7 > b.Length ? b.Length : b[at + 4] == 0xff ? at + 7 + BitConverter.ToUInt16(b, at + 5) : at + 6 + (b[at + 5] == 1 ? 32 : 8);
    }
}
