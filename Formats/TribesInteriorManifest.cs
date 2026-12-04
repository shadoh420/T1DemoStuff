using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorState
    {
        internal TribesInteriorState(string name, int lodIndex, int lodCount)
        {
            Name = name;
            LodIndex = lodIndex;
            LodCount = lodCount;
        }

        public string Name { get; }
        public int LodIndex { get; }
        public int LodCount { get; }
    }

    public sealed class TribesInteriorLod
    {
        internal TribesInteriorLod(
            uint minimumPixels,
            string geometryPath,
            int lightStateIndex,
            uint linkableFaces)
        {
            MinimumPixels = minimumPixels;
            GeometryPath = geometryPath;
            LightStateIndex = lightStateIndex;
            LinkableFaces = linkableFaces;
        }

        public uint MinimumPixels { get; }
        public string GeometryPath { get; }
        public int LightStateIndex { get; }
        public uint LinkableFaces { get; }
    }

    public sealed class TribesInteriorManifest
    {
        internal TribesInteriorManifest(
            string logicalPath,
            string sha256,
            int version,
            TribesInteriorState[] states,
            TribesInteriorLod[] lods,
            string[] lightingPaths,
            string[] lightStateNames,
            string materialListPath,
            bool linkedInterior)
        {
            LogicalPath = logicalPath;
            Sha256 = sha256;
            Version = version;
            States = ReadOnly(states);
            Lods = ReadOnly(lods);
            LightingPaths = ReadOnly(lightingPaths);
            LightStateNames = ReadOnly(lightStateNames);
            MaterialListPath = materialListPath;
            LinkedInterior = linkedInterior;
        }

        public string LogicalPath { get; }
        public string Sha256 { get; }
        public int Version { get; }
        public IReadOnlyList<TribesInteriorState> States { get; }
        public IReadOnlyList<TribesInteriorLod> Lods { get; }
        public IReadOnlyList<string> LightingPaths { get; }
        public IReadOnlyList<string> LightStateNames { get; }
        public string MaterialListPath { get; }
        public bool LinkedInterior { get; }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public sealed class TribesInteriorLodSelection
    {
        internal TribesInteriorLodSelection(
            int stateIndex,
            int localLodIndex,
            int lodIndex,
            TribesInteriorState state,
            TribesInteriorLod lod,
            string[] lightingPaths)
        {
            StateIndex = stateIndex;
            LocalLodIndex = localLodIndex;
            LodIndex = lodIndex;
            State = state;
            Lod = lod;
            LightingPaths = new ReadOnlyCollection<string>(
                (string[])lightingPaths.Clone());
        }

        public int StateIndex { get; }
        public int LocalLodIndex { get; }
        public int LodIndex { get; }
        public TribesInteriorState State { get; }
        public TribesInteriorLod Lod { get; }
        public IReadOnlyList<string> LightingPaths { get; }
    }

    public static class TribesInteriorLodSelector
    {
        public static bool TrySelect(
            TribesInteriorManifest manifest,
            int stateIndex,
            uint projectedPixels,
            out TribesInteriorLodSelection selection,
            out TribesDiagnostic diagnostic)
        {
            selection = null;
            if (manifest == null || stateIndex < 0 ||
                stateIndex >= (manifest == null ? 0 : manifest.States.Count))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    manifest == null ? string.Empty : manifest.LogicalPath,
                    0, "stateIndex", "index within manifest states",
                    stateIndex.ToString(CultureInfo.InvariantCulture));
                return false;
            }

            TribesInteriorState state = manifest.States[stateIndex];
            int localLodIndex = state.LodCount - 1;
            for (int index = 0; index < state.LodCount; index++)
            {
                if (manifest.Lods[state.LodIndex + index].MinimumPixels <
                    projectedPixels)
                {
                    localLodIndex = index;
                    break;
                }
            }
            int lodIndex = checked(state.LodIndex + localLodIndex);
            TribesInteriorLod lod = manifest.Lods[lodIndex];
            var lightingPaths = new string[manifest.LightStateNames.Count];
            for (int index = 0; index < lightingPaths.Length; index++)
                lightingPaths[index] = manifest.LightingPaths[
                    lod.LightStateIndex + index];
            selection = new TribesInteriorLodSelection(
                stateIndex, localLodIndex, lodIndex, state, lod,
                lightingPaths);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }
    }

    // Independent implementation of the DIS v3 field behavior recorded in
    // the oracle-only provenance matrix. No oracle code or fixture is included.
    public static class TribesInteriorManifestDecoder
    {
        private struct RawState
        {
            internal uint NameOffset;
            internal uint LodIndex;
            internal uint LodCount;
        }

        private struct RawLod
        {
            internal uint MinimumPixels;
            internal uint GeometryOffset;
            internal uint LightStateIndex;
            internal uint LinkableFaces;
        }

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesInteriorManifest manifest,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            manifest = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (reader.ReadAscii(0, 4, "magic") != "ITRs")
                    return Fail(snapshot, 0, "magic", "ITRs", "mismatch",
                        out diagnostic);
                uint rawLength = reader.ReadUInt32LittleEndian(4, "blockSize");
                if (rawLength != reader.Length - 8)
                    return Fail(
                        snapshot, 4, "blockSize", Number(reader.Length - 8),
                        Number(rawLength), out diagnostic,
                        TribesDiagnosticCode.LengthOutOfRange);

                int offset = 8;
                int version = reader.ReadInt32LittleEndian(offset, "version");
                offset += 4;
                if (version != 3)
                    return Fail(snapshot, 8, "version", "3", Number(version),
                        out diagnostic, TribesDiagnosticCode.UnsupportedVersion);

                long collectionCount = 0;
                int stateCount = ReadCount(
                    snapshot, reader, ref offset, ref collectionCount,
                    12, "states");
                var rawStates = new RawState[stateCount];
                for (int index = 0; index < rawStates.Length; index++)
                {
                    rawStates[index].NameOffset =
                        reader.ReadUInt32LittleEndian(offset, "state.nameOffset");
                    rawStates[index].LodIndex =
                        reader.ReadUInt32LittleEndian(offset + 4, "state.lodIndex");
                    rawStates[index].LodCount =
                        reader.ReadUInt32LittleEndian(offset + 8, "state.lodCount");
                    offset += 12;
                }

                int lodCount = ReadCount(
                    snapshot, reader, ref offset, ref collectionCount,
                    16, "lods");
                var rawLods = new RawLod[lodCount];
                for (int index = 0; index < rawLods.Length; index++)
                {
                    rawLods[index].MinimumPixels =
                        reader.ReadUInt32LittleEndian(offset, "lod.minimumPixels");
                    rawLods[index].GeometryOffset =
                        reader.ReadUInt32LittleEndian(offset + 4,
                            "lod.geometryOffset");
                    rawLods[index].LightStateIndex =
                        reader.ReadUInt32LittleEndian(offset + 8,
                            "lod.lightStateIndex");
                    rawLods[index].LinkableFaces =
                        reader.ReadUInt32LittleEndian(offset + 12,
                            "lod.linkableFaces");
                    offset += 16;
                }

                int lightingCount = ReadCount(
                    snapshot, reader, ref offset, ref collectionCount,
                    4, "lodLightStates");
                var lightingOffsets = new uint[lightingCount];
                for (int index = 0; index < lightingOffsets.Length; index++)
                {
                    lightingOffsets[index] = reader.ReadUInt32LittleEndian(
                        offset, "lodLightState.pathOffset");
                    offset += 4;
                }

                int lightStateCount = reader.ReadInt32LittleEndian(
                    offset, "lightStateCount");
                offset += 4;
                if (lightStateCount <= 0)
                    return Fail(
                        snapshot, offset - 4, "lightStateCount",
                        "positive bounded count", Number(lightStateCount),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                reader.CheckedByteCount(lightStateCount, 4, "lightStateNames");
                collectionCount = checked(collectionCount + lightStateCount);
                if (collectionCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(
                        snapshot, offset - 4, "collectionAggregate",
                        "bounded aggregate count", Number(collectionCount),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                var lightStateNameOffsets = new uint[lightStateCount];
                for (int index = 0; index < lightStateNameOffsets.Length; index++)
                {
                    lightStateNameOffsets[index] = reader.ReadUInt32LittleEndian(
                        offset, "lightStateName.offset");
                    offset += 4;
                }
                uint rawNameBytes = reader.ReadUInt32LittleEndian(
                    offset, "nameBufferSize");
                offset += 4;
                int nameBytes = reader.CheckedByteCount(
                    rawNameBytes, 1, "nameBuffer");
                int nameBufferOffset = offset;
                byte[] names = reader.ReadBytes(offset, nameBytes, "nameBuffer");
                offset += nameBytes;
                uint materialOffset = reader.ReadUInt32LittleEndian(
                    offset, "materialListOffset");
                offset += 4;
                byte linked = reader.ReadByte(offset, "linkedInterior");
                offset++;
                if (linked > 1)
                    return Fail(snapshot, offset - 1, "linkedInterior", "0 or 1",
                        Number(linked), out diagnostic);
                if (offset != reader.Length)
                    return Fail(
                        snapshot, offset, "manifestEnd", "exact consumption",
                        Number(reader.Length - offset), out diagnostic,
                        TribesDiagnosticCode.LengthOutOfRange);

                var states = new TribesInteriorState[rawStates.Length];
                for (int index = 0; index < states.Length; index++)
                {
                    RawState raw = rawStates[index];
                    if (raw.LodCount == 0)
                        return Fail(
                            snapshot, 12, "state.lodCount",
                            "positive LOD count", "0", out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    if ((ulong)raw.LodIndex + raw.LodCount > (ulong)rawLods.Length)
                        return Fail(
                            snapshot, 12, "state.lodRange", "range within LODs",
                            raw.LodIndex + "+" + raw.LodCount,
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    int firstLod = checked((int)raw.LodIndex);
                    int stateLodCount = checked((int)raw.LodCount);
                    states[index] = new TribesInteriorState(
                        ReadName(
                            names, raw.NameOffset, nameBufferOffset,
                            snapshot, "state.name"),
                        firstLod, stateLodCount);
                    for (int lod = 1; lod < stateLodCount; lod++)
                        if (rawLods[firstLod + lod - 1].MinimumPixels <
                            rawLods[firstLod + lod].MinimumPixels)
                            return Fail(
                                snapshot, 12, "state.lodOrder",
                                "non-increasing minimum pixels",
                                Number(rawLods[firstLod + lod - 1]
                                    .MinimumPixels) + "<" +
                                    Number(rawLods[firstLod + lod]
                                        .MinimumPixels),
                                out diagnostic);
                }

                var lightingPaths = new string[lightingOffsets.Length];
                for (int index = 0; index < lightingPaths.Length; index++)
                    lightingPaths[index] = ReadPath(
                        names, lightingOffsets[index], nameBufferOffset, snapshot,
                        "lodLightState.path");
                var lods = new TribesInteriorLod[rawLods.Length];
                for (int index = 0; index < lods.Length; index++)
                {
                    RawLod raw = rawLods[index];
                    if ((ulong)raw.LightStateIndex +
                            (uint)lightStateCount > (ulong)lightingPaths.Length)
                        return Fail(
                            snapshot, 12, "lod.lightStateRange",
                            "range within lighting paths",
                            raw.LightStateIndex + "+" + lightStateCount,
                            out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);
                    lods[index] = new TribesInteriorLod(
                        raw.MinimumPixels,
                        ReadPath(
                            names, raw.GeometryOffset, nameBufferOffset, snapshot,
                            "lod.geometryPath"),
                        checked((int)raw.LightStateIndex), raw.LinkableFaces);
                }
                var lightStateNames = new string[lightStateNameOffsets.Length];
                for (int index = 0; index < lightStateNames.Length; index++)
                    lightStateNames[index] = ReadName(
                        names, lightStateNameOffsets[index], nameBufferOffset,
                        snapshot,
                        "lightStateName");

                manifest = new TribesInteriorManifest(
                    snapshot.LogicalPath, snapshot.Sha256, version,
                    states, lods, lightingPaths, lightStateNames,
                    ReadPath(names, materialOffset, nameBufferOffset, snapshot,
                        "materialListPath"),
                    linked != 0);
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
                return Fail(
                    snapshot, 0, "interiorManifest", "bounded v3 manifest",
                    exception.GetType().Name, out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static int ReadCount(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            ref long aggregate,
            int recordBytes,
            string field)
        {
            uint raw = reader.ReadUInt32LittleEndian(offset, field + ".count");
            offset += 4;
            int bytes = reader.CheckedByteCount(raw, recordBytes, field);
            reader.ReadBytes(offset, bytes, field);
            int count = checked((int)raw);
            aggregate = checked(aggregate + count);
            if (aggregate > snapshot.Limits.MaximumCollectionCount)
                throw Failure(
                    snapshot, offset - 4, "collectionAggregate",
                    "bounded aggregate count", Number(aggregate),
                    TribesDiagnosticCode.CountOutOfRange);
            return count;
        }

        private static string ReadPath(
            byte[] names,
            uint rawOffset,
            int nameBufferOffset,
            TribesInputSnapshot snapshot,
            string field)
        {
            string value = ReadName(
                names, rawOffset, nameBufferOffset, snapshot, field);
            if (!TribesResourcePath.TryCanonicalize(
                    value, out string canonical, out _))
                throw Failure(
                    snapshot, checked(nameBufferOffset + (long)rawOffset), field,
                    "canonical relative resource path", value,
                    TribesDiagnosticCode.InvalidLogicalPath);
            return canonical;
        }

        private static string ReadName(
            byte[] names,
            uint rawOffset,
            int nameBufferOffset,
            TribesInputSnapshot snapshot,
            string field)
        {
            if (rawOffset >= names.Length)
                throw Failure(
                    snapshot, checked(nameBufferOffset + (long)rawOffset), field,
                    "offset within name buffer",
                    Number(rawOffset), TribesDiagnosticCode.OffsetOutOfRange);
            int offset = checked((int)rawOffset);
            int end = offset;
            while (end < names.Length && names[end] != 0)
            {
                if (names[end] < 0x20 || names[end] > 0x7e)
                    throw Failure(
                        snapshot, checked(nameBufferOffset + (long)end), field,
                        "printable ASCII name",
                        names[end].ToString("x2", CultureInfo.InvariantCulture),
                        TribesDiagnosticCode.InvalidEncoding);
                end++;
                if (end - offset > snapshot.Limits.MaximumStringBytes)
                    throw Failure(
                        snapshot, checked(nameBufferOffset + (long)offset), field,
                        "bounded null-terminated name",
                        Number(end - offset),
                        TribesDiagnosticCode.LengthOutOfRange);
            }
            if (end == names.Length)
                throw Failure(
                    snapshot, checked(nameBufferOffset + (long)offset), field,
                    "null-terminated name",
                    "unterminated", TribesDiagnosticCode.UnexpectedEnd);
            return Encoding.ASCII.GetString(names, offset, end - offset);
        }

        private static TribesFormatException Failure(
            TribesInputSnapshot snapshot,
            long offset,
            string field,
            string expected,
            string actual,
            TribesDiagnosticCode code) =>
            new TribesFormatException(new TribesDiagnostic(
                code, snapshot.LogicalPath, offset,
                field, expected, actual));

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
