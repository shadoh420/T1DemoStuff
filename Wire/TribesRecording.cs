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
                for (;;)
                {
                    int offset = (int)s.BaseStream.Position;
                    uint time = s.ReadUInt32();
                    if (time == 0xffffffffu)
                    {
                        if (s.BaseStream.Position != bytes.Length)
                            throw new InvalidDataException("bytes after the end marker at " + s.BaseStream.Position);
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
                        else throw new InvalidDataException("unknown control record kind " + kind + " at " + offset);
                    }
                    else throw new InvalidDataException("unknown record destination " + dest + " at " + offset);
                }
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException("recording truncated at " + s.BaseStream.Position);
            }
            return rec;
        }
    }
}
