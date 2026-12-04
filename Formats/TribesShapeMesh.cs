using System;
using System.Globalization;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesShapePackedVertex
    {
        public TribesShapePackedVertex(byte x, byte y, byte z, byte normalIndex)
        {
            X = x;
            Y = y;
            Z = z;
            NormalIndex = normalIndex;
        }

        public byte X { get; }
        public byte Y { get; }
        public byte Z { get; }
        public byte NormalIndex { get; }
    }

    public struct TribesShapeTextureVertex
    {
        public TribesShapeTextureVertex(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }
    }

    public struct TribesShapeFace
    {
        public TribesShapeFace(
            int vertex0, int texture0,
            int vertex1, int texture1,
            int vertex2, int texture2,
            int materialIndex)
        {
            Vertex0 = vertex0;
            Texture0 = texture0;
            Vertex1 = vertex1;
            Texture1 = texture1;
            Vertex2 = vertex2;
            Texture2 = texture2;
            MaterialIndex = materialIndex;
        }

        public int Vertex0 { get; }
        public int Texture0 { get; }
        public int Vertex1 { get; }
        public int Texture1 { get; }
        public int Vertex2 { get; }
        public int Texture2 { get; }
        public int MaterialIndex { get; }
    }

    public struct TribesShapeFrame
    {
        public TribesShapeFrame(
            int firstVertex,
            bool hasScale,
            TribesFloat3 scale,
            TribesFloat3 origin)
        {
            FirstVertex = firstVertex;
            HasScale = hasScale;
            Scale = scale;
            Origin = origin;
        }

        public int FirstVertex { get; }
        public bool HasScale { get; }
        public TribesFloat3 Scale { get; }
        public TribesFloat3 Origin { get; }
    }

    public struct TribesShapeFrameBounds
    {
        public TribesShapeFrameBounds(
            TribesFloat3 minimum, TribesFloat3 maximum)
        {
            Minimum = minimum;
            Maximum = maximum;
        }

        public TribesFloat3 Minimum { get; }
        public TribesFloat3 Maximum { get; }
    }

    internal static class TribesShapeMeshDecoder
    {
        private const int UnusedTextureFrameCountV3 =
            unchecked((int)0xcdcdcdcd);

        internal static bool TryReadEmbedded(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int absoluteBase,
            out TribesShapeMeshBlock mesh,
            out TribesDiagnostic diagnostic)
        {
            mesh = null;
            try
            {
                if (!TribesShapeDecoder.TryReadPersistentHeader(
                        snapshot, reader, absoluteBase, "shape.mesh",
                        out string className, out int version,
                        out int offset, out diagnostic))
                    return false;
                if (className != "TS::CelAnimMesh")
                    return Fail(snapshot, absoluteBase + 10,
                        "shape.mesh.className", "TS::CelAnimMesh", className,
                        out diagnostic);
                if (version < 1 || version > 3)
                    return Fail(snapshot, absoluteBase + offset - 4,
                        "shape.mesh.version", "1..3", Number(version),
                        out diagnostic, TribesDiagnosticCode.UnsupportedVersion);

                int countFields = version == 1 ? 5 : 6;
                int[] counts = new int[countFields];
                long aggregateCount = 0;
                for (int index = 0; index < counts.Length; index++)
                {
                    counts[index] = reader.ReadInt32LittleEndian(
                        checked(offset + index * 4), "shape.mesh.counts");
                    if (version == 3 && index == 5 && counts[2] == 0 &&
                        counts[index] == UnusedTextureFrameCountV3)
                        counts[index] = 0;
                    if (counts[index] < 0 ||
                        counts[index] > snapshot.Limits.MaximumCollectionCount)
                        return Fail(snapshot,
                            checked(absoluteBase + offset + index * 4),
                            "shape.mesh.counts", "bounded nonnegative count",
                            Number(counts[index]), out diagnostic,
                            TribesDiagnosticCode.CountOutOfRange);
                    if (index != 1 && index != 5)
                        aggregateCount = checked(aggregateCount + counts[index]);
                }
                if (aggregateCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, absoluteBase + offset,
                        "shape.mesh.aggregateCount", "bounded aggregate count",
                        Number(aggregateCount), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                offset = checked(offset + countFields * 4);

                int vertexCount = counts[0];
                int verticesPerFrame = counts[1];
                int textureVertexCount = counts[2];
                int faceCount = counts[3];
                int frameCount = counts[4];
                int textureVerticesPerFrame = version == 1
                    ? textureVertexCount
                    : counts[5];
                if (!ValidPerFrame(vertexCount, verticesPerFrame, frameCount))
                    return Fail(snapshot, absoluteBase + offset,
                        "shape.mesh.verticesPerFrame",
                        "zero without frames or positive within vertex count",
                        Number(verticesPerFrame), out diagnostic);
                if (textureVerticesPerFrame != 0 && !ValidPerFrame(
                        textureVertexCount, textureVerticesPerFrame,
                        frameCount))
                    return Fail(snapshot, absoluteBase + offset,
                        "shape.mesh.textureVerticesPerFrame",
                        "zero for a static set or positive within texture count",
                        Number(textureVerticesPerFrame), out diagnostic);

                bool hasMeshScale = version < 3;
                TribesFloat3 meshScale = default(TribesFloat3);
                TribesFloat3 meshOrigin = default(TribesFloat3);
                if (hasMeshScale)
                {
                    meshScale = ReadFloat3(
                        snapshot, reader, absoluteBase, offset,
                        "shape.mesh.scale");
                    meshOrigin = ReadFloat3(
                        snapshot, reader, absoluteBase, checked(offset + 12),
                        "shape.mesh.origin");
                    offset = checked(offset + 24);
                }
                float radius = ReadFinite(
                    snapshot, reader, absoluteBase, offset,
                    "shape.mesh.radius");
                if (radius < 0f)
                    return Fail(snapshot, absoluteBase + offset,
                        "shape.mesh.radius", "nonnegative",
                        radius.ToString("R", CultureInfo.InvariantCulture),
                        out diagnostic);
                offset = checked(offset + 4);

                int vertexDataOffset = offset;
                var vertices = new TribesShapePackedVertex[vertexCount];
                reader.Slice(offset, reader.CheckedByteCount(
                    vertexCount, 4, "shape.mesh.vertices"),
                    "shape.mesh.vertices");
                for (int index = 0; index < vertices.Length; index++)
                {
                    int record = checked(offset + index * 4);
                    vertices[index] = new TribesShapePackedVertex(
                        reader.ReadByte(record, "shape.mesh.vertex.x"),
                        reader.ReadByte(checked(record + 1),
                            "shape.mesh.vertex.y"),
                        reader.ReadByte(checked(record + 2),
                            "shape.mesh.vertex.z"),
                        reader.ReadByte(checked(record + 3),
                            "shape.mesh.vertex.normal"));
                }
                offset = checked(offset + vertexCount * 4);

                var textureVertices =
                    new TribesShapeTextureVertex[textureVertexCount];
                reader.Slice(offset, reader.CheckedByteCount(
                    textureVertexCount, 8, "shape.mesh.textureVertices"),
                    "shape.mesh.textureVertices");
                for (int index = 0; index < textureVertices.Length; index++)
                {
                    int record = checked(offset + index * 8);
                    textureVertices[index] = new TribesShapeTextureVertex(
                        ReadFinite(snapshot, reader, absoluteBase, record,
                            "shape.mesh.textureVertex.x"),
                        ReadFinite(snapshot, reader, absoluteBase,
                            checked(record + 4),
                            "shape.mesh.textureVertex.y"));
                }
                offset = checked(offset + textureVertexCount * 8);

                var faces = new TribesShapeFace[faceCount];
                reader.Slice(offset, reader.CheckedByteCount(
                    faceCount, 28, "shape.mesh.faces"), "shape.mesh.faces");
                int vertexIndexLimit = verticesPerFrame == 0
                    ? vertexCount
                    : verticesPerFrame;
                int textureIndexLimit = textureVerticesPerFrame == 0
                    ? textureVertexCount
                    : textureVerticesPerFrame;
                for (int index = 0; index < faces.Length; index++)
                {
                    int record = checked(offset + index * 28);
                    var face = new TribesShapeFace(
                        reader.ReadInt32LittleEndian(record,
                            "shape.mesh.face.vertex0"),
                        reader.ReadInt32LittleEndian(checked(record + 4),
                            "shape.mesh.face.texture0"),
                        reader.ReadInt32LittleEndian(checked(record + 8),
                            "shape.mesh.face.vertex1"),
                        reader.ReadInt32LittleEndian(checked(record + 12),
                            "shape.mesh.face.texture1"),
                        reader.ReadInt32LittleEndian(checked(record + 16),
                            "shape.mesh.face.vertex2"),
                        reader.ReadInt32LittleEndian(checked(record + 20),
                            "shape.mesh.face.texture2"),
                        reader.ReadInt32LittleEndian(checked(record + 24),
                            "shape.mesh.face.material"));
                    if (!Index(face.Vertex0, vertexIndexLimit) ||
                        !Index(face.Vertex1, vertexIndexLimit) ||
                        !Index(face.Vertex2, vertexIndexLimit) ||
                        !Index(face.Texture0, textureIndexLimit) ||
                        !Index(face.Texture1, textureIndexLimit) ||
                        !Index(face.Texture2, textureIndexLimit))
                        return Fail(snapshot, absoluteBase + record,
                            "shape.mesh.face.indices",
                            "indices within one frame", Number(index),
                            out diagnostic);
                    faces[index] = face;
                }
                offset = checked(offset + faceCount * 28);

                int frameBytes = version < 3 ? 4 : 28;
                var frames = new TribesShapeFrame[frameCount];
                reader.Slice(offset, reader.CheckedByteCount(
                    frameCount, frameBytes, "shape.mesh.frames"),
                    "shape.mesh.frames");
                for (int index = 0; index < frames.Length; index++)
                {
                    int record = checked(offset + index * frameBytes);
                    int firstVertex = reader.ReadInt32LittleEndian(
                        record, "shape.mesh.frame.firstVertex");
                    if (firstVertex < 0 ||
                        (long)firstVertex + verticesPerFrame > vertexCount)
                        return Fail(snapshot, absoluteBase + record,
                            "shape.mesh.frame.firstVertex",
                            "frame range within vertices", Number(firstVertex),
                            out diagnostic);
                    TribesFloat3 frameScale = version == 3
                        ? ReadFloat3(snapshot, reader, absoluteBase,
                            checked(record + 4), "shape.mesh.frame.scale")
                        : meshScale;
                    TribesFloat3 frameOrigin = version == 3
                        ? ReadFloat3(snapshot, reader, absoluteBase,
                            checked(record + 16), "shape.mesh.frame.origin")
                        : meshOrigin;
                    frames[index] = new TribesShapeFrame(
                        firstVertex, version == 3, frameScale, frameOrigin);
                }
                offset = checked(offset + frameCount * frameBytes);
                for (int frameIndex = 0; frameIndex < frames.Length; frameIndex++)
                {
                    TribesShapeFrame frame = frames[frameIndex];
                    for (int vertexIndex = 0;
                        vertexIndex < verticesPerFrame;
                        vertexIndex++)
                    {
                        int absoluteVertexIndex = checked(
                            frame.FirstVertex + vertexIndex);
                        TribesFloat3 position =
                            TribesShapeMeshBlock.ExpandPosition(
                                vertices[absoluteVertexIndex],
                                frame.Scale, frame.Origin);
                        if (!Finite(position.X) ||
                            !Finite(position.Y) ||
                            !Finite(position.Z))
                            return Fail(snapshot, checked(absoluteBase +
                                    vertexDataOffset + absoluteVertexIndex * 4),
                                "shape.mesh.frame.expandedPosition",
                                "finite position", "non-finite",
                                out diagnostic);
                    }
                }
                if (offset != reader.Length)
                    return Fail(snapshot, absoluteBase + offset,
                        "shape.mesh.end", Number(reader.Length), Number(offset),
                        out diagnostic);

                mesh = new TribesShapeMeshBlock(
                    absoluteBase, reader.Length, version, verticesPerFrame,
                    textureVerticesPerFrame, radius, hasMeshScale, meshScale,
                    meshOrigin, vertices, textureVertices, faces, frames);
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
                return Fail(snapshot, absoluteBase, "shape.mesh.layout",
                    "bounded layout", "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool ValidPerFrame(
            int total, int perFrame, int frameCount)
        {
            if (frameCount == 0)
                return perFrame == 0 || perFrame <= total;
            return perFrame > 0 && perFrame <= total;
        }

        private static bool Index(int value, int count) =>
            value >= 0 && value < count;

        private static TribesFloat3 ReadFloat3(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int absoluteBase,
            int offset,
            string field) =>
            new TribesFloat3(
                ReadFinite(snapshot, reader, absoluteBase, offset,
                    field + ".x"),
                ReadFinite(snapshot, reader, absoluteBase,
                    checked(offset + 4), field + ".y"),
                ReadFinite(snapshot, reader, absoluteBase,
                    checked(offset + 8), field + ".z"));

        private static float ReadFinite(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int absoluteBase,
            int offset,
            string field)
        {
            float value = reader.ReadSingleLittleEndian(offset, field);
            if (!Finite(value))
                throw new TribesFormatException(new TribesDiagnostic(
                    TribesDiagnosticCode.MalformedHeader,
                    snapshot.LogicalPath, checked(absoluteBase + offset),
                    field, "finite single", "non-finite"));
            return value;
        }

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
                code, snapshot.LogicalPath, offset, field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }
}
