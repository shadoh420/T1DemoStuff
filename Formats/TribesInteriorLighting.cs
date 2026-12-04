using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorLightState
    {
        internal TribesInteriorLightState(
            ushort red, ushort green, ushort blue, ushort mono,
            float animationTime, int dataIndex, int dataCount)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Mono = mono;
            AnimationTime = animationTime;
            DataIndex = dataIndex;
            DataCount = dataCount;
        }

        public ushort Red { get; }
        public ushort Green { get; }
        public ushort Blue { get; }
        public ushort Mono { get; }
        public float AnimationTime { get; }
        public int DataIndex { get; }
        public int DataCount { get; }
    }

    public sealed class TribesInteriorLightStateData
    {
        internal TribesInteriorLightStateData(
            int surfaceIndex, int lightMapIndex, int mapDataIndex)
        {
            SurfaceIndex = surfaceIndex;
            LightMapIndex = lightMapIndex;
            MapDataIndex = mapDataIndex;
        }

        public int SurfaceIndex { get; }
        public int LightMapIndex { get; }
        public int MapDataIndex { get; }
    }

    public sealed class TribesInteriorLight
    {
        internal TribesInteriorLight(
            int id, string name, int stateIndex, int stateCount,
            float animationDuration, uint animationFlags)
        {
            Id = id;
            Name = name;
            StateIndex = stateIndex;
            StateCount = stateCount;
            AnimationDuration = animationDuration;
            AnimationFlags = animationFlags;
        }

        public int Id { get; }
        public string Name { get; }
        public int StateIndex { get; }
        public int StateCount { get; }
        public float AnimationDuration { get; }
        public uint AnimationFlags { get; }
    }

    public sealed class TribesInteriorLightSurface
    {
        internal TribesInteriorLightSurface(
            int mapIndexOrColor, int lightIndex, int lightCount,
            TribesInt2 mapSize, TribesInt2 mapOffset)
        {
            MapIndexOrColor = mapIndexOrColor;
            LightIndex = lightIndex;
            LightCount = lightCount;
            MapSize = mapSize;
            MapOffset = mapOffset;
        }

        public int MapIndexOrColor { get; }
        public bool UsesPackedColor => MapIndexOrColor < 0;
        public bool UsesCompressedMap =>
            MapIndexOrColor >= 0 && (MapIndexOrColor & 0x40000000) != 0;
        public int LightIndex { get; }
        public int LightCount { get; }
        public TribesInt2 MapSize { get; }
        public TribesInt2 MapOffset { get; }
    }

    public sealed class TribesInteriorLighting
    {
        private readonly byte[] _mapData;

        internal TribesInteriorLighting(
            string logicalPath, string sha256, int version,
            int geometryBuildId, int lightScaleShift, int lightMapListSize,
            TribesInteriorLightState[] states,
            TribesInteriorLightStateData[] stateData,
            TribesInteriorLight[] lights,
            TribesInteriorLightSurface[] surfaces,
            byte[] mapData, bool huffmanCompressed,
            TribesInt2[] huffmanNodes, uint[] huffmanLeaves,
            TribesInt2[] missionMapIndices = null)
        {
            LogicalPath = logicalPath;
            Sha256 = sha256;
            Version = version;
            GeometryBuildId = geometryBuildId;
            LightScaleShift = lightScaleShift;
            LightMapListSize = lightMapListSize;
            States = ReadOnly(states);
            StateData = ReadOnly(stateData);
            Lights = ReadOnly(lights);
            Surfaces = ReadOnly(surfaces);
            _mapData = (byte[])mapData.Clone();
            HuffmanCompressed = huffmanCompressed;
            HuffmanNodes = ReadOnly(huffmanNodes);
            HuffmanLeaves = ReadOnly(huffmanLeaves);
            IsMissionLighting = missionMapIndices != null;
            MissionMapIndices = ReadOnly(missionMapIndices ?? Array.Empty<TribesInt2>());
        }

        public string LogicalPath { get; }
        public string Sha256 { get; }
        public int Version { get; }
        public int GeometryBuildId { get; }
        public int LightScaleShift { get; }
        public int LightMapListSize { get; }
        public IReadOnlyList<TribesInteriorLightState> States { get; }
        public IReadOnlyList<TribesInteriorLightStateData> StateData { get; }
        public IReadOnlyList<TribesInteriorLight> Lights { get; }
        public IReadOnlyList<TribesInteriorLightSurface> Surfaces { get; }
        public bool HuffmanCompressed { get; }
        public IReadOnlyList<TribesInt2> HuffmanNodes { get; }
        public IReadOnlyList<uint> HuffmanLeaves { get; }
        public bool IsMissionLighting { get; }
        public IReadOnlyList<TribesInt2> MissionMapIndices { get; }
        public byte[] CopyMapData() => (byte[])_mapData.Clone();
        internal int MapDataLength => _mapData.Length;
        internal byte ReadMapData(int offset) => _mapData[offset];

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    // Independent bounded implementation of the observed static-light-map
    // behavior. It publishes file-space 4:4:4:4 words only; presentation and
    // light-state merging remain separate concerns.
    public static class TribesInteriorLightMapDecoder
    {
        public static bool TryDecodeSurface(
            TribesInteriorLighting lighting,
            int surfaceIndex,
            out ushort[] colors,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            colors = Array.Empty<ushort>();
            limits = limits ?? TribesReadLimits.Default;
            if (lighting == null || surfaceIndex < 0 ||
                surfaceIndex >= lighting.Surfaces.Count)
                return Fail(lighting, surfaceIndex, "surfaceIndex",
                    "existing lighting surface", surfaceIndex.ToString(
                        CultureInfo.InvariantCulture), out diagnostic,
                    TribesDiagnosticCode.InvalidArgument);

            TribesInteriorLightSurface surface = lighting.Surfaces[surfaceIndex];
            long count64 = (long)surface.MapSize.X * surface.MapSize.Y;
            if (count64 < 0 || count64 > limits.MaximumCollectionCount ||
                count64 * 2 > limits.MaximumInputBytes)
                return Fail(lighting, surfaceIndex, "lightMapPixels",
                    "bounded surface dimensions", count64.ToString(
                        CultureInfo.InvariantCulture), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            int count = (int)count64;

            if (surface.UsesPackedColor)
            {
                var decoded = new ushort[count];
                ushort color = unchecked((ushort)surface.MapIndexOrColor);
                for (int index = 0; index < decoded.Length; index++)
                    decoded[index] = color;
                colors = decoded;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }

            int start = surface.MapIndexOrColor & ~0x40000000;
            int end = FindMapEnd(lighting, start);
            if (start < 0 || start > end || end > lighting.MapDataLength)
                return Fail(lighting, start, "lightMapData",
                    "bounded referenced map slice", "invalid", out diagnostic,
                    TribesDiagnosticCode.OffsetOutOfRange);

            if (!surface.UsesCompressedMap)
            {
                int bytes = checked(count * 2);
                if (bytes > end - start)
                    return Fail(lighting, start, "lightMapData",
                        "complete uncompressed 16-bit map", (end - start).ToString(
                            CultureInfo.InvariantCulture), out diagnostic,
                        TribesDiagnosticCode.UnexpectedEnd);
            }
            else
            {
                if (!lighting.HuffmanCompressed ||
                    lighting.HuffmanNodes.Count == 0 ||
                    lighting.HuffmanLeaves.Count == 0)
                    return Fail(lighting, start, "huffmanTables",
                        "nonempty DIL Huffman tables", "missing",
                        out diagnostic, TribesDiagnosticCode.MalformedHeader);
            }

            var output = new ushort[count];
            if (!surface.UsesCompressedMap)
            {
                for (int index = 0; index < output.Length; index++)
                {
                    int offset = start + index * 2;
                    output[index] = (ushort)(lighting.ReadMapData(offset) |
                        (lighting.ReadMapData(offset + 1) << 8));
                }
            }
            else
            {
                int sourceBytes = Math.Min(end - start, checked(count * 2));
                int bit = 0;
                for (int index = 0; index < output.Length; index++)
                {
                    int node = 0;
                    int depth = 0;
                    while (node >= 0)
                    {
                        if (++depth > limits.MaximumDepth)
                            return Fail(lighting, start + (bit >> 3),
                                "lightMapHuffman", "bounded code depth",
                                depth.ToString(CultureInfo.InvariantCulture),
                                out diagnostic,
                                TribesDiagnosticCode.DepthLimitExceeded);
                        if (bit >= sourceBytes * 8L)
                            return Fail(lighting, start + (bit >> 3),
                                "lightMapHuffman", "complete compressed map",
                                "truncated", out diagnostic,
                                TribesDiagnosticCode.UnexpectedEnd);
                        bool one = (lighting.ReadMapData(start + (bit >> 3)) &
                            (1 << (bit & 7))) != 0;
                        bit++;
                        TribesInt2 branches = lighting.HuffmanNodes[node];
                        node = one ? branches.X : branches.Y;
                    }
                    int leaf = -(node + 1);
                    output[index] = unchecked(
                        (ushort)lighting.HuffmanLeaves[leaf]);
                }
            }

            colors = output;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static int FindMapEnd(
            TribesInteriorLighting lighting, int start)
        {
            int end = lighting.MapDataLength;
            foreach (TribesInteriorLightSurface surface in lighting.Surfaces)
            {
                if (surface.UsesPackedColor)
                    continue;
                int candidate = surface.MapIndexOrColor & ~0x40000000;
                if (candidate > start && candidate < end)
                    end = candidate;
            }
            foreach (TribesInteriorLightStateData state in lighting.StateData)
                if (state.MapDataIndex > start && state.MapDataIndex < end)
                    end = state.MapDataIndex;
            return end;
        }

        private static bool Fail(
            TribesInteriorLighting lighting,
            long offset,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code)
        {
            diagnostic = new TribesDiagnostic(
                code, lighting?.LogicalPath ?? string.Empty, offset,
                field, expected, actual);
            return false;
        }
    }

    // Independent implementation of the DIL v6/v7 field behavior recorded in
    // the oracle-only provenance matrix. Light-map bytes remain inert data.
    public static class TribesInteriorLightingDecoder
    {
        private struct RawLight
        {
            internal int Id;
            internal int NameIndex;
            internal int StateCount;
            internal int StateIndex;
            internal float Duration;
            internal uint Flags;
        }

        public static bool TryRead(
            Stream stream, string logicalPath,
            out TribesInteriorLighting lighting,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            lighting = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (!TryHeader(snapshot, reader, out int version,
                        out int offset, out bool missionLighting, out diagnostic))
                    return false;
                int geometryBuildId = ReadInt(reader, ref offset, "geometryBuildId");
                int lightScaleShift = ReadInt(reader, ref offset, "lightScaleShift");
                int lightMapListSize = ReadInt(
                    reader, ref offset, "lightMapListSize");
                if (lightScaleShift < 0 || lightScaleShift > 30)
                    return Fail(snapshot, offset - 8, "lightScaleShift",
                        "0..30", Number(lightScaleShift), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                if (lightMapListSize < 0 ||
                    lightMapListSize > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, offset - 4, "lightMapListSize",
                        "bounded nonnegative count", Number(lightMapListSize),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);

                int stateCount = ReadCount(reader, ref offset, 16, "states");
                int stateDataCount = ReadCount(
                    reader, ref offset, 8, "stateData");
                int lightCount = ReadCount(reader, ref offset, 24, "lights");
                int surfaceCount = ReadCount(
                    reader, ref offset, 12, "surfaces");
                int mapDataCount = ReadCount(reader, ref offset, 1, "mapData");
                long aggregate = (long)stateCount + stateDataCount + lightCount +
                    surfaceCount + mapDataCount;
                if (aggregate > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, offset - 20, "collectionAggregate",
                        "bounded aggregate count", Number(aggregate),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);

                var states = new TribesInteriorLightState[stateCount];
                for (int index = 0; index < states.Length; index++)
                {
                    float time = reader.ReadSingleLittleEndian(
                        offset + 8, "state.animationTime");
                    int dataCount = reader.ReadInt16LittleEndian(
                        offset + 12, "state.dataCount");
                    int dataIndex = reader.ReadInt16LittleEndian(
                        offset + 14, "state.dataIndex");
                    if (!Finite(time) || time < 0 || dataCount < 0 || dataIndex < 0 ||
                        dataIndex + (long)dataCount > stateDataCount)
                        return Fail(snapshot, offset, "state",
                            "finite time and bounded data range", "invalid",
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    states[index] = new TribesInteriorLightState(
                        reader.ReadUInt16LittleEndian(offset, "state.red"),
                        reader.ReadUInt16LittleEndian(offset + 2, "state.green"),
                        reader.ReadUInt16LittleEndian(offset + 4, "state.blue"),
                        reader.ReadUInt16LittleEndian(offset + 6, "state.mono"),
                        time, dataIndex, dataCount);
                    offset += 16;
                }

                var stateData = new TribesInteriorLightStateData[stateDataCount];
                for (int index = 0; index < stateData.Length; index++)
                {
                    int surface = reader.ReadInt16LittleEndian(
                        offset, "stateData.surface");
                    int lightMap = reader.ReadInt16LittleEndian(
                        offset + 2, "stateData.lightIndex");
                    int mapIndex = reader.ReadInt32LittleEndian(
                        offset + 4, "stateData.mapIndex");
                    if (surface < 0 || surface >= surfaceCount ||
                        lightMap < 0 || lightMap >= lightMapListSize ||
                        !(mapIndex == -1 ||
                            ValidStateMapIndex(mapIndex, mapDataCount)))
                        return Fail(snapshot, offset, "stateData",
                            "bounded surface/light/map indices", "invalid",
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    stateData[index] = new TribesInteriorLightStateData(
                        surface, lightMap, mapIndex);
                    offset += 8;
                }

                var rawLights = new RawLight[lightCount];
                for (int index = 0; index < rawLights.Length; index++)
                {
                    rawLights[index] = new RawLight
                    {
                        Id = reader.ReadInt32LittleEndian(offset, "light.id"),
                        NameIndex = reader.ReadInt32LittleEndian(
                            offset + 4, "light.nameIndex"),
                        StateCount = reader.ReadInt32LittleEndian(
                            offset + 8, "light.stateCount"),
                        StateIndex = reader.ReadInt32LittleEndian(
                            offset + 12, "light.stateIndex"),
                        Duration = reader.ReadSingleLittleEndian(
                            offset + 16, "light.animationDuration"),
                        Flags = reader.ReadUInt32LittleEndian(
                            offset + 20, "light.animationFlags"),
                    };
                    RawLight raw = rawLights[index];
                    if (raw.StateCount < 0 || raw.StateIndex < 0 ||
                        raw.StateIndex + (long)raw.StateCount > stateCount ||
                        !Finite(raw.Duration) || raw.Duration < 0)
                        return Fail(snapshot, offset, "light",
                            "finite duration and bounded state range", "invalid",
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    offset += 24;
                }

                var surfaces = new TribesInteriorLightSurface[surfaceCount];
                for (int index = 0; index < surfaces.Length; index++)
                {
                    int mapIndex = reader.ReadInt32LittleEndian(
                        offset, "surface.mapIndexOrColor");
                    int count = reader.ReadInt16LittleEndian(
                        offset + 4, "surface.lightCount");
                    int first = reader.ReadInt16LittleEndian(
                        offset + 6, "surface.lightIndex");
                    if (count < 0 || first < 0 ||
                        first + (long)count > lightMapListSize ||
                        !ValidMapIndex(mapIndex, mapDataCount))
                        return Fail(snapshot, offset, "surface",
                            "bounded light/map range", "invalid",
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    surfaces[index] = new TribesInteriorLightSurface(
                        mapIndex, first, count,
                        new TribesInt2(
                            reader.ReadByte(offset + 8, "surface.mapSize.x"),
                            reader.ReadByte(offset + 9, "surface.mapSize.y")),
                        new TribesInt2(
                            reader.ReadByte(offset + 10, "surface.mapOffset.x"),
                            reader.ReadByte(offset + 11, "surface.mapOffset.y")));
                    offset += 12;
                }

                byte[] mapData = reader.ReadBytes(offset, mapDataCount, "mapData");
                offset += mapDataCount;
                uint nameCount = reader.ReadUInt32LittleEndian(
                    offset, "nameBuffer.count");
                offset += 4;
                int nameBytes = reader.CheckedByteCount(nameCount, 1, "nameBuffer");
                int nameOffset = offset;
                byte[] names = reader.ReadBytes(offset, nameBytes, "nameBuffer");
                offset += nameBytes;
                var lights = new TribesInteriorLight[rawLights.Length];
                for (int index = 0; index < lights.Length; index++)
                {
                    RawLight raw = rawLights[index];
                    string name = raw.NameIndex == -1
                        ? string.Empty
                        : ReadName(snapshot, names, nameOffset, raw.NameIndex);
                    lights[index] = new TribesInteriorLight(
                        raw.Id, name, raw.StateIndex, raw.StateCount,
                        raw.Duration, raw.Flags);
                }

                byte compressed = reader.ReadByte(offset, "huffmanCompressed");
                offset++;
                if (compressed > 1)
                    return Fail(snapshot, offset - 1, "huffmanCompressed",
                        "0 or 1", Number(compressed), out diagnostic);
                TribesInt2[] huffmanNodes = Array.Empty<TribesInt2>();
                uint[] huffmanLeaves = Array.Empty<uint>();
                if (compressed != 0)
                {
                    int nodeCount = ReadCount(
                        reader, ref offset, 8, "huffmanNodes");
                    int leafCount = ReadCount(
                        reader, ref offset, 4, "huffmanLeaves");
                    if (nodeCount <= 0 || leafCount <= 0 ||
                        aggregate + nodeCount + (long)leafCount >
                            snapshot.Limits.MaximumCollectionCount)
                        return Fail(snapshot, offset - 8, "huffmanTables",
                            "positive bounded aggregate counts",
                            nodeCount + "/" + leafCount, out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    huffmanNodes = new TribesInt2[nodeCount];
                    for (int index = 0; index < nodeCount; index++)
                    {
                        int one = reader.ReadInt32LittleEndian(
                            offset, "huffmanNode.one");
                        int zero = reader.ReadInt32LittleEndian(
                            offset + 4, "huffmanNode.zero");
                        if (!ValidHuffmanIndex(one, nodeCount, leafCount) ||
                            !ValidHuffmanIndex(zero, nodeCount, leafCount))
                            return Fail(snapshot, offset, "huffmanNode",
                                "bounded node or leaf indices", "invalid",
                                out diagnostic,
                                TribesDiagnosticCode.OffsetOutOfRange);
                        huffmanNodes[index] = new TribesInt2(one, zero);
                        offset += 8;
                    }
                    huffmanLeaves = new uint[leafCount];
                    for (int index = 0; index < leafCount; index++)
                    {
                        huffmanLeaves[index] = reader.ReadUInt32LittleEndian(
                            offset, "huffmanLeaf.color");
                        offset += 4;
                    }
                    if (!ValidateHuffman(
                            huffmanNodes, snapshot, out diagnostic))
                        return false;
                }
                TribesInt2[] missionMapIndices = null;
                if (missionLighting)
                {
                    int count = ReadCount(reader, ref offset, 8, "missionMapIndices");
                    if (aggregate + huffmanNodes.Length + huffmanLeaves.Length + (long)count >
                        snapshot.Limits.MaximumCollectionCount)
                        return Fail(snapshot, offset - 4, "collectionAggregate",
                            "bounded aggregate count including mission indices", Number(count),
                            out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                    if (!TribesLzh.TryExpand(reader, offset, checked(count * 8),
                            out byte[] pairs, out int consumed, out diagnostic,
                            snapshot.LogicalPath, snapshot.Limits,
                            snapshot.Limits.MaximumInputBytes))
                        return false;
                    offset = checked(offset + consumed);
                    // LZHuffman::flush writes a zero byte even for an empty stream.
                    if (count == 0)
                    {
                        if (reader.ReadByte(offset, "missionMapIndices.emptyTerminator") != 0)
                            return Fail(snapshot, offset, "missionMapIndices.emptyTerminator",
                                "zero LZH terminator", "nonzero", out diagnostic);
                        offset++;
                    }
                    missionMapIndices = new TribesInt2[count];
                    for (int index = 0; index < count; index++)
                    {
                        int src = BitConverter.ToInt32(pairs, index * 8);
                        int dst = BitConverter.ToInt32(pairs, index * 8 + 4);
                        if (src < 0 || dst < 0 || dst >= mapDataCount ||
                            (index > 0 && src <= missionMapIndices[index - 1].X))
                            return Fail(snapshot, offset, "missionMapIndices",
                                "unique sorted nonnegative source and bounded destination offsets", "invalid",
                                out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                        missionMapIndices[index] = new TribesInt2(src, dst);
                    }
                }
                if (offset != reader.Length)
                    return Fail(snapshot, offset, "lightingEnd",
                        "exact consumption", Number(reader.Length - offset),
                        out diagnostic, TribesDiagnosticCode.LengthOutOfRange);

                lighting = new TribesInteriorLighting(
                    snapshot.LogicalPath, snapshot.Sha256, version,
                    geometryBuildId, lightScaleShift, lightMapListSize,
                    states, stateData, lights, surfaces, mapData,
                    compressed != 0, huffmanNodes, huffmanLeaves, missionMapIndices);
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
                return Fail(snapshot, 0, "interiorLighting",
                    "bounded v6/v7 lighting", exception.GetType().Name,
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool TryHeader(
            TribesInputSnapshot snapshot, TribesBoundedReader reader,
            out int version, out int bodyOffset,
            out bool missionLighting,
            out TribesDiagnostic diagnostic)
        {
            version = 0;
            bodyOffset = 0;
            missionLighting = false;
            if (reader.ReadAscii(0, 4, "magic") != "PERS")
                return Fail(snapshot, 0, "magic", "PERS", "mismatch",
                    out diagnostic);
            int declared = reader.ReadInt32LittleEndian(4, "persistentLength");
            if (declared != reader.Length - 8)
                return Fail(snapshot, 4, "persistentLength",
                    Number(reader.Length - 8), Number(declared), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            int nameLength = reader.ReadInt16LittleEndian(8, "classNameLength");
            missionLighting = nameLength == 18 &&
                reader.ReadAscii(10, 18, "className") == "ITRMissionLighting";
            if (!missionLighting && (nameLength != 11 ||
                reader.ReadAscii(10, 11, "className") != "ITRLighting" ||
                reader.ReadByte(21, "classNameTerminator") != 0))
                return Fail(snapshot, 8, "className", "ITRLighting or ITRMissionLighting",
                    "mismatch", out diagnostic);
            int versionOffset = missionLighting ? 28 : 22;
            version = reader.ReadInt32LittleEndian(versionOffset, "version");
            if (version != 6 && version != 7)
                return Fail(snapshot, 22, "version", "6 or 7", Number(version),
                    out diagnostic, TribesDiagnosticCode.UnsupportedVersion);
            bodyOffset = versionOffset + 4;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public static string BaseLightingPath(string path)
        {
            int last = path.LastIndexOf('-');
            if (last <= 0) return path;
            int previous = last - 1;
            while (previous >= 0 && path[previous] >= '0' && path[previous] <= '9') previous--;
            return previous >= 0 && path[previous] == '-' && previous < last - 1
                ? path.Substring(0, last) + ".dil" : path;
        }

        private static int ReadCount(
            TribesBoundedReader reader, ref int offset,
            int elementBytes, string field)
        {
            int count = reader.ReadInt32LittleEndian(offset, field + ".count");
            offset += 4;
            reader.CheckedByteCount(count, elementBytes, field);
            return count;
        }

        private static int ReadInt(
            TribesBoundedReader reader, ref int offset, string field)
        {
            int value = reader.ReadInt32LittleEndian(offset, field);
            offset += 4;
            return value;
        }

        private static string ReadName(
            TribesInputSnapshot snapshot, byte[] names,
            int nameBufferOffset, int offset)
        {
            if (offset < 0 || offset >= names.Length)
                throw Failure(snapshot, nameBufferOffset + (long)offset,
                    "light.name", "offset within name buffer", Number(offset),
                    TribesDiagnosticCode.OffsetOutOfRange);
            int end = offset;
            while (end < names.Length && names[end] != 0)
            {
                if (names[end] < 0x20 || names[end] > 0x7e)
                    throw Failure(snapshot, nameBufferOffset + (long)end,
                        "light.name", "printable ASCII", names[end].ToString("x2"),
                        TribesDiagnosticCode.InvalidEncoding);
                end++;
                if (end - offset > snapshot.Limits.MaximumStringBytes)
                    throw Failure(snapshot, nameBufferOffset + (long)offset,
                        "light.name", "bounded name", Number(end - offset),
                        TribesDiagnosticCode.LengthOutOfRange);
            }
            if (end == names.Length)
                throw Failure(snapshot, nameBufferOffset + (long)offset,
                    "light.name", "null-terminated name", "unterminated",
                    TribesDiagnosticCode.UnexpectedEnd);
            return Encoding.ASCII.GetString(names, offset, end - offset);
        }

        private static bool ValidMapIndex(int value, int mapDataCount)
        {
            if (value < 0)
                return true;
            int actual = value & ~0x40000000;
            // Native Huffman output is byte-sized, including a one-byte final map.
            int minimumBytes = (value & 0x40000000) != 0 ? 1 : 2;
            return actual >= 0 && actual + (long)minimumBytes <= mapDataCount;
        }

        private static bool ValidStateMapIndex(int value, int mapDataCount) =>
            value >= 0 && value + 2L <= mapDataCount;

        private static bool ValidHuffmanIndex(
            int value, int nodeCount, int leafCount) =>
            value >= 0 ? value < nodeCount : -(value + 1L) < leafCount;

        private static bool ValidateHuffman(
            TribesInt2[] nodes,
            TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic)
        {
            var state = new byte[nodes.Length];
            for (int index = 0; index < nodes.Length; index++)
                if (!VisitHuffman(
                        index, 1, nodes, state, snapshot, out diagnostic))
                    return false;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool VisitHuffman(
            int index,
            int depth,
            TribesInt2[] nodes,
            byte[] state,
            TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic)
        {
            if (depth > snapshot.Limits.MaximumDepth)
                return Fail(snapshot, 0, "huffmanGraph", "bounded tree depth",
                    Number(depth), out diagnostic,
                    TribesDiagnosticCode.DepthLimitExceeded);
            if (state[index] == 2)
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (state[index] == 1)
                return Fail(snapshot, 0, "huffmanGraph", "acyclic tree",
                    Number(index), out diagnostic);
            state[index] = 1;
            if (nodes[index].X >= 0 && !VisitHuffman(
                    nodes[index].X, depth + 1, nodes, state,
                    snapshot, out diagnostic))
                return false;
            if (nodes[index].Y >= 0 && !VisitHuffman(
                    nodes[index].Y, depth + 1, nodes, state,
                    snapshot, out diagnostic))
                return false;
            state[index] = 2;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static TribesFormatException Failure(
            TribesInputSnapshot snapshot, long offset, string field,
            string expected, string actual, TribesDiagnosticCode code) =>
            new TribesFormatException(new TribesDiagnostic(
                code, snapshot.LogicalPath, offset,
                field, expected, actual));

        private static bool Fail(
            TribesInputSnapshot snapshot, long offset, string field,
            string expected, string actual,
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
