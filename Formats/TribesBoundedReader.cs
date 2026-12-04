using System;
using System.Globalization;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesBoundedReader
    {
        private readonly byte[] _bytes;
        private readonly int _start;
        private readonly int _length;
        private readonly int _depth;
        private readonly string _logicalPath;
        private readonly TribesReadLimits _limits;

        internal TribesBoundedReader(
            byte[] bytes,
            int start,
            int length,
            int depth,
            string logicalPath,
            TribesReadLimits limits)
        {
            _bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));
            _start = start;
            _length = length;
            _depth = depth;
            _logicalPath = logicalPath;
            _limits = limits;
        }

        public int Length => _length;
        public int Depth => _depth;
        public int MaximumStringBytes => _limits.MaximumStringBytes;

        public byte ReadByte(int offset, string field)
        {
            RequireRange(offset, 1, field);
            return _bytes[_start + offset];
        }

        public short ReadInt16LittleEndian(int offset, string field)
        {
            RequireRange(offset, 2, field);
            int absolute = _start + offset;
            return unchecked((short)(_bytes[absolute] |
                _bytes[absolute + 1] << 8));
        }

        public ushort ReadUInt16LittleEndian(int offset, string field)
        {
            return unchecked((ushort)ReadInt16LittleEndian(offset, field));
        }

        public int ReadInt32LittleEndian(int offset, string field)
        {
            return unchecked((int)ReadUInt32LittleEndian(offset, field));
        }

        public uint ReadUInt32LittleEndian(int offset, string field)
        {
            RequireRange(offset, 4, field);
            int absolute = _start + offset;
            return (uint)(_bytes[absolute] |
                _bytes[absolute + 1] << 8 |
                _bytes[absolute + 2] << 16 |
                _bytes[absolute + 3] << 24);
        }

        public float ReadSingleLittleEndian(int offset, string field)
        {
            int bits = ReadInt32LittleEndian(offset, field);
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        public string ReadAscii(int offset, int count, string field)
        {
            if (count < 0 || count > _limits.MaximumStringBytes)
                Throw(TribesDiagnosticCode.LengthOutOfRange, offset, field,
                    "0.." + Number(_limits.MaximumStringBytes), Number(count));
            RequireRange(offset, count, field);
            for (int index = 0; index < count; index++)
            {
                byte value = _bytes[_start + offset + index];
                if (value < 0x20 || value > 0x7e)
                    Throw(TribesDiagnosticCode.MalformedHeader,
                        offset + index, field, "printable ASCII",
                        value.ToString("x2"));
            }
            return Encoding.ASCII.GetString(_bytes, _start + offset, count);
        }

        public byte[] ReadBytes(int offset, int count, string field)
        {
            RequireRange(offset, count, field);
            var result = new byte[count];
            Buffer.BlockCopy(_bytes, _start + offset, result, 0, count);
            return result;
        }

        public TribesBoundedReader Slice(int offset, int length, string field)
        {
            RequireRange(offset, length, field);
            if (_depth >= _limits.MaximumDepth)
                Throw(TribesDiagnosticCode.DepthLimitExceeded, offset, field,
                    "depth below " + Number(_limits.MaximumDepth), Number(_depth));
            return new TribesBoundedReader(
                _bytes, _start + offset, length, _depth + 1,
                _logicalPath, _limits);
        }

        public int CheckedByteCount(long count, int elementBytes, string field)
        {
            if (count < 0 || count > _limits.MaximumCollectionCount ||
                elementBytes <= 0)
                Throw(TribesDiagnosticCode.CountOutOfRange, 0, field,
                    "bounded nonnegative count", Number(count));
            try
            {
                long bytes = checked(count * elementBytes);
                if (bytes > int.MaxValue || bytes > _length)
                    throw new OverflowException();
                return (int)bytes;
            }
            catch (OverflowException)
            {
                Throw(TribesDiagnosticCode.CountOutOfRange, 0, field,
                    "count fitting bounded input", Number(count));
                return 0;
            }
        }

        private void RequireRange(int offset, int count, string field)
        {
            if (offset < 0)
                Throw(TribesDiagnosticCode.OffsetOutOfRange, 0, field,
                    "0.." + Number(_length), Number(offset));
            if (count < 0)
                Throw(TribesDiagnosticCode.LengthOutOfRange, offset, field,
                    "nonnegative", Number(count));
            try
            {
                int end = checked(offset + count);
                if (end > _length)
                    Throw(TribesDiagnosticCode.UnexpectedEnd, offset, field,
                        Number(count) + " bytes within " + Number(_length),
                        Number(Math.Max(0, _length - offset)) + " bytes remain");
            }
            catch (OverflowException)
            {
                Throw(TribesDiagnosticCode.LengthOutOfRange, offset, field,
                    "range fitting input", Number(count));
            }
        }

        private void Throw(
            TribesDiagnosticCode code,
            int offset,
            string field,
            string expected,
            string actual)
        {
            throw new TribesFormatException(new TribesDiagnostic(
                code, _logicalPath, checked((long)_start + Math.Max(offset, 0)),
                field, expected, actual));
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }
}
