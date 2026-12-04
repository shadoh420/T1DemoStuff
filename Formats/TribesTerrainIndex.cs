using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesInt2
    {
        public TribesInt2(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }
        public int Y { get; }
    }

    public struct TribesFloat3
    {
        public TribesFloat3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
    }

    public sealed class TribesTerrainBlockReference
    {
        internal TribesTerrainBlockReference(
            int blockId,
            string name,
            string logicalPath)
        {
            BlockId = blockId;
            Name = name;
            LogicalPath = logicalPath;
        }

        public int BlockId { get; }
        public string Name { get; }
        public string LogicalPath { get; }
    }

    public sealed class TribesTerrainIndex
    {
        internal TribesTerrainIndex(
            string logicalPath,
            int version,
            string materialListPath,
            int lastBlockId,
            int detailCount,
            int scale,
            TribesFloat3 boundsMinimum,
            TribesFloat3 boundsMaximum,
            TribesInt2 origin,
            float minimumHeight,
            float maximumHeight,
            TribesInt2 size,
            int blockPattern,
            int[] blockMap,
            TribesTerrainBlockReference[] blocks)
        {
            LogicalPath = logicalPath;
            Version = version;
            MaterialListPath = materialListPath;
            LastBlockId = lastBlockId;
            DetailCount = detailCount;
            Scale = scale;
            BoundsMinimum = boundsMinimum;
            BoundsMaximum = boundsMaximum;
            Origin = origin;
            MinimumHeight = minimumHeight;
            MaximumHeight = maximumHeight;
            Size = size;
            BlockPattern = blockPattern;
            BlockMap = new ReadOnlyCollection<int>((int[])blockMap.Clone());
            Blocks = new ReadOnlyCollection<TribesTerrainBlockReference>(
                (TribesTerrainBlockReference[])blocks.Clone());
        }

        public int Version { get; }
        public string LogicalPath { get; }
        public string MaterialListPath { get; }
        public int LastBlockId { get; }
        public int DetailCount { get; }
        public int Scale { get; }
        public TribesFloat3 BoundsMinimum { get; }
        public TribesFloat3 BoundsMaximum { get; }
        public TribesInt2 Origin { get; }
        public float MinimumHeight { get; }
        public float MaximumHeight { get; }
        public TribesInt2 Size { get; }
        public int BlockPattern { get; }
        public IReadOnlyList<int> BlockMap { get; }
        public IReadOnlyList<TribesTerrainBlockReference> Blocks { get; }
    }

    public static class TribesTerrainIndexDecoder
    {
        private const uint DwordAlignmentFlag = 0x80000000u;

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesTerrainIndex terrain,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            terrain = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader root = snapshot.OpenReader();
                if (root.ReadAscii(0, 4, "magic") != "GFIL")
                    return Fail(snapshot, 0, "magic", "GFIL", "mismatch",
                        out diagnostic);
                uint rawSize = root.ReadUInt32LittleEndian(4, "blockSize");
                int dataSize = checked((int)(rawSize & ~DwordAlignmentFlag));
                int alignment = (rawSize & DwordAlignmentFlag) != 0 ? 4 : 2;
                int paddedSize = Align(dataSize, alignment);
                if (checked(8 + paddedSize) != root.Length)
                    return Fail(snapshot, 4, "blockSize",
                        Number(root.Length - 8), Number(paddedSize),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);
                TribesBoundedReader reader = root.Slice(8, dataSize, "gfilBlock");
                int offset = 0;
                int version = ReadInt(reader, ref offset, "version");
                if (version < 0 || version > 1)
                    return Fail(snapshot, 8, "version", "0 or 1",
                        Number(version), out diagnostic,
                        TribesDiagnosticCode.UnsupportedVersion);
                if (!TryReadString(snapshot, reader, ref offset,
                        "materialListName",
                        out string storedMaterial, out diagnostic))
                    return false;
                if (!TryMaterialPath(storedMaterial,
                        out string materialPath, out diagnostic))
                    return false;

                int lastBlockId = ReadInt(reader, ref offset, "lastBlockId");
                int detailCount = ReadInt(reader, ref offset, "detailCount");
                int scale = ReadInt(reader, ref offset, "scale");
                if (lastBlockId < 0 || detailCount <= 0 || detailCount > 11 ||
                    scale < 0 || scale > 30 || detailCount + scale > 31)
                    return Fail(snapshot, checked(8L + offset - 12),
                        "terrainCounts", "bounded IDs/detail/scale",
                        lastBlockId + "/" + detailCount + "/" + scale,
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);

                TribesFloat3 boundsMinimum = ReadFloat3(
                    reader, ref offset, "bounds.minimum");
                TribesFloat3 boundsMaximum = ReadFloat3(
                    reader, ref offset, "bounds.maximum");
                TribesInt2 origin = ReadInt2(reader, ref offset, "origin");
                float minimumHeight = ReadFloat(
                    reader, ref offset, "heightRange.minimum");
                float maximumHeight = ReadFloat(
                    reader, ref offset, "heightRange.maximum");
                // 1.11 loads terrain whose stored bounds are leftover garbage (57 of the 191 missions on a full
                // 1.11 server, Catacombs and Close_Combat among them; Peak Performance too), and nothing here reads
                // them: such bounds are kept as zero. The height range must still be valid.
                if (!Ordered(boundsMinimum, boundsMaximum))
                {
                    boundsMinimum = new TribesFloat3(0f, 0f, 0f);
                    boundsMaximum = new TribesFloat3(0f, 0f, 0f);
                }
                if (!Finite(minimumHeight) || !Finite(maximumHeight) ||
                    minimumHeight > maximumHeight)
                    return Fail(snapshot, checked(8L + offset - 40),
                        "terrainBounds", "finite ordered bounds and heights",
                        "invalid", out diagnostic);

                TribesInt2 size = ReadInt2(reader, ref offset, "size");
                if (size.X <= 0 || size.Y <= 0 ||
                    size.X > snapshot.Limits.MaximumCollectionCount ||
                    size.Y > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, checked(8L + offset - 8), "size",
                        "positive bounded dimensions",
                        size.X + "x" + size.Y, out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                int blockPattern = version == 1
                    ? ReadInt(reader, ref offset, "blockPattern")
                    : 0;
                if (blockPattern < 0 || blockPattern > 2)
                    return Fail(snapshot, checked(8L + offset - 4),
                        "blockPattern", "0..2", Number(blockPattern),
                        out diagnostic);

                long blockCount = checked((long)size.X * size.Y);
                reader.CheckedByteCount(blockCount, 4, "blockMap");
                var blockMap = new int[(int)blockCount];
                for (int index = 0; index < blockMap.Length; index++)
                    blockMap[index] = ReadInt(reader, ref offset, "blockMap");

                int referenceCount = ReadInt(
                    reader, ref offset, "blockReferenceCount");
                if (referenceCount < 0 ||
                    referenceCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, checked(8L + offset - 4),
                        "blockReferenceCount", "bounded nonnegative count",
                        Number(referenceCount), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                long collectionCount = checked(blockCount + referenceCount);
                if (collectionCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, checked(8L + offset - 4),
                        "collectionAggregate", "bounded aggregate count",
                        Number(collectionCount), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                int minimumReferenceBytes = reader.CheckedByteCount(
                    referenceCount, 8, "blockReferences");
                if (minimumReferenceBytes > reader.Length - offset)
                    return Fail(snapshot, checked(8L + offset),
                        "blockReferences",
                        "minimum bytes for declared references",
                        Number(reader.Length - offset), out diagnostic,
                        TribesDiagnosticCode.UnexpectedEnd);
                var ids = new HashSet<int>();
                var references = new TribesTerrainBlockReference[referenceCount];
                for (int index = 0; index < references.Length; index++)
                {
                    int blockId = ReadInt(reader, ref offset, "blockId");
                    if (blockId < 0 || !ids.Add(blockId))
                        return Fail(snapshot, checked(8L + offset - 4),
                            "blockId", "unique nonnegative ID",
                            Number(blockId), out diagnostic,
                            blockId < 0
                                ? TribesDiagnosticCode.CountOutOfRange
                                : TribesDiagnosticCode.DuplicateIdentifier);
                    if (!TryReadString(snapshot, reader, ref offset,
                            "blockName", out string name, out diagnostic))
                        return false;
                    references[index] = new TribesTerrainBlockReference(
                        blockId, name,
                        BlockPath(snapshot.LogicalPath, blockId));
                }
                for (int index = 0; index < blockMap.Length; index++)
                {
                    if (!ids.Contains(blockMap[index]))
                        return Fail(snapshot, 8, "blockMapId",
                            "ID present in block references",
                            Number(blockMap[index]), out diagnostic,
                            TribesDiagnosticCode.ResourceMissing);
                }
                if (offset != reader.Length)
                    return Fail(snapshot, checked(8L + offset), "gfilData",
                        "exact field consumption", Number(reader.Length - offset),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);
                terrain = new TribesTerrainIndex(
                    snapshot.LogicalPath, version, materialPath, lastBlockId,
                    detailCount, scale,
                    boundsMinimum, boundsMaximum, origin,
                    minimumHeight, maximumHeight, size, blockPattern,
                    blockMap, references);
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
                return Fail(snapshot, 0, "gfilLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool TryReadString(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            string field,
            out string value,
            out TribesDiagnostic diagnostic)
        {
            int length = ReadInt(reader, ref offset, field + ".length");
            if (length < 0 || length > reader.MaximumStringBytes)
            {
                value = string.Empty;
                return Fail(snapshot, checked(8L + offset - 4), field,
                    "bounded ASCII", Number(length), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            }
            value = reader.ReadAscii(offset, length, field);
            offset = checked(offset + length);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryMaterialPath(
            string stored,
            out string canonical,
            out TribesDiagnostic diagnostic)
        {
            canonical = string.Empty;
            if (stored.Length == 0)
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (!TribesResourcePath.TryCanonicalize(
                    stored, out string path, out diagnostic))
                return false;
            int slash = path.LastIndexOf('/');
            int dot = path.LastIndexOf('.');
            canonical = dot > slash
                ? path.Substring(0, dot) + ".dml"
                : path + ".dml";
            return true;
        }

        private static string BlockPath(string terrainPath, int blockId)
        {
            int slash = terrainPath.LastIndexOf('/');
            int dot = terrainPath.LastIndexOf('.');
            string stem = dot > slash
                ? terrainPath.Substring(0, dot)
                : terrainPath;
            return stem + "#" + blockId.ToString(
                CultureInfo.InvariantCulture) + ".dtb";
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

        private static TribesInt2 ReadInt2(
            TribesBoundedReader reader, ref int offset, string field)
        {
            return new TribesInt2(
                ReadInt(reader, ref offset, field + ".x"),
                ReadInt(reader, ref offset, field + ".y"));
        }

        private static TribesFloat3 ReadFloat3(
            TribesBoundedReader reader, ref int offset, string field)
        {
            return new TribesFloat3(
                ReadFloat(reader, ref offset, field + ".x"),
                ReadFloat(reader, ref offset, field + ".y"),
                ReadFloat(reader, ref offset, field + ".z"));
        }

        private static bool Ordered(TribesFloat3 minimum, TribesFloat3 maximum)
        {
            return Finite(minimum.X) && Finite(minimum.Y) && Finite(minimum.Z) &&
                Finite(maximum.X) && Finite(maximum.Y) && Finite(maximum.Z) &&
                minimum.X <= maximum.X && minimum.Y <= maximum.Y &&
                minimum.Z <= maximum.Z;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static int Align(int value, int alignment)
        {
            return checked((value + alignment - 1) & ~(alignment - 1));
        }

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
