using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesQuaternion16
    {
        public TribesQuaternion16(short x, short y, short z, short w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public short X { get; }
        public short Y { get; }
        public short Z { get; }
        public short W { get; }

        public TribesQuaternionFloat Expand() =>
            new TribesQuaternionFloat(
                X / (float)short.MaxValue,
                Y / (float)short.MaxValue,
                Z / (float)short.MaxValue,
                W / (float)short.MaxValue);
    }

    public struct TribesQuaternionFloat
    {
        public TribesQuaternionFloat(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public float W { get; }
    }

    public sealed class TribesShapeNode
    {
        internal TribesShapeNode(
            int nameIndex,
            int parentNodeIndex,
            int subSequenceCount,
            int firstSubSequenceIndex,
            int defaultTransformIndex)
        {
            NameIndex = nameIndex;
            ParentNodeIndex = parentNodeIndex;
            SubSequenceCount = subSequenceCount;
            FirstSubSequenceIndex = firstSubSequenceIndex;
            DefaultTransformIndex = defaultTransformIndex;
        }

        public int NameIndex { get; }
        public int ParentNodeIndex { get; }
        public int SubSequenceCount { get; }
        public int FirstSubSequenceIndex { get; }
        public int DefaultTransformIndex { get; }
    }

    public sealed class TribesShapeTransform
    {
        internal TribesShapeTransform(
            TribesQuaternion16 rotation,
            TribesFloat3 translation,
            bool hasScale,
            TribesFloat3 scale)
        {
            Rotation = rotation;
            Translation = translation;
            HasScale = hasScale;
            Scale = scale;
        }

        public TribesQuaternion16 Rotation { get; }
        public TribesFloat3 Translation { get; }
        public bool HasScale { get; }
        public TribesFloat3 Scale { get; }
    }

    public sealed class TribesShapeObject
    {
        internal TribesShapeObject(
            int nameIndex,
            int flags,
            int meshIndex,
            int nodeIndex,
            TribesFloat3 offset,
            int subSequenceCount,
            int firstSubSequenceIndex)
        {
            NameIndex = nameIndex;
            Flags = flags;
            MeshIndex = meshIndex;
            NodeIndex = nodeIndex;
            Offset = offset;
            SubSequenceCount = subSequenceCount;
            FirstSubSequenceIndex = firstSubSequenceIndex;
        }

        public int NameIndex { get; }
        public int Flags { get; }
        public int MeshIndex { get; }
        public int NodeIndex { get; }
        public TribesFloat3 Offset { get; }
        public int SubSequenceCount { get; }
        public int FirstSubSequenceIndex { get; }
    }

    public sealed class TribesShapeDetail
    {
        internal TribesShapeDetail(int rootNodeIndex, float size)
        {
            RootNodeIndex = rootNodeIndex;
            Size = size;
        }

        public int RootNodeIndex { get; }
        public float Size { get; }
    }

    public sealed class TribesShapeDetailPlan
    {
        internal TribesShapeDetailPlan(
            int detailIndex,
            int rootNodeIndex,
            int[] nodeIndices,
            int[] objectIndices)
        {
            DetailIndex = detailIndex;
            RootNodeIndex = rootNodeIndex;
            NodeIndices = Array.AsReadOnly((int[])nodeIndices.Clone());
            ObjectIndices = Array.AsReadOnly((int[])objectIndices.Clone());
        }

        public int DetailIndex { get; }
        public int RootNodeIndex { get; }
        public IReadOnlyList<int> NodeIndices { get; }
        public IReadOnlyList<int> ObjectIndices { get; }
    }

    public sealed class TribesShapeMeshBlock
    {
        internal TribesShapeMeshBlock(
            int byteOffset,
            int byteLength,
            int version,
            int verticesPerFrame,
            int textureVerticesPerFrame,
            float radius,
            bool hasMeshScale,
            TribesFloat3 meshScale,
            TribesFloat3 meshOrigin,
            TribesShapePackedVertex[] vertices,
            TribesShapeTextureVertex[] textureVertices,
            TribesShapeFace[] faces,
            TribesShapeFrame[] frames)
        {
            ByteOffset = byteOffset;
            ByteLength = byteLength;
            Version = version;
            VerticesPerFrame = verticesPerFrame;
            TextureVerticesPerFrame = textureVerticesPerFrame;
            Radius = radius;
            HasMeshScale = hasMeshScale;
            MeshScale = meshScale;
            MeshOrigin = meshOrigin;
            Vertices = ReadOnly(vertices);
            TextureVertices = ReadOnly(textureVertices);
            Faces = ReadOnly(faces);
            Frames = ReadOnly(frames);
        }

        public int ByteOffset { get; }
        public int ByteLength { get; }
        public int Version { get; }
        public int VerticesPerFrame { get; }
        public int TextureVerticesPerFrame { get; }
        public float Radius { get; }
        public bool HasMeshScale { get; }
        public TribesFloat3 MeshScale { get; }
        public TribesFloat3 MeshOrigin { get; }
        public IReadOnlyList<TribesShapePackedVertex> Vertices { get; }
        public IReadOnlyList<TribesShapeTextureVertex> TextureVertices { get; }
        public IReadOnlyList<TribesShapeFace> Faces { get; }
        public IReadOnlyList<TribesShapeFrame> Frames { get; }

        public IReadOnlyList<TribesFloat3> ExpandFramePositions(int frameIndex)
        {
            if (frameIndex < 0 || frameIndex >= Frames.Count)
                throw new ArgumentOutOfRangeException(nameof(frameIndex));

            TribesShapeFrame frame = Frames[frameIndex];
            var positions = new TribesFloat3[VerticesPerFrame];
            for (int index = 0; index < positions.Length; index++)
                positions[index] = ExpandPosition(
                    Vertices[frame.FirstVertex + index],
                    frame.Scale, frame.Origin);
            return Array.AsReadOnly(positions);
        }

        // A pinned behavior-only oracle identifies the first two expanded
        // vertices of each CelAnimMesh frame as its file-space AABB. No
        // oracle code is adapted here; face indices continue to address the
        // original frame array.
        public bool TryGetFrameBounds(
            int frameIndex, out TribesShapeFrameBounds bounds)
        {
            if (frameIndex < 0 || frameIndex >= Frames.Count)
                throw new ArgumentOutOfRangeException(nameof(frameIndex));
            if (VerticesPerFrame < 2)
            {
                bounds = default(TribesShapeFrameBounds);
                return false;
            }

            TribesShapeFrame frame = Frames[frameIndex];
            bounds = new TribesShapeFrameBounds(
                ExpandPosition(
                    Vertices[frame.FirstVertex], frame.Scale, frame.Origin),
                ExpandPosition(
                    Vertices[checked(frame.FirstVertex + 1)],
                    frame.Scale, frame.Origin));
            return true;
        }

        internal static TribesFloat3 ExpandPosition(
            TribesShapePackedVertex vertex,
            TribesFloat3 scale,
            TribesFloat3 origin) =>
            new TribesFloat3(
                vertex.X * scale.X + origin.X,
                vertex.Y * scale.Y + origin.Y,
                vertex.Z * scale.Z + origin.Z);

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public sealed class TribesShape
    {
        internal TribesShape(
            string logicalPath,
            long byteLength,
            string sha256,
            int version,
            float radius,
            TribesFloat3 center,
            bool hasBounds,
            TribesFloat3 boundsMinimum,
            TribesFloat3 boundsMaximum,
            int defaultMaterialCount,
            int alwaysNodeIndex,
            TribesShapeNode[] nodes,
            TribesShapeSequence[] sequences,
            TribesShapeSubSequence[] subSequences,
            TribesShapeKeyframe[] keyframes,
            TribesShapeTransform[] transforms,
            string[] names,
            TribesShapeObject[] objects,
            TribesShapeDetail[] details,
            TribesShapeTransition[] transitions,
            TribesShapeFrameTrigger[] frameTriggers,
            TribesShapeMeshBlock[] meshes,
            TribesMaterialList materials)
        {
            LogicalPath = logicalPath;
            ByteLength = byteLength;
            Sha256 = sha256;
            Version = version;
            Radius = radius;
            Center = center;
            HasBounds = hasBounds;
            BoundsMinimum = boundsMinimum;
            BoundsMaximum = boundsMaximum;
            DefaultMaterialCount = defaultMaterialCount;
            AlwaysNodeIndex = alwaysNodeIndex;
            Nodes = ReadOnly(nodes);
            Sequences = ReadOnly(sequences);
            SubSequences = ReadOnly(subSequences);
            Keyframes = ReadOnly(keyframes);
            Transforms = ReadOnly(transforms);
            Names = ReadOnly(names);
            Objects = ReadOnly(objects);
            Details = ReadOnly(details);
            Transitions = ReadOnly(transitions);
            FrameTriggers = ReadOnly(frameTriggers);
            Meshes = ReadOnly(meshes);
            Materials = materials;
        }

        public string LogicalPath { get; }
        public long ByteLength { get; }
        public string Sha256 { get; }
        public int Version { get; }
        public float Radius { get; }
        public TribesFloat3 Center { get; }
        public bool HasBounds { get; }
        public TribesFloat3 BoundsMinimum { get; }
        public TribesFloat3 BoundsMaximum { get; }
        public int SequenceCount => Sequences.Count;
        public int SubSequenceCount => SubSequences.Count;
        public int KeyframeCount => Keyframes.Count;
        public int FrameTriggerCount => FrameTriggers.Count;
        public int DefaultMaterialCount { get; }
        public int AlwaysNodeIndex { get; }
        public IReadOnlyList<TribesShapeNode> Nodes { get; }
        public IReadOnlyList<TribesShapeSequence> Sequences { get; }
        public IReadOnlyList<TribesShapeSubSequence> SubSequences { get; }
        public IReadOnlyList<TribesShapeKeyframe> Keyframes { get; }
        public IReadOnlyList<TribesShapeTransform> Transforms { get; }
        public IReadOnlyList<string> Names { get; }
        public IReadOnlyList<TribesShapeObject> Objects { get; }
        public IReadOnlyList<TribesShapeDetail> Details { get; }
        public IReadOnlyList<TribesShapeTransition> Transitions { get; }
        public IReadOnlyList<TribesShapeFrameTrigger> FrameTriggers { get; }
        public IReadOnlyList<TribesShapeMeshBlock> Meshes { get; }
        public TribesMaterialList Materials { get; }

        public TribesShapeDetailPlan BuildDetailPlan(int detailIndex)
        {
            if (detailIndex < 0 || detailIndex >= Details.Count)
                throw new ArgumentOutOfRangeException(nameof(detailIndex));

            int rootNodeIndex = Details[detailIndex].RootNodeIndex;
            if (rootNodeIndex < 0)
                return new TribesShapeDetailPlan(
                    detailIndex, rootNodeIndex,
                    Array.Empty<int>(), Array.Empty<int>());

            var children = new List<int>[Nodes.Count];
            for (int nodeIndex = 0; nodeIndex < Nodes.Count; nodeIndex++)
            {
                int parentIndex = Nodes[nodeIndex].ParentNodeIndex;
                if (parentIndex < 0)
                    continue;
                if (children[parentIndex] == null)
                    children[parentIndex] = new List<int>();
                children[parentIndex].Add(nodeIndex);
            }

            var included = new bool[Nodes.Count];
            var pending = new Queue<int>();
            var nodeIndices = new List<int>();
            included[rootNodeIndex] = true;
            pending.Enqueue(rootNodeIndex);
            while (pending.Count != 0)
            {
                int nodeIndex = pending.Dequeue();
                nodeIndices.Add(nodeIndex);
                List<int> nodeChildren = children[nodeIndex];
                if (nodeChildren == null)
                    continue;
                foreach (int childIndex in nodeChildren)
                {
                    included[childIndex] = true;
                    pending.Enqueue(childIndex);
                }
            }

            var objectIndices = new List<int>();
            for (int objectIndex = 0; objectIndex < Objects.Count; objectIndex++)
            {
                int nodeIndex = Objects[objectIndex].NodeIndex;
                if (nodeIndex >= 0 && included[nodeIndex])
                    objectIndices.Add(objectIndex);
            }

            return new TribesShapeDetailPlan(
                detailIndex, rootNodeIndex,
                nodeIndices.ToArray(), objectIndices.ToArray());
        }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    // Layout adapted from the pinned MIT open-siege/siege-studio DarkStar
    // reader recorded in THIRD-PARTY-NOTICES.md. Values remain in file space.
    public static class TribesShapeDecoder
    {
        private const int ShapeHeaderCount = 11;
        private const int ShapeHeaderBytes = ShapeHeaderCount * 4;

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesShape shape,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            shape = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits, out TribesInputSnapshot snapshot,
                    out diagnostic))
                return false;

            try
            {
                TribesBoundedReader fullReader = snapshot.OpenReader();
                int declaredLength = fullReader.ReadInt32LittleEndian(
                    4, "shape.persistentLength");
                if (declaredLength < 0 ||
                    declaredLength > fullReader.Length - 8)
                    return Fail(snapshot, 4, "shape.persistentLength",
                        "nonnegative declared prefix within the resource",
                        Number(declaredLength), out diagnostic,
                        TribesDiagnosticCode.LengthOutOfRange);
                TribesBoundedReader reader = fullReader.Slice(
                    0, checked(declaredLength + 8), "shape");
                if (!TryReadPersistentHeader(
                        snapshot, reader, 0, "shape", out string className,
                        out int version, out int offset, out diagnostic))
                    return false;
                if (className != "TS::Shape")
                    return Fail(snapshot, 10, "shape.className", "TS::Shape",
                        className, out diagnostic);
                if (version < 6 || version > 8)
                    return Fail(snapshot, offset - 4, "shape.version", "6, 7 or 8",
                        Number(version), out diagnostic,
                        TribesDiagnosticCode.UnsupportedVersion);

                int[] counts = new int[ShapeHeaderCount];
                long aggregateCount = 0;
                for (int index = 0; index < counts.Length; index++)
                {
                    counts[index] = reader.ReadInt32LittleEndian(
                        checked(offset + index * 4), "shape.counts");
                    if (counts[index] < 0 ||
                        counts[index] > snapshot.Limits.MaximumCollectionCount)
                        return Fail(snapshot, checked(offset + index * 4),
                            "shape.counts", "bounded nonnegative count",
                            Number(counts[index]), out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    aggregateCount = checked(aggregateCount + counts[index]);
                }
                if (aggregateCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, offset, "shape.aggregateCount",
                        "bounded aggregate count", Number(aggregateCount),
                        out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                offset = checked(offset + ShapeHeaderBytes);

                float radius = ReadFinite(
                    snapshot, reader, offset, "shape.radius");
                if (radius < 0f)
                    return Fail(snapshot, offset, "shape.radius", "nonnegative",
                        radius.ToString("R", CultureInfo.InvariantCulture),
                        out diagnostic);
                TribesFloat3 center = ReadFloat3(
                    snapshot, reader, checked(offset + 4), "shape.center");
                offset = checked(offset + 16);
                bool hasBounds = version == 8;
                TribesFloat3 boundsMinimum = default(TribesFloat3);
                TribesFloat3 boundsMaximum = default(TribesFloat3);
                if (hasBounds)
                {
                    boundsMinimum = ReadFloat3(snapshot, reader, offset,
                        "shape.boundsMinimum");
                    boundsMaximum = ReadFloat3(
                        snapshot, reader, checked(offset + 12),
                        "shape.boundsMaximum");
                    if (!Ordered(boundsMinimum, boundsMaximum))
                        return Fail(snapshot, offset, "shape.bounds",
                            "ordered finite bounds", "minimum exceeds maximum",
                            out diagnostic);
                    offset = checked(offset + 24);
                }

                int nodeBytes = version <= 7 ? 20 : 10;
                var nodes = new TribesShapeNode[counts[0]];
                reader.Slice(offset, reader.CheckedByteCount(
                    counts[0], nodeBytes, "shape.nodes"), "shape.nodes");
                for (int index = 0; index < nodes.Length; index++)
                {
                    int record = checked(offset + index * nodeBytes);
                    nodes[index] = version <= 7
                        ? new TribesShapeNode(
                            reader.ReadInt32LittleEndian(record, "node.name"),
                            reader.ReadInt32LittleEndian(record + 4, "node.parent"),
                            reader.ReadInt32LittleEndian(record + 8, "node.subSequenceCount"),
                            reader.ReadInt32LittleEndian(record + 12, "node.firstSubSequence"),
                            reader.ReadInt32LittleEndian(record + 16, "node.defaultTransform"))
                        : new TribesShapeNode(
                            reader.ReadInt16LittleEndian(record, "node.name"),
                            reader.ReadInt16LittleEndian(record + 2, "node.parent"),
                            reader.ReadInt16LittleEndian(record + 4, "node.subSequenceCount"),
                            reader.ReadInt16LittleEndian(record + 6, "node.firstSubSequence"),
                            reader.ReadInt16LittleEndian(record + 8, "node.defaultTransform"));
                }
                offset = checked(offset + counts[0] * nodeBytes);

                TribesShapeSequence[] sequences =
                    TribesShapeAnimationDecoder.ReadSequences(
                        snapshot, reader, ref offset, counts[1]);
                TribesShapeSubSequence[] subSequences =
                    TribesShapeAnimationDecoder.ReadSubSequences(
                        reader, ref offset, counts[2], version);
                TribesShapeKeyframe[] keyframes =
                    TribesShapeAnimationDecoder.ReadKeyframes(
                        snapshot, reader, ref offset, counts[3], version);

                int transformBytes = version == 6 ? 40 : version == 7 ? 32 : 20;
                var transforms = new TribesShapeTransform[counts[4]];
                reader.Slice(offset, reader.CheckedByteCount(
                    counts[4], transformBytes, "shape.transforms"),
                    "shape.transforms");
                for (int index = 0; index < transforms.Length; index++)
                {
                    int record = checked(offset + index * transformBytes);
                    TribesQuaternion16 rotation = version == 6
                        ? ReadQuaternionFloatAs16(snapshot, reader, record, "transform.rotation")
                        : ReadQuaternion16(reader, record, "transform.rotation");
                    int tOff = version == 6 ? record + 16 : record + 8;
                    TribesFloat3 translation = ReadFloat3(
                        snapshot, reader, tOff,
                        "transform.translation");
                    TribesFloat3 scale = version <= 7
                        ? ReadFloat3(snapshot, reader, tOff + 12,
                            "transform.scale")
                        : default(TribesFloat3);
                    transforms[index] = new TribesShapeTransform(
                        rotation, translation, version <= 7, scale);
                }
                offset = checked(offset + counts[4] * transformBytes);

                var names = new string[counts[5]];
                reader.Slice(offset, reader.CheckedByteCount(
                    counts[5], 24, "shape.names"), "shape.names");
                for (int index = 0; index < names.Length; index++)
                    names[index] = ReadFixedName(
                        snapshot, reader, checked(offset + index * 24), 24);
                offset = checked(offset + counts[5] * 24);

                int objectBytes = version <= 7 ? 72 : 28;
                var objects = new TribesShapeObject[counts[6]];
                reader.Slice(offset, reader.CheckedByteCount(
                    counts[6], objectBytes, "shape.objects"), "shape.objects");
                for (int index = 0; index < objects.Length; index++)
                {
                    int record = checked(offset + index * objectBytes);
                    objects[index] = version <= 7
                        ? new TribesShapeObject(
                            reader.ReadInt16LittleEndian(record, "object.name"),
                            reader.ReadInt16LittleEndian(record + 2, "object.flags"),
                            reader.ReadInt32LittleEndian(record + 4, "object.mesh"),
                            reader.ReadInt32LittleEndian(record + 8, "object.node"),
                            ReadFloat3(snapshot, reader, record + 52,
                                "object.offset"),
                            reader.ReadInt32LittleEndian(record + 64, "object.subSequenceCount"),
                            reader.ReadInt32LittleEndian(record + 68, "object.firstSubSequence"))
                        : new TribesShapeObject(
                            reader.ReadInt16LittleEndian(record, "object.name"),
                            reader.ReadInt16LittleEndian(record + 2, "object.flags"),
                            reader.ReadInt32LittleEndian(record + 4, "object.mesh"),
                            reader.ReadInt16LittleEndian(record + 8, "object.node"),
                            ReadFloat3(snapshot, reader, record + 12,
                                "object.offset"),
                            reader.ReadInt16LittleEndian(record + 24, "object.subSequenceCount"),
                            reader.ReadInt16LittleEndian(record + 26, "object.firstSubSequence"));
                }
                offset = checked(offset + counts[6] * objectBytes);

                var details = new TribesShapeDetail[counts[7]];
                reader.Slice(offset, reader.CheckedByteCount(
                    counts[7], 8, "shape.details"), "shape.details");
                for (int index = 0; index < details.Length; index++)
                {
                    int record = checked(offset + index * 8);
                    details[index] = new TribesShapeDetail(
                        reader.ReadInt32LittleEndian(record, "detail.rootNode"),
                        ReadFinite(snapshot, reader, record + 4,
                            "detail.size"));
                }
                offset = checked(offset + counts[7] * 8);

                TribesShapeTransition[] transitions =
                    TribesShapeAnimationDecoder.ReadTransitions(
                        snapshot, reader, ref offset, counts[9], version);
                TribesShapeFrameTrigger[] frameTriggers =
                    TribesShapeAnimationDecoder.ReadFrameTriggers(
                        snapshot, reader, ref offset, counts[10]);

                int defaultMaterialCount = reader.ReadInt32LittleEndian(
                    offset, "shape.defaultMaterialCount");
                int alwaysNodeIndex = reader.ReadInt32LittleEndian(
                    checked(offset + 4), "shape.alwaysNode");
                if (defaultMaterialCount < 0)
                    return Fail(snapshot, offset, "shape.defaultMaterialCount",
                        "nonnegative", Number(defaultMaterialCount),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                offset = checked(offset + 8);

                var meshes = new TribesShapeMeshBlock[counts[8]];
                for (int index = 0; index < meshes.Length; index++)
                {
                    int meshStart = offset;
                    if (!TryReadEmbeddedBlock(
                            snapshot, reader, ref offset, "shape.meshes",
                            "TS::CelAnimMesh", 1, 3,
                            false, out int meshVersion, out _, out diagnostic))
                        return false;
                    int meshLength = checked(offset - meshStart);
                    TribesBoundedReader meshReader = reader.Slice(
                        meshStart, meshLength, "shape.meshes");
                    if (!TribesShapeMeshDecoder.TryReadEmbedded(
                            snapshot, meshReader, meshStart,
                            out TribesShapeMeshBlock mesh, out diagnostic))
                        return false;
                    if (mesh.Version != meshVersion)
                        return Fail(snapshot, meshStart, "shape.meshVersion",
                            Number(meshVersion), Number(mesh.Version),
                            out diagnostic);
                    meshes[index] = mesh;
                }

                int hasMaterials = reader.ReadInt32LittleEndian(
                    offset, "shape.hasMaterials");
                offset = checked(offset + 4);
                TribesMaterialList materials = null;
                if (hasMaterials == 1)
                {
                    if (!TryReadEmbeddedBlock(
                            snapshot, reader, ref offset, "shape.materials",
                            "TS::MaterialList", 2, 4,
                            true, out _, out byte[] materialBytes,
                            out diagnostic))
                        return false;
                    using (var materialStream = new MemoryStream(
                        materialBytes, false))
                        if (!TribesResourceDecoders.TryReadMaterialList(
                                materialStream, snapshot.LogicalPath,
                                out materials, out diagnostic,
                                snapshot.Limits))
                            return false;
                }
                else if (hasMaterials != 0)
                {
                    return Fail(snapshot, offset - 4, "shape.hasMaterials",
                        "0 or 1", Number(hasMaterials), out diagnostic);
                }
                if (offset != reader.Length)
                    return Fail(snapshot, offset, "shape.end",
                        Number(reader.Length), Number(offset), out diagnostic);
                if (!ValidateReferences(
                        snapshot, nodes, sequences, subSequences, keyframes,
                        transforms.Length, names.Length, objects, details,
                        transitions, frameTriggers.Length, meshes.Length,
                        alwaysNodeIndex, out diagnostic))
                    return false;

                shape = new TribesShape(
                    snapshot.LogicalPath, snapshot.ByteLength, snapshot.Sha256,
                    version, radius, center, hasBounds, boundsMinimum,
                    boundsMaximum, defaultMaterialCount, alwaysNodeIndex, nodes,
                    sequences, subSequences, keyframes, transforms, names,
                    objects, details, transitions, frameTriggers, meshes,
                    materials);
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
                return Fail(snapshot, 0, "shape.layout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        internal static bool TryReadPersistentHeader(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int absoluteBase,
            string field,
            out string className,
            out int version,
            out int bodyOffset,
            out TribesDiagnostic diagnostic)
        {
            className = string.Empty;
            version = 0;
            bodyOffset = 0;
            if (reader.ReadAscii(0, 4, field + ".magic") != "PERS")
                return Fail(snapshot, absoluteBase, field + ".magic", "PERS",
                    "mismatch", out diagnostic);
            int declared = reader.ReadInt32LittleEndian(
                4, field + ".persistentLength");
            if (declared != reader.Length - 8)
                return Fail(snapshot, absoluteBase + 4,
                    field + ".persistentLength",
                    Number(reader.Length - 8), Number(declared), out diagnostic);
            int nameLength = reader.ReadInt16LittleEndian(
                8, field + ".classNameLength");
            if (nameLength <= 0 || nameLength > reader.MaximumStringBytes)
                return Fail(snapshot, absoluteBase + 8,
                    field + ".classNameLength",
                    "bounded positive", Number(nameLength), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            className = reader.ReadAscii(10, nameLength, field + ".className");
            int terminatorBytes = nameLength < 16 ? 1 : 0;
            if (terminatorBytes != 0 && reader.ReadByte(
                    checked(10 + nameLength), field + ".classNameTerminator") != 0)
                return Fail(snapshot,
                    checked(absoluteBase + 10 + nameLength),
                    field + ".classNameTerminator", "zero", "nonzero",
                    out diagnostic);
            int versionOffset = checked(10 + nameLength + terminatorBytes);
            version = reader.ReadInt32LittleEndian(
                versionOffset, field + ".version");
            bodyOffset = checked(versionOffset + 4);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadEmbeddedBlock(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            ref int offset,
            string field,
            string expectedClass,
            int minimumVersion,
            int maximumVersion,
            bool copyBytes,
            out int version,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            version = 0;
            bytes = Array.Empty<byte>();
            int declared = reader.ReadInt32LittleEndian(
                checked(offset + 4), field + ".persistentLength");
            if (declared < 0)
                return Fail(snapshot, offset + 4, field + ".persistentLength",
                    "nonnegative", Number(declared), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            int total = checked(declared + 8);
            TribesBoundedReader block = reader.Slice(offset, total, field);
            if (!TryReadPersistentHeader(
                    snapshot, block, offset, field, out string className,
                    out version, out _, out diagnostic))
                return false;
            if (className != expectedClass)
                return Fail(snapshot, offset + 10, field + ".className",
                    expectedClass, className, out diagnostic);
            if (version < minimumVersion || version > maximumVersion)
                return Fail(snapshot, offset, field + ".version",
                    minimumVersion + ".." + maximumVersion, Number(version),
                    out diagnostic, TribesDiagnosticCode.UnsupportedVersion);
            if (copyBytes)
                bytes = reader.ReadBytes(offset, total, field);
            offset = checked(offset + total);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool ValidateReferences(
            TribesInputSnapshot snapshot,
            TribesShapeNode[] nodes,
            TribesShapeSequence[] sequences,
            TribesShapeSubSequence[] subSequences,
            TribesShapeKeyframe[] keyframes,
            int transformCount,
            int nameCount,
            TribesShapeObject[] objects,
            TribesShapeDetail[] details,
            TribesShapeTransition[] transitions,
            int frameTriggerCount,
            int meshCount,
            int alwaysNodeIndex,
            out TribesDiagnostic diagnostic)
        {
            for (int index = 0; index < nodes.Length; index++)
            {
                TribesShapeNode node = nodes[index];
                if (!OptionalIndex(node.NameIndex, nameCount) ||
                    !OptionalIndex(node.ParentNodeIndex, nodes.Length) ||
                    !OptionalIndex(node.DefaultTransformIndex, transformCount) ||
                    !Range(node.FirstSubSequenceIndex,
                        node.SubSequenceCount, subSequences.Length))
                    return Fail(snapshot, 0, "shape.nodeReferences",
                        "indices within decoded arrays", Number(index),
                        out diagnostic);
            }
            var states = new byte[nodes.Length];
            for (int index = 0; index < nodes.Length; index++)
                if (!VisitNodeIterative(nodes, states, index))
                    return Fail(snapshot, 0, "shape.nodeHierarchy",
                        "acyclic parent graph", Number(index), out diagnostic);

            for (int index = 0; index < objects.Length; index++)
            {
                TribesShapeObject value = objects[index];
                if (!OptionalIndex(value.NameIndex, nameCount) ||
                    !OptionalIndex(value.MeshIndex, meshCount) ||
                    !OptionalIndex(value.NodeIndex, nodes.Length) ||
                    !Range(value.FirstSubSequenceIndex,
                        value.SubSequenceCount, subSequences.Length))
                    return Fail(snapshot, 0, "shape.objectReferences",
                        "indices within decoded arrays", Number(index),
                        out diagnostic);
            }
            for (int index = 0; index < sequences.Length; index++)
            {
                TribesShapeSequence value = sequences[index];
                if (!OptionalIndex(value.NameIndex, nameCount) ||
                    value.FrameTriggerCount < 0 ||
                    value.FrameTriggerCount > 0 &&
                    !Range(value.FirstFrameTriggerIndex,
                        value.FrameTriggerCount, frameTriggerCount) ||
                    value.IflSubSequenceCount < 0 ||
                    value.IflSubSequenceCount > 0 &&
                    !Range(value.FirstIflSubSequenceIndex,
                        value.IflSubSequenceCount, subSequences.Length))
                    return Fail(snapshot, 0, "shape.sequenceReferences",
                        "indices within decoded arrays", Number(index),
                        out diagnostic);
            }
            for (int index = 0; index < subSequences.Length; index++)
            {
                TribesShapeSubSequence value = subSequences[index];
                if (!OptionalIndex(value.SequenceIndex, sequences.Length) ||
                    !Range(value.FirstKeyframeIndex,
                        value.KeyframeCount, keyframes.Length))
                    return Fail(snapshot, 0, "shape.subSequenceReferences",
                        "indices within decoded arrays", Number(index),
                        out diagnostic);
            }
            for (int index = 0; index < transitions.Length; index++)
                if (!OptionalIndex(
                        transitions[index].StartSequenceIndex,
                        sequences.Length) ||
                    !OptionalIndex(
                        transitions[index].EndSequenceIndex,
                        sequences.Length))
                    return Fail(snapshot, 0, "shape.transitionSequences",
                        "sequence indices or sentinel", Number(index),
                        out diagnostic);
            for (int index = 0; index < details.Length; index++)
                if (!OptionalIndex(details[index].RootNodeIndex, nodes.Length))
                    return Fail(snapshot, 0, "shape.detailRoot",
                        "node index or -1", Number(details[index].RootNodeIndex),
                        out diagnostic);
            if (!OptionalIndex(alwaysNodeIndex, nodes.Length))
                return Fail(snapshot, 0, "shape.alwaysNode",
                    "node index or -1", Number(alwaysNodeIndex), out diagnostic);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool VisitNodeIterative(
            TribesShapeNode[] nodes, byte[] states, int index)
        {
            int current = index;
            while (current >= 0 && states[current] == 0)
            {
                states[current] = 1;
                current = nodes[current].ParentNodeIndex;
            }
            if (current >= 0 && states[current] == 1)
                return false;
            current = index;
            while (current >= 0 && states[current] == 1)
            {
                states[current] = 2;
                current = nodes[current].ParentNodeIndex;
            }
            return true;
        }

        private static bool OptionalIndex(int index, int count) =>
            index == -1 || index >= 0 && index < count;

        private static bool Range(int first, int count, int total)
        {
            if (count < 0)
                return false;
            if (count == 0)
                return first == 0 || first == -1;
            if (first < 0)
                return false;
            return (long)first + count <= total;
        }

        private static string ReadFixedName(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            int length)
        {
            byte[] bytes = reader.ReadBytes(offset, length, "shape.name");
            int end = Array.IndexOf(bytes, (byte)0);
            if (end < 0)
                end = bytes.Length;
            for (int index = 0; index < end; index++)
                if (bytes[index] < 0x20 || bytes[index] > 0x7e)
                    throw new TribesFormatException(new TribesDiagnostic(
                        TribesDiagnosticCode.InvalidEncoding,
                        snapshot.LogicalPath, offset + index, "shape.name",
                        "printable ASCII", bytes[index].ToString("x2")));
            return Encoding.ASCII.GetString(bytes, 0, end);
        }

        private static TribesQuaternion16 ReadQuaternion16(
            TribesBoundedReader reader, int offset, string field) =>
            new TribesQuaternion16(
                reader.ReadInt16LittleEndian(offset, field + ".x"),
                reader.ReadInt16LittleEndian(checked(offset + 2), field + ".y"),
                reader.ReadInt16LittleEndian(checked(offset + 4), field + ".z"),
                reader.ReadInt16LittleEndian(checked(offset + 6), field + ".w"));

        private static TribesQuaternion16 ReadQuaternionFloatAs16(
            TribesInputSnapshot snapshot, TribesBoundedReader reader, int offset, string field)
        {
            static short Pack(float v) => (short)Math.Clamp((int)MathF.Round(v * 32767f), short.MinValue, short.MaxValue);
            return new TribesQuaternion16(
                Pack(ReadFinite(snapshot, reader, offset, field + ".x")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 4), field + ".y")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 8), field + ".z")),
                Pack(ReadFinite(snapshot, reader, checked(offset + 12), field + ".w")));
        }

        private static TribesFloat3 ReadFloat3(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            string field) =>
            new TribesFloat3(
                ReadFinite(snapshot, reader, offset, field + ".x"),
                ReadFinite(snapshot, reader, checked(offset + 4), field + ".y"),
                ReadFinite(snapshot, reader, checked(offset + 8), field + ".z"));

        private static float ReadFinite(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            string field)
        {
            float value = reader.ReadSingleLittleEndian(offset, field);
            if (!Finite(value))
                throw new TribesFormatException(new TribesDiagnostic(
                    TribesDiagnosticCode.MalformedHeader, snapshot.LogicalPath,
                    offset, field, "finite single", "non-finite"));
            return value;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool Ordered(
            TribesFloat3 minimum, TribesFloat3 maximum) =>
            minimum.X <= maximum.X && minimum.Y <= maximum.Y &&
            minimum.Z <= maximum.Z;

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
