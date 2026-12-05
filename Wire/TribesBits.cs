// Read and write the bits in a Tribes packet. See THIRD-PARTY.md for the Huffman code notice.
using System;
using System.Collections.Generic;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Wire
{
    public sealed class TribesDecodeException : Exception
    {
        public readonly int Bit;
        public TribesDecodeException(string message, int bit) : base(message + " at bit " + bit) { Bit = bit; }
    }

    public sealed class TribesBitReader
    {
        readonly byte[] data;
        readonly int limit;
        public int Position;

        public TribesBitReader(byte[] data, int offset = 0, int length = -1)
        {
            this.data = data;
            Position = offset * 8;
            limit = (length < 0 ? data.Length : offset + length) * 8;
        }

        public int Limit => limit;
        public int Remaining => limit - Position;

        public bool Flag()
        {
            if (Position >= limit) throw new TribesDecodeException("read past end", Position);
            bool bit = (data[Position >> 3] & (1 << (Position & 7))) != 0;
            Position++;
            return bit;
        }

        public uint UInt(int bits)
        {
            if (bits < 0 || bits > 32) throw new ArgumentOutOfRangeException(nameof(bits));
            if (Position + bits > limit) throw new TribesDecodeException("read past end", Position);
            uint value = 0;
            for (int i = 0; i < bits; i++)
            {
                if ((data[Position >> 3] & (1 << (Position & 7))) != 0) value |= 1u << i;
                Position++;
            }
            return value;
        }

        public int Int(int bits) => (int)UInt(bits);

        public int SignedInt(int bits)
        {
            bool negative = Flag();
            int magnitude = Int(bits - 1);
            return negative ? -magnitude : magnitude;
        }

        public float UnitFloat(int bits) => UInt(bits) / (float)((1L << bits) - 1);

        public float SignedUnitFloat(int bits) => UInt(bits) * 2 / (float)((1L << bits) - 1) - 1f;

        public float F32()
        {
            int at = Position;
            float value = BitConverter.Int32BitsToSingle((int)UInt(32));
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new TribesDecodeException("non-finite float", at);
            return value;
        }

        public float F32Raw()
        {
            float value = BitConverter.Int32BitsToSingle((int)UInt(32));
            return float.IsFinite(value) ? value : 0f;
        }

        public byte[] Bytes(int count)
        {
            var result = new byte[count];
            for (int i = 0; i < count; i++) result[i] = (byte)UInt(8);
            return result;
        }

        public string String(bool allowCrcTag = false) => TribesHuffman.Read(this, allowCrcTag);

        public bool PadIsZero()
        {
            for (int p = Position; p < limit; p++)
                if ((data[p >> 3] & (1 << (p & 7))) != 0) return false;
            return true;
        }
    }

    public sealed class TribesBitWriter
    {
        byte[] data = new byte[64];
        public int Position;

        public void Flag(bool value)
        {
            if ((Position >> 3) >= data.Length) Array.Resize(ref data, data.Length * 2);
            if (value) data[Position >> 3] |= (byte)(1 << (Position & 7));
            Position++;
        }

        public void UInt(uint value, int bits)
        {
            for (int i = 0; i < bits; i++) Flag(((value >> i) & 1) != 0);
        }

        public void Int(int value, int bits) => UInt((uint)value, bits);

        public void SignedInt(int value, int bits)
        {
            Flag(value < 0);
            Int(Math.Abs(value), bits - 1);
        }

        public void F32(float value) => UInt((uint)BitConverter.SingleToInt32Bits(value), 32);

        public void Bytes(byte[] bytes)
        {
            foreach (byte b in bytes) UInt(b, 8);
        }

        public static byte[] StringBytes(string text)
        {
            text = text ?? "";
            var bytes = new byte[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 255) throw new ArgumentException("character outside 0-255");
                bytes[i] = (byte)text[i];
            }
            return bytes;
        }

        public void RawString(string text)
        {
            byte[] bytes = StringBytes(text);
            if (bytes.Length > 255) throw new ArgumentException("string longer than 255 bytes");
            Flag(false);
            UInt((uint)bytes.Length, 8);
            Bytes(bytes);
        }

        public void HuffmanString(string text) => TribesHuffman.Write(this, text);

        public byte[] ToArray()
        {
            var result = new byte[(Position + 7) >> 3];
            Array.Copy(data, result, result.Length);
            return result;
        }
    }

    public static class TribesHuffman
    {
        static readonly ushort[] Frequencies = BuildFrequencies();
        static TribesHuffman() => Build();

        static short[] zero, one;
        static uint[] codes;
        static byte[] codeBits;

        static ushort[] BuildFrequencies()
        {
            var f = new ushort[256];
            void Set(int start, params ushort[] values) { Array.Copy(values, 0, f, start, values.Length); }
            Set(9, 329, 21);
            Set(32, 2809, 68, 0, 27, 0, 58, 3, 62, 4, 7, 0, 0, 15, 65, 554, 3,
                394, 404, 189, 117, 30, 51, 27, 15, 34, 32, 80, 1, 142, 3, 142, 39,
                0, 144, 125, 44, 122, 275, 70, 135, 61, 127, 8, 12, 113, 246, 122, 36,
                185, 1, 149, 309, 335, 12, 11, 14, 54, 151, 0, 0, 2, 0, 0, 211,
                0, 2090, 344, 736, 993, 2872, 701, 605, 646, 1552, 328, 305, 1240, 735, 1533, 1713,
                562, 3, 1775, 1149, 1469, 979, 407, 553, 59, 279, 31, 0, 0, 0, 68);
            return f;
        }

        static bool IsAlnum(int c) => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

        static void Build()
        {
            var wrapPop = new uint[256];
            var wrapRef = new short[256];
            var nodeZero = new List<short> { 0 };
            var nodeOne = new List<short> { 0 };
            var nodePop = new List<uint> { 0 };
            for (int i = 0; i < 256; i++)
            {
                wrapPop[i] = Frequencies[i] + 1u + (IsAlnum(i) ? 1u : 0u);
                wrapRef[i] = (short)-(i + 1);
            }
            int count = 256;
            while (count != 1)
            {
                uint min1 = 0xfffffffe, min2 = 0xffffffff;
                int index1 = -1, index2 = -1;
                for (int i = 0; i < count; i++)
                {
                    if (wrapPop[i] < min1)
                    {
                        min2 = min1; index2 = index1;
                        min1 = wrapPop[i]; index1 = i;
                    }
                    else if (wrapPop[i] < min2)
                    {
                        min2 = wrapPop[i]; index2 = i;
                    }
                }
                nodeZero.Add(wrapRef[index1]);
                nodeOne.Add(wrapRef[index2]);
                nodePop.Add(wrapPop[index1] + wrapPop[index2]);
                int merge = Math.Min(index1, index2), nuke = Math.Max(index1, index2);
                wrapRef[merge] = (short)(nodePop.Count - 1);
                wrapPop[merge] = nodePop[nodePop.Count - 1];
                if (index2 != count - 1)
                {
                    wrapRef[nuke] = wrapRef[count - 1];
                    wrapPop[nuke] = wrapPop[count - 1];
                }
                count--;
            }
            int root = wrapRef[0];
            nodeZero[0] = nodeZero[root];
            nodeOne[0] = nodeOne[root];
            zero = nodeZero.ToArray();
            one = nodeOne.ToArray();
            codes = new uint[256];
            codeBits = new byte[256];
            Assign(0, 0, 0);
        }

        static void Assign(int index, uint code, int depth)
        {
            if (index < 0)
            {
                codes[-(index + 1)] = code;
                codeBits[-(index + 1)] = (byte)depth;
                return;
            }
            Assign(zero[index], code, depth + 1);
            Assign(one[index], code | (1u << depth), depth + 1);
        }

        public static string Read(TribesBitReader r, bool allowCrcTag = false)
        {
            bool compressed = r.Flag();
            int length = r.Int(8);
            var chars = new char[length];
            if (!compressed)
            {
                for (int i = 0; i < length; i++) chars[i] = (char)r.UInt(8);
                return new string(chars);
            }
            for (int i = 0; i < length; i++)
            {
                int index = 0;
                while (index >= 0) index = r.Flag() ? one[index] : zero[index];
                chars[i] = (char)(-(index + 1));
            }
            if (allowCrcTag && length > 0 && chars[0] > 127)
            {
                r.UInt(32);
                return new string(chars, 1, length - 1);
            }
            return new string(chars);
        }

        public static void Write(TribesBitWriter w, string text)
        {
            byte[] bytes = TribesBitWriter.StringBytes(text);
            if (bytes.Length > 255) throw new ArgumentException("string longer than 255 bytes");
            w.Flag(true);
            w.UInt((uint)bytes.Length, 8);
            foreach (byte b in bytes) w.UInt(codes[b], codeBits[b]);
        }
    }
}
