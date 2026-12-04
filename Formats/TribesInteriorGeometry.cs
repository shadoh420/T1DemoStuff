using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorVertex
    {
        internal TribesInteriorVertex(int pointIndex, int textureIndex)
        {
            PointIndex = pointIndex;
            TextureIndex = textureIndex;
        }

        public int PointIndex { get; }
        public int TextureIndex { get; }
    }

    public sealed class TribesInteriorPlane
    {
        internal TribesInteriorPlane(TribesFloat3 normal, float distance)
        {
            Normal = normal;
            Distance = distance;
        }

        public TribesFloat3 Normal { get; }
        public float Distance { get; }
    }

    public sealed class TribesInteriorSurface
    {
        internal TribesInteriorSurface(
            bool link,
            int textureScaleShift,
            bool applyAmbient,
            bool visibleToOutside,
            bool planeFront,
            int materialIndex,
            TribesInt2 textureSize,
            TribesInt2 textureOffset,
            int planeIndex,
            int vertexIndex,
            int pointSetIndex,
            int vertexCount,
            int pointSetByteCount,
            int[] pointSet)
        {
            IsLink = link;
            TextureScaleShift = textureScaleShift;
            ApplyAmbient = applyAmbient;
            VisibleToOutside = visibleToOutside;
            PlaneFront = planeFront;
            MaterialIndex = materialIndex;
            TextureSize = textureSize;
            TextureOffset = textureOffset;
            PlaneIndex = planeIndex;
            VertexIndex = vertexIndex;
            PointSetIndex = pointSetIndex;
            VertexCount = vertexCount;
            PointSetByteCount = pointSetByteCount;
            PointSet = ReadOnly(pointSet);
        }

        public bool IsLink { get; }
        public int TextureScaleShift { get; }
        public bool ApplyAmbient { get; }
        public bool VisibleToOutside { get; }
        public bool PlaneFront { get; }
        public int MaterialIndex { get; }
        public TribesInt2 TextureSize { get; }
        public TribesInt2 TextureOffset { get; }
        public int PlaneIndex { get; }
        public int VertexIndex { get; }
        public int VertexCount { get; }
        public int PointSetIndex { get; }
        public int PointSetByteCount { get; }
        public IReadOnlyList<int> PointSet { get; }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public sealed class TribesInteriorBspNode
    {
        internal TribesInteriorBspNode(
            int planeIndex, short front, short back, short fill)
        {
            PlaneIndex = planeIndex;
            Front = front;
            Back = back;
            Fill = fill;
        }

        public int PlaneIndex { get; }
        public short Front { get; }
        public short Back { get; }
        public short Fill { get; }
    }

    public sealed class TribesInteriorBspLeaf
    {
        internal TribesInteriorBspLeaf(
            bool solid,
            bool external,
            TribesFloat3 boundsMinimum,
            TribesFloat3 boundsMaximum,
            int[] visibleLeafIndices,
            int[] surfaceIndices,
            int[] planeIndices)
        {
            IsSolid = solid;
            IsExternal = external;
            BoundsMinimum = boundsMinimum;
            BoundsMaximum = boundsMaximum;
            VisibleLeafIndices = ReadOnly(visibleLeafIndices);
            SurfaceIndices = ReadOnly(surfaceIndices);
            PlaneIndices = ReadOnly(planeIndices);
        }

        public bool IsSolid { get; }
        public bool IsExternal { get; }
        public TribesFloat3 BoundsMinimum { get; }
        public TribesFloat3 BoundsMaximum { get; }
        public IReadOnlyList<int> VisibleLeafIndices { get; }
        public IReadOnlyList<int> SurfaceIndices { get; }
        public IReadOnlyList<int> PlaneIndices { get; }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public sealed class TribesInteriorGeometry
    {
        internal TribesInteriorGeometry(
            string logicalPath,
            string sha256,
            int version,
            int buildId,
            float textureScale,
            TribesFloat3 boundsMinimum,
            TribesFloat3 boundsMaximum,
            TribesInteriorSurface[] surfaces,
            TribesInteriorBspNode[] nodes,
            TribesInteriorBspLeaf[] leaves,
            TribesInteriorVertex[] vertices,
            TribesFloat3[] points,
            TribesFloat2[] textureCoordinates,
            TribesInteriorPlane[] planes,
            int highestMipLevel,
            uint flags)
        {
            LogicalPath = logicalPath;
            Sha256 = sha256;
            Version = version;
            BuildId = buildId;
            TextureScale = textureScale;
            BoundsMinimum = boundsMinimum;
            BoundsMaximum = boundsMaximum;
            Surfaces = ReadOnly(surfaces);
            Nodes = ReadOnly(nodes);
            Leaves = ReadOnly(leaves);
            Vertices = ReadOnly(vertices);
            Points = ReadOnly(points);
            TextureCoordinates = ReadOnly(textureCoordinates);
            Planes = ReadOnly(planes);
            HighestMipLevel = highestMipLevel;
            Flags = flags;
        }

        public string LogicalPath { get; }
        public string Sha256 { get; }
        public int Version { get; }
        public int BuildId { get; }
        public float TextureScale { get; }
        public TribesFloat3 BoundsMinimum { get; }
        public TribesFloat3 BoundsMaximum { get; }
        public IReadOnlyList<TribesInteriorSurface> Surfaces { get; }
        public IReadOnlyList<TribesInteriorBspNode> Nodes { get; }
        public IReadOnlyList<TribesInteriorBspLeaf> Leaves { get; }
        public IReadOnlyList<TribesInteriorVertex> Vertices { get; }
        public IReadOnlyList<TribesFloat3> Points { get; }
        public IReadOnlyList<TribesFloat2> TextureCoordinates { get; }
        public IReadOnlyList<TribesInteriorPlane> Planes { get; }
        public int HighestMipLevel { get; }
        public uint Flags { get; }

        // Surface rectangle in level-0 texels: DarkStar itrRender.cpp and
        // itrbasiclighting.cpp both use (size + 1) << highestMipLevel for the
        // base texture and the lightmap; the offset is not shifted.
        public TribesInt2 MipScaledTextureSize(TribesInteriorSurface surface) =>
            new TribesInt2(surface.TextureSize.X << HighestMipLevel,
                surface.TextureSize.Y << HighestMipLevel);

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    // Independent implementation of the DIG v7 field behavior recorded in
    // the oracle-only provenance matrix. No oracle code or fixture is included.
    public static class TribesInteriorGeometryDecoder
    {
        private const int ReservedLeafEntries = 43;
        // Stock DIGs use 0..2; 7 keeps 256 << mip well inside int.
        private const int MaximumMipLevel = 7;

        private struct RawSurface
        {
            internal byte Bits;
            internal byte Material;
            internal byte TextureSizeX;
            internal byte TextureSizeY;
            internal byte TextureOffsetX;
            internal byte TextureOffsetY;
            internal ushort PlaneIndex;
            internal uint VertexIndex;
            internal uint PointSetIndex;
            internal byte VertexCount;
            internal byte PointSetByteCount;
        }

        private struct RawLeaf
        {
            internal bool Solid;
            internal bool External;
            internal int PvsByteCount;
            internal uint PvsIndex;
            internal int SurfaceByteCount;
            internal uint SurfaceIndex;
            internal int PlaneByteCount;
            internal uint PlaneIndex;
            internal TribesFloat3 BoundsMinimum;
            internal TribesFloat3 BoundsMaximum;
        }

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesInteriorGeometry geometry,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            geometry = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (!TryReadHeader(snapshot, reader, out int offset,
                        out diagnostic))
                    return false;

                int buildId = ReadInt(reader, ref offset, "buildId");
                float textureScale = ReadFloat(
                    reader, ref offset, "textureScale");
                TribesFloat3 boundsMinimum = ReadFloat3(
                    reader, ref offset, "bounds.minimum");
                TribesFloat3 boundsMaximum = ReadFloat3(
                    reader, ref offset, "bounds.maximum");
                if (!Finite(textureScale))
                    return Fail(snapshot, offset - 28, "textureScale",
                        "finite single", "non-finite", out diagnostic);
                if (!Ordered(boundsMinimum, boundsMaximum))
                    return Fail(snapshot, offset - 24, "bounds",
                        "finite ordered bounds", "invalid", out diagnostic);

                int[] counts = new int[9];
                string[] fields =
                {
                    "surfaces", "nodes", "solidLeaves", "emptyLeaves",
                    "bitList", "vertices", "points", "textureCoordinates",
                    "planes",
                };
                int[] sizes = { 20, 8, 12, 44, 1, 4, 12, 8, 16 };
                long aggregate = 0;
                for (int index = 0; index < counts.Length; index++)
                {
                    counts[index] = ReadCount(
                        reader, ref offset, sizes[index], fields[index]);
                    aggregate = checked(aggregate + counts[index]);
                }
                if (aggregate > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, offset - 36, "collectionAggregate",
                        "bounded aggregate count", Number(aggregate),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);

                var rawSurfaces = new RawSurface[counts[0]];
                for (int index = 0; index < rawSurfaces.Length; index++)
                {
                    RawSurface value = new RawSurface
                    {
                        Bits = reader.ReadByte(offset, "surface.flags"),
                        Material = reader.ReadByte(offset + 1,
                            "surface.material"),
                        TextureSizeX = reader.ReadByte(offset + 2,
                            "surface.textureSize.x"),
                        TextureSizeY = reader.ReadByte(offset + 3,
                            "surface.textureSize.y"),
                        TextureOffsetX = reader.ReadByte(offset + 4,
                            "surface.textureOffset.x"),
                        TextureOffsetY = reader.ReadByte(offset + 5,
                            "surface.textureOffset.y"),
                        PlaneIndex = reader.ReadUInt16LittleEndian(
                            offset + 6, "surface.planeIndex"),
                        VertexIndex = reader.ReadUInt32LittleEndian(
                            offset + 8, "surface.vertexIndex"),
                        PointSetIndex = reader.ReadUInt32LittleEndian(
                            offset + 12, "surface.pointSetIndex"),
                        VertexCount = reader.ReadByte(
                            offset + 16, "surface.vertexCount"),
                        PointSetByteCount = reader.ReadByte(
                            offset + 17, "surface.pointSetByteCount"),
                    };
                    rawSurfaces[index] = value;
                    offset += 20;
                }

                var nodes = new TribesInteriorBspNode[counts[1]];
                for (int index = 0; index < nodes.Length; index++)
                {
                    int planeIndex = reader.ReadUInt16LittleEndian(
                        offset, "node.planeIndex");
                    short front = reader.ReadInt16LittleEndian(
                        offset + 2, "node.front");
                    short back = reader.ReadInt16LittleEndian(
                        offset + 4, "node.back");
                    short fill = reader.ReadInt16LittleEndian(
                        offset + 6, "node.fill");
                    nodes[index] = new TribesInteriorBspNode(
                        planeIndex, front, back, fill);
                    offset += 8;
                }

                var rawLeaves = new RawLeaf[counts[2] + counts[3]];
                for (int index = 0; index < counts[2]; index++)
                {
                    rawLeaves[index] = new RawLeaf
                    {
                        Solid = true,
                        SurfaceIndex = reader.ReadUInt32LittleEndian(
                            offset, "solidLeaf.surfaceIndex"),
                        PlaneIndex = reader.ReadUInt32LittleEndian(
                            offset + 4, "solidLeaf.planeIndex"),
                        SurfaceByteCount = reader.ReadUInt16LittleEndian(
                            offset + 8, "solidLeaf.surfaceByteCount"),
                        PlaneByteCount = reader.ReadUInt16LittleEndian(
                            offset + 10, "solidLeaf.planeByteCount"),
                    };
                    offset += 12;
                }
                for (int index = 0; index < counts[3]; index++)
                {
                    ushort packed = reader.ReadUInt16LittleEndian(
                        offset, "emptyLeaf.pvsFlags");
                    rawLeaves[counts[2] + index] = new RawLeaf
                    {
                        External = (packed & 1) != 0,
                        PvsByteCount = packed >> 1,
                        SurfaceByteCount = reader.ReadUInt16LittleEndian(
                            offset + 2, "emptyLeaf.surfaceByteCount"),
                        PvsIndex = reader.ReadUInt32LittleEndian(
                            offset + 4, "emptyLeaf.pvsIndex"),
                        SurfaceIndex = reader.ReadUInt32LittleEndian(
                            offset + 8, "emptyLeaf.surfaceIndex"),
                        PlaneIndex = reader.ReadUInt32LittleEndian(
                            offset + 12, "emptyLeaf.planeIndex"),
                        BoundsMinimum = ReadFloat3(
                            reader, offset + 16, "emptyLeaf.bounds.minimum"),
                        BoundsMaximum = ReadFloat3(
                            reader, offset + 28, "emptyLeaf.bounds.maximum"),
                        PlaneByteCount = reader.ReadUInt16LittleEndian(
                            offset + 40, "emptyLeaf.planeByteCount"),
                    };
                    if (!Ordered(
                            rawLeaves[counts[2] + index].BoundsMinimum,
                            rawLeaves[counts[2] + index].BoundsMaximum))
                        return Fail(snapshot, offset + 16, "emptyLeaf.bounds",
                            "finite ordered bounds", "invalid", out diagnostic);
                    offset += 44;
                }

                int bitListOffset = offset;
                byte[] bits = reader.ReadBytes(offset, counts[4], "bitList");
                offset += counts[4];
                if (rawLeaves.Length != 0 && counts[3] < ReservedLeafEntries)
                    return Fail(snapshot, 0, "emptyLeaves.count",
                        "zero leaves or at least 43 reserved empty leaves",
                        Number(counts[3]), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                var vertices = new TribesInteriorVertex[counts[5]];
                for (int index = 0; index < vertices.Length; index++)
                {
                    vertices[index] = new TribesInteriorVertex(
                        reader.ReadUInt16LittleEndian(offset, "vertex.pointIndex"),
                        reader.ReadUInt16LittleEndian(
                            offset + 2, "vertex.textureIndex"));
                    offset += 4;
                }
                var points = new TribesFloat3[counts[6]];
                for (int index = 0; index < points.Length; index++)
                {
                    points[index] = ReadFloat3(reader, ref offset, "point");
                    if (!Finite(points[index]))
                        return Fail(snapshot, offset - 12, "point",
                            "finite coordinates", "non-finite", out diagnostic);
                }
                var textureCoordinates = new TribesFloat2[counts[7]];
                for (int index = 0; index < textureCoordinates.Length; index++)
                {
                    textureCoordinates[index] = new TribesFloat2(
                        ReadFloat(reader, ref offset, "textureCoordinate.x"),
                        ReadFloat(reader, ref offset, "textureCoordinate.y"));
                    if (!Finite(textureCoordinates[index].X) ||
                        !Finite(textureCoordinates[index].Y))
                        return Fail(snapshot, offset - 8, "textureCoordinate",
                            "finite coordinates", "non-finite", out diagnostic);
                }
                var planes = new TribesInteriorPlane[counts[8]];
                for (int index = 0; index < planes.Length; index++)
                {
                    TribesFloat3 normal = ReadFloat3(
                        reader, ref offset, "plane.normal");
                    float distance = ReadFloat(reader, ref offset, "plane.distance");
                    if (!Finite(normal) || !Finite(distance))
                        return Fail(snapshot, offset - 16, "plane",
                            "finite coefficients", "non-finite", out diagnostic);
                    planes[index] = new TribesInteriorPlane(normal, distance);
                }
                int highestMipLevel = ReadInt(
                    reader, ref offset, "highestMipLevel");
                if (highestMipLevel < 0 || highestMipLevel > MaximumMipLevel)
                    return Fail(snapshot, offset - 4, "highestMipLevel",
                        "0.." + MaximumMipLevel, Number(highestMipLevel),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                uint flags = reader.ReadUInt32LittleEndian(offset, "flags");
                offset += 4;
                if (offset != reader.Length)
                    return Fail(snapshot, offset, "geometryEnd",
                        "exact consumption", Number(reader.Length - offset),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);

                for (int index = 0; index < vertices.Length; index++)
                    if (vertices[index].PointIndex >= points.Length ||
                        vertices[index].TextureIndex >= textureCoordinates.Length)
                        return Fail(snapshot, 0, "vertex.indices",
                            "indices within point and texture arrays",
                            vertices[index].PointIndex + "/" +
                                vertices[index].TextureIndex,
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);

                var surfaces = new TribesInteriorSurface[rawSurfaces.Length];
                for (int index = 0; index < surfaces.Length; index++)
                {
                    RawSurface raw = rawSurfaces[index];
                    if (raw.PlaneIndex >= planes.Length ||
                        (ulong)raw.VertexIndex + raw.VertexCount >
                            (ulong)vertices.Length)
                        return Fail(snapshot, 0, "surface.indices",
                            "plane and vertex ranges within arrays",
                            raw.PlaneIndex + "/" + raw.VertexIndex + "+" +
                                raw.VertexCount,
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    if (!TryDecodeBitSet(
                            bits, bitListOffset,
                            raw.PointSetIndex, raw.PointSetByteCount,
                            points.Length, snapshot, "surface.pointSet",
                            out int[] pointSet, out diagnostic))
                        return false;
                    surfaces[index] = new TribesInteriorSurface(
                        (raw.Bits & 1) != 0,
                        (raw.Bits >> 1) & 0x0f,
                        (raw.Bits & 0x20) != 0,
                        (raw.Bits & 0x40) != 0,
                        (raw.Bits & 0x80) != 0,
                        raw.Material,
                        new TribesInt2(raw.TextureSizeX + 1,
                            raw.TextureSizeY + 1),
                        new TribesInt2(raw.TextureOffsetX, raw.TextureOffsetY),
                        raw.PlaneIndex, checked((int)raw.VertexIndex),
                        checked((int)raw.PointSetIndex), raw.VertexCount,
                        raw.PointSetByteCount, pointSet);
                }

                int totalLeafCount = rawLeaves.Length;
                var leaves = new TribesInteriorBspLeaf[totalLeafCount];
                for (int index = 0; index < leaves.Length; index++)
                {
                    RawLeaf raw = GetLeaf(
                        rawLeaves, index, counts[2]);
                    int[] pvs = Array.Empty<int>();
                    if (!raw.Solid && !TryDecodeBitSet(
                            bits, bitListOffset, raw.PvsIndex, raw.PvsByteCount,
                            totalLeafCount, snapshot, "emptyLeaf.pvs",
                            out pvs, out diagnostic))
                        return false;
                    if (!TryDecodeBitSet(
                            bits, bitListOffset,
                            raw.SurfaceIndex, raw.SurfaceByteCount,
                            surfaces.Length, snapshot, "leaf.surfaces",
                            out int[] leafSurfaces, out diagnostic) ||
                        !TryDecodeBitSet(
                            bits, bitListOffset,
                            raw.PlaneIndex, raw.PlaneByteCount,
                            planes.Length, snapshot, "leaf.planes",
                            out int[] leafPlanes, out diagnostic))
                        return false;
                    leaves[index] = new TribesInteriorBspLeaf(
                        raw.Solid, raw.External,
                        raw.BoundsMinimum, raw.BoundsMaximum,
                        pvs, leafSurfaces, leafPlanes);
                }
                for (int index = 0; index < leaves.Length; index++)
                    if (!leaves[index].IsSolid)
                        foreach (int leafIndex in leaves[index].VisibleLeafIndices)
                            if (leaves[leafIndex].IsSolid)
                                return Fail(snapshot, 0, "emptyLeaf.pvs",
                                    "empty leaf indices", Number(leafIndex),
                                    out diagnostic,
                                    TribesDiagnosticCode.OffsetOutOfRange);

                if (!ValidateNodes(
                        nodes, planes.Length, totalLeafCount,
                        snapshot, out diagnostic))
                    return false;

                geometry = new TribesInteriorGeometry(
                    snapshot.LogicalPath, snapshot.Sha256, 7, buildId,
                    textureScale, boundsMinimum, boundsMaximum,
                    surfaces, nodes, leaves, vertices, points,
                    textureCoordinates, planes, highestMipLevel, flags);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (TribesFormatException exception)
            {
                diagnostic = exception.Diagnostic;
                return false;
            }
            catch (OverflowException exception)
            {
                return Fail(snapshot, 0, "interiorGeometry",
                    "bounded v7 geometry", exception.GetType().Name,
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool TryReadHeader(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            out int bodyOffset,
            out TribesDiagnostic diagnostic)
        {
            bodyOffset = 0;
            if (reader.ReadAscii(0, 4, "magic") != "PERS")
                return Fail(snapshot, 0, "magic", "PERS", "mismatch",
                    out diagnostic);
            int declared = reader.ReadInt32LittleEndian(4, "persistentLength");
            if (declared != reader.Length - 8)
                return Fail(snapshot, 4, "persistentLength",
                    Number(reader.Length - 8), Number(declared), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            int nameLength = reader.ReadInt16LittleEndian(8, "classNameLength");
            if (nameLength != 11)
                return Fail(snapshot, 8, "classNameLength", "11",
                    Number(nameLength), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            if (reader.ReadAscii(10, nameLength, "className") != "ITRGeometry")
                return Fail(snapshot, 10, "className", "ITRGeometry",
                    "mismatch", out diagnostic);
            if (reader.ReadByte(21, "classNameTerminator") != 0)
                return Fail(snapshot, 21, "classNameTerminator", "zero",
                    "nonzero", out diagnostic);
            int version = reader.ReadInt32LittleEndian(22, "version");
            if (version != 7)
                return Fail(snapshot, 22, "version", "7", Number(version),
                    out diagnostic, TribesDiagnosticCode.UnsupportedVersion);
            bodyOffset = 26;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static int ReadCount(
            TribesBoundedReader reader,
            ref int offset,
            int elementBytes,
            string field)
        {
            int count = reader.ReadInt32LittleEndian(offset, field + ".count");
            offset += 4;
            reader.CheckedByteCount(count, elementBytes, field);
            return count;
        }

        private static bool TryDecodeBitSet(
            byte[] bits,
            int bitListOffset,
            uint rawOffset,
            int byteCount,
            int itemCount,
            TribesInputSnapshot snapshot,
            string field,
            out int[] indices,
            out TribesDiagnostic diagnostic)
        {
            indices = Array.Empty<int>();
            if ((ulong)rawOffset + (uint)byteCount > (ulong)bits.Length)
                return Fail(snapshot, bitListOffset + (long)rawOffset, field,
                    "range within bit list", rawOffset + "+" + byteCount,
                    out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
            var values = new List<int>();
            int source = checked((int)rawOffset);
            int end = source + byteCount;
            int byteIndex = 0;
            while (source < end)
            {
                byte value = bits[source++];
                if (value == 0)
                {
                    if (source >= end || bits[source] == 0)
                        return Fail(snapshot,
                            bitListOffset + (long)rawOffset, field,
                            "nonzero bounded zero run", "malformed",
                            out diagnostic);
                    byteIndex = checked(byteIndex + bits[source++]);
                    if (byteIndex > (itemCount + 7L) / 8L)
                        return Fail(snapshot,
                            bitListOffset + (long)rawOffset, field,
                            "zero run within target collection",
                            Number(byteIndex), out diagnostic,
                            TribesDiagnosticCode.OffsetOutOfRange);
                    continue;
                }
                for (int bit = 0; bit < 8; bit++)
                    if ((value & (0x80 >> bit)) != 0)
                    {
                        int item = checked(byteIndex * 8 + bit);
                        if (item >= itemCount)
                            return Fail(snapshot,
                                bitListOffset + (long)rawOffset, field,
                                "set bits within target collection",
                                Number(item), out diagnostic,
                                TribesDiagnosticCode.OffsetOutOfRange);
                        values.Add(item);
                    }
                byteIndex++;
                if (byteIndex > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot,
                        bitListOffset + (long)rawOffset, field,
                        "bounded decoded bit span", Number(byteIndex),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            }
            indices = values.ToArray();
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool ValidateNodes(
            TribesInteriorBspNode[] nodes,
            int planeCount,
            int leafCount,
            TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic)
        {
            for (int index = 0; index < nodes.Length; index++)
            {
                if (nodes[index].PlaneIndex >= planeCount ||
                    !ValidChild(nodes[index].Front, nodes.Length, leafCount) ||
                    !ValidChild(nodes[index].Back, nodes.Length, leafCount))
                    return Fail(snapshot, 0, "node.indices",
                        "plane/node/leaf indices within arrays", Number(index),
                        out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
            }
            var state = new byte[nodes.Length];
            for (int index = 0; index < nodes.Length; index++)
                if (!VisitNode(
                        index, 1, nodes, state, snapshot, out diagnostic))
                    return false;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool VisitNode(
            int index,
            int depth,
            TribesInteriorBspNode[] nodes,
            byte[] state,
            TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic)
        {
            if (depth > snapshot.Limits.MaximumDepth)
                return Fail(snapshot, 0, "node.graph", "bounded BSP depth",
                    Number(depth), out diagnostic,
                    TribesDiagnosticCode.DepthLimitExceeded);
            if (state[index] == 2)
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (state[index] == 1)
                return Fail(snapshot, 0, "node.graph", "acyclic BSP",
                    Number(index), out diagnostic);
            state[index] = 1;
            if (nodes[index].Front >= 0 && !VisitNode(
                    nodes[index].Front, depth + 1, nodes, state,
                    snapshot, out diagnostic))
                return false;
            if (nodes[index].Back >= 0 && !VisitNode(
                    nodes[index].Back, depth + 1, nodes, state,
                    snapshot, out diagnostic))
                return false;
            state[index] = 2;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool ValidChild(
            short child, int nodeCount, int leafCount)
        {
            if (child >= 0)
                return child < nodeCount;
            int leaf = -(child + 1);
            return leaf >= 0 && leaf < leafCount;
        }

        private static RawLeaf GetLeaf(
            RawLeaf[] leaves, int leafIndex, int solidCount)
        {
            if (leafIndex < ReservedLeafEntries)
                return leaves[solidCount + leafIndex];
            if (leafIndex < ReservedLeafEntries + solidCount)
                return leaves[leafIndex - ReservedLeafEntries];
            return leaves[solidCount + leafIndex - solidCount];
        }

        private static int ReadInt(
            TribesBoundedReader reader, ref int offset, string field)
        {
            int value = reader.ReadInt32LittleEndian(offset, field);
            offset += 4;
            return value;
        }

        private static float ReadFloat(
            TribesBoundedReader reader, ref int offset, string field)
        {
            float value = reader.ReadSingleLittleEndian(offset, field);
            offset += 4;
            return value;
        }

        private static TribesFloat3 ReadFloat3(
            TribesBoundedReader reader, ref int offset, string field) =>
            new TribesFloat3(
                ReadFloat(reader, ref offset, field + ".x"),
                ReadFloat(reader, ref offset, field + ".y"),
                ReadFloat(reader, ref offset, field + ".z"));

        private static TribesFloat3 ReadFloat3(
            TribesBoundedReader reader, int offset, string field) =>
            new TribesFloat3(
                reader.ReadSingleLittleEndian(offset, field + ".x"),
                reader.ReadSingleLittleEndian(offset + 4, field + ".y"),
                reader.ReadSingleLittleEndian(offset + 8, field + ".z"));

        private static bool Ordered(TribesFloat3 minimum, TribesFloat3 maximum) =>
            Finite(minimum) && Finite(maximum) &&
            minimum.X <= maximum.X && minimum.Y <= maximum.Y &&
            minimum.Z <= maximum.Z;

        private static bool Finite(TribesFloat3 value) =>
            Finite(value.X) && Finite(value.Y) && Finite(value.Z);

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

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
                code, snapshot.LogicalPath, offset,
                field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }
}
