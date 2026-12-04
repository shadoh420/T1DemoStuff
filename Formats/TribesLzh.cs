using System;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public static class TribesLzh
    {
        private const int WindowSize = 4096;
        private const int Lookahead = 60;
        private const int Threshold = 2;
        private const int SymbolCount = 256 - Threshold + Lookahead;
        private const int TableSize = SymbolCount * 2 - 1;
        private const int Root = TableSize - 1;
        private const int MaximumFrequency = 0x8000;

        public static bool TryExpand(
            byte[] source,
            int outputLength,
            out byte[] output,
            out int sourceBytesConsumed,
            out TribesDiagnostic diagnostic,
            string logicalPath = "",
            TribesReadLimits limits = null)
        {
            output = Array.Empty<byte>();
            sourceBytesConsumed = 0;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || outputLength < 0 ||
                outputLength > limits.MaximumCollectionCount ||
                source.LongLength > limits.MaximumInputBytes)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    logicalPath, 0, "lzh",
                    "bounded source and output length", "invalid");
                return false;
            }

            return TryExpand(
                new BitInput(source), outputLength, out output,
                out sourceBytesConsumed, out diagnostic, logicalPath);
        }

        internal static bool TryExpand(
            TribesBoundedReader source,
            int sourceOffset,
            int outputLength,
            out byte[] output,
            out int sourceBytesConsumed,
            out TribesDiagnostic diagnostic,
            string logicalPath,
            TribesReadLimits limits,
            long maximumOutputBytes)
        {
            output = Array.Empty<byte>();
            sourceBytesConsumed = 0;
            if (source == null || sourceOffset < 0 ||
                sourceOffset > source.Length || outputLength < 0 ||
                maximumOutputBytes < 0 ||
                outputLength > Math.Min(
                    maximumOutputBytes, limits.MaximumInputBytes))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    logicalPath, sourceOffset, "lzh",
                    "bounded source offset and output length", "invalid");
                return false;
            }
            return TryExpand(
                new BitInput(source, sourceOffset), outputLength, out output,
                out sourceBytesConsumed, out diagnostic, logicalPath);
        }

        private static bool TryExpand(
            BitInput input,
            int outputLength,
            out byte[] output,
            out int sourceBytesConsumed,
            out TribesDiagnostic diagnostic,
            string logicalPath)
        {
            output = Array.Empty<byte>();
            sourceBytesConsumed = 0;
            try
            {
                var tree = new AdaptiveTree(input);
                var result = new byte[outputLength];
                var window = new byte[WindowSize + Lookahead - 1];
                for (int index = 0; index < WindowSize - Lookahead; index++)
                    window[index] = 0x20;

                int write = WindowSize - Lookahead;
                int copied = 0;
                while (copied < result.Length)
                {
                    int symbol = tree.DecodeSymbol();
                    if (symbol < 256)
                    {
                        byte value = (byte)symbol;
                        result[copied++] = value;
                        window[write] = value;
                        write = (write + 1) & (WindowSize - 1);
                        continue;
                    }

                    int read = (write - DecodePosition(input) - 1) &
                        (WindowSize - 1);
                    int length = symbol - 255 + Threshold;
                    for (int index = 0;
                        index < length && copied < result.Length; index++)
                    {
                        byte value = window[(read + index) & (WindowSize - 1)];
                        result[copied++] = value;
                        window[write] = value;
                        write = (write + 1) & (WindowSize - 1);
                    }
                }

                if (!input.UnreadBitsAreZero)
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.MalformedHeader,
                        logicalPath, input.Position, "lzh.padding",
                        "zero buffered padding", "nonzero");
                    return false;
                }
                output = result;
                sourceBytesConsumed = input.Position;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (TribesLzhEndException exception)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.UnexpectedEnd,
                    logicalPath, exception.Offset, "lzh.bits",
                    "complete bounded stream", "end of input");
                return false;
            }
        }

        private static int DecodePosition(BitInput input)
        {
            int code = 0;
            for (int length = 1; length <= 8; length++)
            {
                code = (code << 1) | input.ReadBit();
                int upper = PositionUpper(code, length);
                if (upper >= 0)
                    return (upper << 6) | input.ReadBits(6);
            }
            throw new TribesLzhEndException(input.Position);
        }

        private static int PositionUpper(int code, int length)
        {
            if (length == 3 && code == 0)
                return 0;
            if (length == 4 && code >= 2 && code <= 4)
                return code - 1;
            if (length == 5 && code >= 10 && code <= 17)
                return code - 6;
            if (length == 6 && code >= 36 && code <= 47)
                return code - 24;
            if (length == 7 && code >= 96 && code <= 119)
                return code - 72;
            if (length == 8 && code >= 240 && code <= 255)
                return code - 192;
            return -1;
        }

        private sealed class BitInput
        {
            private readonly byte[] _source;
            private readonly TribesBoundedReader _reader;
            private readonly int _start;
            private readonly int _length;
            private ushort _buffer;
            private int _bitCount;

            public BitInput(byte[] source)
            {
                _source = source;
                _length = source.Length;
            }

            public BitInput(TribesBoundedReader reader, int start)
            {
                _reader = reader;
                _start = start;
                _length = reader.Length - start;
            }

            public int Position { get; private set; }
            public bool UnreadBitsAreZero => _buffer == 0;

            public int ReadBit()
            {
                Fill();
                int value = (_buffer & 0x8000) == 0 ? 0 : 1;
                _buffer = unchecked((ushort)(_buffer << 1));
                _bitCount--;
                return value;
            }

            public int ReadBits(int count)
            {
                int value = 0;
                for (int index = 0; index < count; index++)
                    value = (value << 1) | ReadBit();
                return value;
            }

            private void Fill()
            {
                while (_bitCount <= 8)
                {
                    if (Position >= _length)
                        throw new TribesLzhEndException(Position);
                    byte next = _source != null
                        ? _source[Position]
                        : _reader.ReadByte(_start + Position, "lzh.bits");
                    _buffer |= unchecked((ushort)(
                        next << (8 - _bitCount)));
                    Position++;
                    _bitCount += 8;
                }
            }
        }

        private sealed class AdaptiveTree
        {
            private readonly BitInput _input;
            private readonly int[] _frequency = new int[TableSize + 1];
            private readonly int[] _parent = new int[TableSize + SymbolCount];
            private readonly int[] _child = new int[TableSize];

            public AdaptiveTree(BitInput input)
            {
                _input = input;
                for (int index = 0; index < SymbolCount; index++)
                {
                    _frequency[index] = 1;
                    _child[index] = index + TableSize;
                    _parent[index + TableSize] = index;
                }
                int leaf = 0;
                for (int node = SymbolCount; node <= Root; node++)
                {
                    _frequency[node] = _frequency[leaf] +
                        _frequency[leaf + 1];
                    _child[node] = leaf;
                    _parent[leaf] = node;
                    _parent[leaf + 1] = node;
                    leaf += 2;
                }
                _frequency[TableSize] = 0xffff;
                _parent[Root] = 0;
            }

            public int DecodeSymbol()
            {
                int node = _child[Root];
                while (node < TableSize)
                    node = _child[node + _input.ReadBit()];
                int symbol = node - TableSize;
                Update(symbol);
                return symbol;
            }

            private void Update(int symbol)
            {
                if (_frequency[Root] == MaximumFrequency)
                    Rebuild();
                int node = _parent[symbol + TableSize];
                do
                {
                    int nextFrequency = ++_frequency[node];
                    int swap = node + 1;
                    if (nextFrequency > _frequency[swap])
                    {
                        while (nextFrequency > _frequency[++swap])
                        {
                        }
                        swap--;
                        _frequency[node] = _frequency[swap];
                        _frequency[swap] = nextFrequency;

                        int first = _child[node];
                        _parent[first] = swap;
                        if (first < TableSize)
                            _parent[first + 1] = swap;
                        int second = _child[swap];
                        _child[swap] = first;
                        _parent[second] = node;
                        if (second < TableSize)
                            _parent[second + 1] = node;
                        _child[node] = second;
                        node = swap;
                    }
                }
                while ((node = _parent[node]) != 0);
            }

            private void Rebuild()
            {
                int leafCount = 0;
                for (int index = 0; index < TableSize; index++)
                {
                    if (_child[index] < TableSize)
                        continue;
                    _frequency[leafCount] = (_frequency[index] + 1) / 2;
                    _child[leafCount++] = _child[index];
                }

                int leaf = 0;
                for (int node = SymbolCount; node < TableSize; node++)
                {
                    int frequency = _frequency[leaf] + _frequency[leaf + 1];
                    int insert = node - 1;
                    while (insert >= 0 && frequency < _frequency[insert])
                        insert--;
                    insert++;
                    Array.Copy(_frequency, insert, _frequency, insert + 1,
                        node - insert);
                    Array.Copy(_child, insert, _child, insert + 1,
                        node - insert);
                    _frequency[insert] = frequency;
                    _child[insert] = leaf;
                    leaf += 2;
                }

                for (int node = 0; node < TableSize; node++)
                {
                    int child = _child[node];
                    if (child >= TableSize)
                        _parent[child] = node;
                    else
                    {
                        _parent[child] = node;
                        _parent[child + 1] = node;
                    }
                }
            }
        }

        private sealed class TribesLzhEndException : Exception
        {
            public TribesLzhEndException(int offset)
            {
                Offset = offset;
            }

            public int Offset { get; }
        }
    }
}
