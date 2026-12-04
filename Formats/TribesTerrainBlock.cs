using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public enum TribesTerrainSplit
    {
        Diagonal45 = 0,
        Diagonal135 = 1,
    }

    public struct TribesTerrainMaterial
    {
        public TribesTerrainMaterial(byte flags, byte index)
        {
            Flags = flags;
            Index = index;
        }

        public byte Flags { get; }
        public byte Index { get; }
        public int Orientation => Flags & 7;
        public int EmptyLevel => (Flags >> 3) & 7;
        public bool IsEdited => (Flags & 64) != 0;
        public bool IsCorner => (Flags & 128) != 0;
    }

    public sealed class TribesTerrainPinMap
    {
        private readonly byte[] _bytes;

        internal TribesTerrainPinMap(byte[] bytes)
        {
            _bytes = (byte[])bytes.Clone();
        }

        public int ByteLength => _bytes.Length;
        public byte[] ToArray() => (byte[])_bytes.Clone();
    }

    public struct TribesTerrainHrlmRecord
    {
        public TribesTerrainHrlmRecord(
            short x,
            short y,
            byte flags,
            byte compression,
            byte resolutions,
            byte colorCount,
            uint color)
        {
            X = x;
            Y = y;
            Flags = flags;
            Compression = compression;
            Resolutions = resolutions;
            ColorCount = colorCount;
            Color = color;
        }

        public short X { get; }
        public short Y { get; }
        public byte Flags { get; }
        public byte Compression { get; }
        public byte Resolutions { get; }
        public byte ColorCount { get; }
        public uint Color { get; }
    }

    public sealed class TribesTerrainHrlmList
    {
        private readonly ushort[] _colorPool;
        private readonly byte[] _indexTable;
        private readonly uint[] _treeTable;

        internal TribesTerrainHrlmList(
            int version,
            TribesTerrainHrlmRecord[] records,
            ushort[] colorPool,
            byte[] indexTable,
            uint[] treeTable)
        {
            Version = version;
            Records = new ReadOnlyCollection<TribesTerrainHrlmRecord>(
                (TribesTerrainHrlmRecord[])records.Clone());
            _colorPool = (ushort[])colorPool.Clone();
            _indexTable = (byte[])indexTable.Clone();
            _treeTable = (uint[])treeTable.Clone();
        }

        public int Version { get; }
        public IReadOnlyList<TribesTerrainHrlmRecord> Records { get; }
        public ushort[] CopyColorPool() => (ushort[])_colorPool.Clone();
        public byte[] CopyIndexTable() => (byte[])_indexTable.Clone();
        public uint[] CopyTreeTable() => (uint[])_treeTable.Clone();
    }

    public sealed class TribesTerrainBlock
    {
        private readonly float[] _heights;
        private readonly ushort[] _lightMap;
        private readonly byte[] _alternativeHiresLightMap;

        internal TribesTerrainBlock(
            int version,
            string name,
            int detailCount,
            int lightScale,
            float minimumHeight,
            float maximumHeight,
            TribesInt2 size,
            float[] heights,
            TribesTerrainMaterial[] materials,
            TribesTerrainPinMap[] pinMaps,
            int lightMapWidth,
            ushort[] lightMap,
            byte[] alternativeHiresLightMap,
            TribesTerrainHrlmList hrlm)
        {
            Version = version;
            Name = name;
            DetailCount = detailCount;
            LightScale = lightScale;
            MinimumHeight = minimumHeight;
            MaximumHeight = maximumHeight;
            Size = size;
            _heights = (float[])heights.Clone();
            Materials = new ReadOnlyCollection<TribesTerrainMaterial>(
                (TribesTerrainMaterial[])materials.Clone());
            PinMaps = new ReadOnlyCollection<TribesTerrainPinMap>(
                (TribesTerrainPinMap[])pinMaps.Clone());
            LightMapWidth = lightMapWidth;
            _lightMap = (ushort[])lightMap.Clone();
            _alternativeHiresLightMap =
                (byte[])alternativeHiresLightMap.Clone();
            Hrlm = hrlm;
        }

        public int Version { get; }
        public string Name { get; }
        public int DetailCount { get; }
        public int LightScale { get; }
        public float MinimumHeight { get; }
        public float MaximumHeight { get; }
        public TribesInt2 Size { get; }
        public IReadOnlyList<TribesTerrainMaterial> Materials { get; }
        public IReadOnlyList<TribesTerrainPinMap> PinMaps { get; }
        public int LightMapWidth { get; }
        public TribesTerrainHrlmList Hrlm { get; }
        public float[] CopyHeights() => (float[])_heights.Clone();
        public ushort[] CopyLightMap() => (ushort[])_lightMap.Clone();
        public byte[] CopyAlternativeHiresLightMap() =>
            (byte[])_alternativeHiresLightMap.Clone();

        public float HeightAt(int x, int y)
        {
            if (x < 0 || x > Size.X)
                throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y > Size.Y)
                throw new ArgumentOutOfRangeException(nameof(y));
            return _heights[y * (Size.X + 1) + x];
        }

        public TribesTerrainMaterial MaterialAt(int x, int y)
        {
            if (x < 0 || x >= Size.X)
                throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Size.Y)
                throw new ArgumentOutOfRangeException(nameof(y));
            return Materials[y * Size.X + x];
        }

        public static TribesTerrainSplit SplitAt(int x, int y) =>
            ((x ^ y) & 1) == 0
                ? TribesTerrainSplit.Diagonal45
                : TribesTerrainSplit.Diagonal135;
    }

    public static class TribesTerrainBlockDecoder
    {
        private const uint DwordAlignmentFlag = 0x80000000u;
        private const int PinMapLevels = 11;

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesTerrainBlock block,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            block = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader root = snapshot.OpenReader();
                if (root.ReadAscii(0, 4, "magic") != "GBLK")
                    return Fail(snapshot, 0, "magic", "GBLK", "mismatch",
                        out diagnostic);
                uint rawSize = root.ReadUInt32LittleEndian(4, "blockSize");
                int dataSize = checked((int)(rawSize & ~DwordAlignmentFlag));
                int alignment = (rawSize & DwordAlignmentFlag) != 0 ? 4 : 2;
                int paddedSize = Align(dataSize, alignment);
                if (checked(8 + paddedSize) != root.Length)
                    return Fail(snapshot, 4, "blockSize",
                        Number(root.Length - 8), Number(paddedSize),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);
                TribesBoundedReader reader = root.Slice(8, dataSize, "gblkBlock");
                int offset = 0;
                int version = ReadInt(reader, ref offset, "version");
                if (version < 0 || version > 5)
                    return Fail(snapshot, 8, "version", "0..5",
                        Number(version), out diagnostic,
                        TribesDiagnosticCode.UnsupportedVersion);
                string name = ReadFixedName(snapshot, reader, ref offset);
                int detailCount = ReadInt(reader, ref offset, "detailCount");
                int lightScale = ReadInt(reader, ref offset, "lightScale");
                float minimumHeight = ReadFloat(
                    reader, ref offset, "heightRange.minimum");
                float maximumHeight = ReadFloat(
                    reader, ref offset, "heightRange.maximum");
                TribesInt2 size = ReadInt2(reader, ref offset, "size");
                if (detailCount <= 0 || detailCount > 11 ||
                    lightScale < -1 || lightScale > 10 ||
                    size.X <= 0 || size.Y <= 0 || size.X != size.Y ||
                    size.X > snapshot.Limits.MaximumCollectionCount ||
                    !Finite(minimumHeight) || !Finite(maximumHeight) ||
                    minimumHeight > maximumHeight)
                    return Fail(snapshot, 8, "blockHeader",
                        "bounded detail/light/size/range", "invalid",
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);

                int heightWidth = checked(size.X + 1);
                long heightCount = checked((long)heightWidth * (size.Y + 1));
                if (!TryGetExpandedByteCount(
                        snapshot, heightCount, 4, "heights",
                        out int heightBytes, out diagnostic))
                    return false;
                long collectionCount = 0;
                if (!TryAddCollectionCount(
                        snapshot, ref collectionCount, heightCount,
                        checked(8L + offset), out diagnostic))
                    return false;
                var heights = new float[(int)heightCount];
                if (version == 0)
                {
                    for (int index = 0; index < heights.Length; index++)
                        heights[index] = ReadFinite(
                            snapshot, reader, ref offset, "height");
                }
                else if (version < 4 && !TryReadRowCompressedHeights(
                        snapshot, reader, ref offset, size, heights,
                        out diagnostic))
                    return false;
                else if (version >= 4)
                {
                    if (!TryReadCompressedBlock(
                            snapshot, reader, ref offset, heightBytes,
                            "heights", out byte[] expanded,
                            out diagnostic))
                        return false;
                    for (int index = 0; index < heights.Length; index++)
                    {
                        heights[index] = ReadSingle(expanded, index * 4);
                        if (!Finite(heights[index]))
                            return Fail(snapshot, 8, "heights",
                                "finite expansion", "non-finite",
                                out diagnostic);
                    }
                }

                long materialCount = checked((long)size.X * size.Y);
                if (!TryGetExpandedByteCount(
                        snapshot, materialCount, 2, "materials",
                        out int materialBytes, out diagnostic))
                    return false;
                if (!TryAddCollectionCount(
                        snapshot, ref collectionCount, materialCount,
                        checked(8L + offset), out diagnostic))
                    return false;
                var materials = new TribesTerrainMaterial[(int)materialCount];
                if (version < 4)
                {
                    for (int index = 0; index < materials.Length; index++)
                    {
                        materials[index] = new TribesTerrainMaterial(
                            reader.ReadByte(offset++, "material.flags"),
                            reader.ReadByte(offset++, "material.index"));
                    }
                }
                else
                {
                    if (!TryReadCompressedBlock(
                            snapshot, reader, ref offset, materialBytes,
                            "materials", out byte[] expanded,
                            out diagnostic))
                        return false;
                    for (int index = 0; index < materials.Length; index++)
                    {
                        materials[index] = new TribesTerrainMaterial(
                            expanded[index * 2], expanded[index * 2 + 1]);
                    }
                }

                if (!TryAddCollectionCount(
                        snapshot, ref collectionCount, PinMapLevels,
                        checked(8L + offset), out diagnostic))
                    return false;
                var pins = new TribesTerrainPinMap[PinMapLevels];
                for (int level = 0; level < pins.Length; level++)
                {
                    byte[] bytes = Array.Empty<byte>();
                    if (version >= 2)
                    {
                        int length = reader.ReadUInt16LittleEndian(
                            offset, "pinMap.length");
                        offset = checked(offset + 2);
                        if (!TryAddCollectionCount(
                                snapshot, ref collectionCount, length,
                                checked(8L + offset - 2), out diagnostic))
                            return false;
                        bytes = reader.ReadBytes(offset, length, "pinMap");
                        offset = checked(offset + length);
                    }
                    pins[level] = new TribesTerrainPinMap(bytes);
                }

                int lightMapWidth = 0;
                ushort[] lightMap = Array.Empty<ushort>();
                if (lightScale != -1)
                {
                    long lightSide = checked(((long)size.X << lightScale) + 1);
                    if (lightSide > int.MaxValue)
                        return Fail(snapshot, 8, "lightMap.width",
                            "bounded width", Number(lightSide),
                            out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    lightMapWidth = (int)lightSide;
                    long lightCount = checked((long)lightMapWidth * lightMapWidth);
                    if (!TryGetExpandedByteCount(
                            snapshot, lightCount, 2, "lightMap",
                            out int lightBytes, out diagnostic))
                        return false;
                    if (!TryAddCollectionCount(
                            snapshot, ref collectionCount, lightCount,
                            checked(8L + offset), out diagnostic))
                        return false;
                    lightMap = new ushort[(int)lightCount];
                    if (version < 4)
                    {
                        for (int index = 0; index < lightMap.Length; index++)
                        {
                            lightMap[index] = reader.ReadUInt16LittleEndian(
                                offset, "lightMap");
                            offset = checked(offset + 2);
                        }
                    }
                    else
                    {
                        if (!TryReadCompressedBlock(
                                snapshot, reader, ref offset, lightBytes,
                                "lightMap", out byte[] expanded,
                                out diagnostic))
                            return false;
                        for (int index = 0; index < lightMap.Length; index++)
                        {
                            int byteOffset = index * 2;
                            lightMap[index] = unchecked((ushort)(
                                expanded[byteOffset] |
                                expanded[byteOffset + 1] << 8));
                        }
                    }
                }

                byte[] alternativeHiresLightMap = Array.Empty<byte>();
                if (version > 4)
                {
                    int length = ReadInt(
                        reader, ref offset, "alternativeHiresLightMap.length");
                    reader.CheckedByteCount(
                        length, 1, "alternativeHiresLightMap");
                    if (!TryAddCollectionCount(
                            snapshot, ref collectionCount, length,
                            checked(8L + offset - 4), out diagnostic))
                        return false;
                    alternativeHiresLightMap = reader.ReadBytes(
                        offset, length, "alternativeHiresLightMap");
                    offset = checked(offset + length);
                }

                TribesTerrainHrlmList hrlm = null;
                if (version >= 3 && !TryReadHrlm(
                        snapshot, reader, ref offset, ref collectionCount,
                        out hrlm,
                        out diagnostic))
                    return false;

                if (offset != reader.Length)
                    return Fail(snapshot, checked(8L + offset), "gblkData",
                        "exact field consumption", Number(reader.Length - offset),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);
                block = new TribesTerrainBlock(
                    version, name, detailCount, lightScale,
                    minimumHeight, maximumHeight, size, heights, materials,
                    pins, lightMapWidth, lightMap,
                    alternativeHiresLightMap, hrlm);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (TribesFormatException exception)
            {
                diagnostic = exception.Diagnostic;
                return false;
            }
            catch (OverflowException)
            {
                return Fail(snapshot, 0, "gblkLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool TryReadCompressedBlock(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            int expectedBytes,
            string field,
            out byte[] expanded,
            out TribesDiagnostic diagnostic)
        {
            expanded = Array.Empty<byte>();
            int declaredBytes = ReadInt(
                reader, ref offset, field + ".expandedBytes");
            if (declaredBytes != expectedBytes)
                return Fail(snapshot, checked(8L + offset - 4),
                    field + ".expandedBytes", Number(expectedBytes),
                    Number(declaredBytes), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            if (!TribesLzh.TryExpand(
                    reader, offset, expectedBytes, out expanded,
                    out int consumed, out TribesDiagnostic lzhDiagnostic,
                    snapshot.LogicalPath, snapshot.Limits,
                    snapshot.Limits.MaximumCollectionCount))
            {
                diagnostic = new TribesDiagnostic(
                    lzhDiagnostic.Code, lzhDiagnostic.LogicalPath,
                    checked(8L + offset + lzhDiagnostic.Offset),
                    field + "." + lzhDiagnostic.Field,
                    lzhDiagnostic.Expected, lzhDiagnostic.Actual);
                return false;
            }
            offset = checked(offset + consumed);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadHrlm(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            ref long collectionCount,
            out TribesTerrainHrlmList hrlm,
            out TribesDiagnostic diagnostic)
        {
            hrlm = null;
            int version = ReadInt(reader, ref offset, "hrlm.version");
            if (version == 0)
            {
                hrlm = new TribesTerrainHrlmList(
                    0, Array.Empty<TribesTerrainHrlmRecord>(),
                    Array.Empty<ushort>(), Array.Empty<byte>(),
                    Array.Empty<uint>());
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (version != 3)
                return Fail(snapshot, checked(8L + offset - 4),
                    "hrlm.version", "0 or 3", Number(version),
                    out diagnostic, TribesDiagnosticCode.UnsupportedVersion);

            int recordCount = ReadInt(reader, ref offset, "hrlm.recordCount");
            int colorCount = ReadInt(reader, ref offset, "hrlm.colorPoolCount");
            int indexCount = ReadInt(reader, ref offset, "hrlm.indexTableCount");
            int treeCount = ReadInt(reader, ref offset, "hrlm.treeTableCount");
            reader.CheckedByteCount(recordCount, 12, "hrlm.records");
            reader.CheckedByteCount(colorCount, 2, "hrlm.colorPool");
            reader.CheckedByteCount(indexCount, 1, "hrlm.indexTable");
            reader.CheckedByteCount(treeCount, 4, "hrlm.treeTable");
            if (!TryAddCollectionCount(
                    snapshot, ref collectionCount,
                    checked((long)recordCount + colorCount + indexCount +
                        treeCount), checked(8L + offset - 16), out diagnostic))
                return false;

            var records = new TribesTerrainHrlmRecord[recordCount];
            for (int index = 0; index < records.Length; index++)
            {
                short x = reader.ReadInt16LittleEndian(offset, "hrlm.x");
                offset = checked(offset + 2);
                short y = reader.ReadInt16LittleEndian(offset, "hrlm.y");
                offset = checked(offset + 2);
                byte flags = reader.ReadByte(offset++, "hrlm.flags");
                byte compression = reader.ReadByte(
                    offset++, "hrlm.compression");
                byte resolutions = reader.ReadByte(
                    offset++, "hrlm.resolutions");
                byte colors = reader.ReadByte(offset++, "hrlm.colorCount");
                uint color = reader.ReadUInt32LittleEndian(offset, "hrlm.color");
                offset = checked(offset + 4);
                if (compression > 5 || (resolutions & 0xc0) != 0)
                    return Fail(snapshot, checked(8L + offset - 8),
                        "hrlm.record", "known compression/resolution bits",
                        "invalid", out diagnostic,
                        TribesDiagnosticCode.MalformedHeader);
                records[index] = new TribesTerrainHrlmRecord(
                    x, y, flags, compression, resolutions, colors, color);
            }

            var colorPool = new ushort[colorCount];
            for (int index = 0; index < colorPool.Length; index++)
            {
                colorPool[index] = reader.ReadUInt16LittleEndian(
                    offset, "hrlm.colorPool");
                offset = checked(offset + 2);
            }
            byte[] indexTable = reader.ReadBytes(
                offset, indexCount, "hrlm.indexTable");
            offset = checked(offset + indexCount);
            var treeTable = new uint[treeCount];
            for (int index = 0; index < treeTable.Length; index++)
            {
                treeTable[index] = reader.ReadUInt32LittleEndian(
                    offset, "hrlm.treeTable");
                offset = checked(offset + 4);
            }

            hrlm = new TribesTerrainHrlmList(
                version, records, colorPool, indexTable, treeTable);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryAddCollectionCount(
            TribesInputSnapshot snapshot,
            ref long aggregate,
            long count,
            long offset,
            out TribesDiagnostic diagnostic)
        {
            aggregate = checked(aggregate + count);
            if (aggregate > snapshot.Limits.MaximumCollectionCount)
                return Fail(snapshot, offset, "collectionAggregate",
                    "bounded aggregate count", Number(aggregate),
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryGetExpandedByteCount(
            TribesInputSnapshot snapshot,
            long count,
            int elementBytes,
            string field,
            out int bytes,
            out TribesDiagnostic diagnostic)
        {
            bytes = 0;
            long expandedBytes = checked(count * elementBytes);
            if (count < 0 || count > snapshot.Limits.MaximumCollectionCount ||
                expandedBytes > snapshot.Limits.MaximumInputBytes ||
                expandedBytes > int.MaxValue)
                return Fail(snapshot, 8, field,
                    "count fitting bounded expansion", Number(count),
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            bytes = (int)expandedBytes;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadRowCompressedHeights(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            TribesInt2 size,
            float[] heights,
            out TribesDiagnostic diagnostic)
        {
            int width = size.X + 1;
            for (int x = 0; x < width; x++)
                heights[x] = ReadFinite(
                    snapshot, reader, ref offset, "height.top");
            for (int y = 1; y < size.Y; y++)
            {
                float deltaScale = ReadFinite(
                    snapshot, reader, ref offset, "height.deltaScale");
                int row = y * width;
                heights[row] = ReadFinite(
                    snapshot, reader, ref offset, "height.leading");
                for (int x = 1; x < size.X; x++)
                {
                    sbyte delta = unchecked((sbyte)reader.ReadByte(
                        offset++, "height.delta"));
                    float value = heights[row + x - 1] + delta * deltaScale;
                    if (!Finite(value))
                        return Fail(snapshot, checked(8L + offset - 1),
                            "height.delta", "finite expansion", "non-finite",
                            out diagnostic);
                    heights[row + x] = value;
                }
                heights[row + size.X] = ReadFinite(
                    snapshot, reader, ref offset, "height.trailing");
            }
            int bottom = size.Y * width;
            for (int x = 0; x < width; x++)
                heights[bottom + x] = ReadFinite(
                    snapshot, reader, ref offset, "height.bottom");
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static string ReadFixedName(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset)
        {
            byte[] bytes = reader.ReadBytes(offset, 16, "name");
            offset = checked(offset + 16);
            int terminator = Array.IndexOf(bytes, (byte)0);
            int length = terminator < 0 ? bytes.Length : terminator;
            for (int index = 0; index < length; index++)
            {
                if (bytes[index] < 0x20 || bytes[index] > 0x7e)
                    throw new TribesFormatException(new TribesDiagnostic(
                        TribesDiagnosticCode.InvalidEncoding,
                        snapshot.LogicalPath, 8L + offset - 16 + index, "name",
                        "printable ASCII", bytes[index].ToString("x2")));
            }
            for (int index = length + (terminator < 0 ? 0 : 1);
                index < bytes.Length; index++)
            {
                if (bytes[index] != 0)
                    throw new TribesFormatException(new TribesDiagnostic(
                        TribesDiagnosticCode.MalformedHeader,
                        snapshot.LogicalPath, 8L + offset - 16 + index,
                        "name.padding",
                        "zero", "nonzero"));
            }
            return System.Text.Encoding.ASCII.GetString(bytes, 0, length);
        }

        private static float ReadFinite(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            string field)
        {
            float value = ReadFloat(reader, ref offset, field);
            if (!Finite(value))
            {
                throw new TribesFormatException(new TribesDiagnostic(
                    TribesDiagnosticCode.MalformedHeader,
                    snapshot.LogicalPath, checked(8L + offset - 4), field,
                    "finite single", "non-finite"));
            }
            return value;
        }

        private static int ReadInt(
            TribesBoundedReader reader, ref int offset, string field)
        {
            int value = reader.ReadInt32LittleEndian(offset, field);
            offset = checked(offset + 4);
            return value;
        }

        private static float ReadFloat(
            TribesBoundedReader reader, ref int offset, string field)
        {
            float value = reader.ReadSingleLittleEndian(offset, field);
            offset = checked(offset + 4);
            return value;
        }

        private static float ReadSingle(byte[] bytes, int offset)
        {
            int bits = unchecked(bytes[offset] |
                bytes[offset + 1] << 8 |
                bytes[offset + 2] << 16 |
                bytes[offset + 3] << 24);
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        private static TribesInt2 ReadInt2(
            TribesBoundedReader reader, ref int offset, string field)
        {
            return new TribesInt2(
                ReadInt(reader, ref offset, field + ".x"),
                ReadInt(reader, ref offset, field + ".y"));
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static int Align(int value, int alignment) =>
            checked((value + alignment - 1) & ~(alignment - 1));

        private static bool Fail(
            TribesInputSnapshot snapshot,
            long offset,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.MalformedHeader)
        {
            diagnostic = new TribesDiagnostic(
                code, snapshot.LogicalPath, offset, field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }
}
