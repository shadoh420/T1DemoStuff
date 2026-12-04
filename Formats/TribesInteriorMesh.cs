using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorMeshSurface
    {
        internal TribesInteriorMeshSurface(
            int surfaceIndex,
            int materialIndex,
            int planeIndex,
            bool renderable,
            bool collidable,
            bool linkBoundary,
            bool visibleToOutside,
            TribesFloat3 facingNormal,
            TribesFloat3[] vertices,
            TribesFloat2[] textureCoordinates,
            int[] indices)
        {
            SurfaceIndex = surfaceIndex;
            MaterialIndex = materialIndex;
            PlaneIndex = planeIndex;
            IsRenderable = renderable;
            IsCollidable = collidable;
            IsLinkBoundary = linkBoundary;
            IsVisibleToOutside = visibleToOutside;
            FacingNormal = facingNormal;
            Vertices = ReadOnly(vertices);
            TextureCoordinates = ReadOnly(textureCoordinates);
            Indices = ReadOnly(indices);
        }

        public int SurfaceIndex { get; }
        public int MaterialIndex { get; }
        public int PlaneIndex { get; }
        public bool IsRenderable { get; }
        public bool IsCollidable { get; }
        public bool IsLinkBoundary { get; }
        public bool IsVisibleToOutside { get; }
        public TribesFloat3 FacingNormal { get; }
        public IReadOnlyList<TribesFloat3> Vertices { get; }
        public IReadOnlyList<TribesFloat2> TextureCoordinates { get; }
        public IReadOnlyList<int> Indices { get; }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public sealed class TribesInteriorMesh
    {
        internal TribesInteriorMesh(
            TribesInteriorMeshSurface[] surfaces,
            int renderTriangleCount,
            int collisionTriangleCount)
        {
            Surfaces = new ReadOnlyCollection<TribesInteriorMeshSurface>(
                (TribesInteriorMeshSurface[])surfaces.Clone());
            RenderTriangleCount = renderTriangleCount;
            CollisionTriangleCount = collisionTriangleCount;
        }

        public IReadOnlyList<TribesInteriorMeshSurface> Surfaces { get; }
        public int RenderTriangleCount { get; }
        public int CollisionTriangleCount { get; }
    }

    // Builds immutable, Unity-free surface data. Native vertex order is kept;
    // coordinate conversion and engine-specific winding belong in the adapter.
    public static class TribesInteriorMeshBuilder
    {
        private const int NullMaterial = 255;

        public static bool TryBuild(
            TribesInteriorGeometry geometry,
            IReadOnlyList<TribesInt2> materialDimensions,
            out TribesInteriorMesh mesh,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            mesh = null;
            limits = limits ?? TribesReadLimits.Default;
            if (geometry == null || materialDimensions == null)
                return Fail(geometry, "mesh", "geometry and dimensions",
                    "null", out diagnostic);
            if (geometry.Surfaces.Count > limits.MaximumCollectionCount)
                return Fail(geometry, "surfaceCount", "within configured limit",
                    Number(geometry.Surfaces.Count), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);

            var collidable = new bool[geometry.Surfaces.Count];
            foreach (TribesInteriorBspLeaf leaf in geometry.Leaves)
                if (leaf.IsSolid)
                    foreach (int surfaceIndex in leaf.SurfaceIndices)
                        collidable[surfaceIndex] = true;

            long cornerCount = 0;
            long indexCount = 0;
            long renderTriangles = 0;
            long collisionTriangles = 0;
            for (int index = 0; index < geometry.Surfaces.Count; index++)
            {
                TribesInteriorSurface surface = geometry.Surfaces[index];
                if (surface.VertexCount < 3)
                    return Fail(geometry, "surface.vertexCount", "at least 3",
                        Number(surface.VertexCount), out diagnostic);
                cornerCount = checked(cornerCount + surface.VertexCount);
                int triangleCount = surface.VertexCount - 2;
                indexCount = checked(indexCount + triangleCount * 3L);
                bool renderable = !surface.IsLink &&
                    surface.MaterialIndex != NullMaterial;
                if (renderable)
                    renderTriangles = checked(renderTriangles + triangleCount);
                if (collidable[index] && !surface.IsLink)
                    collisionTriangles = checked(
                        collisionTriangles + triangleCount);
            }
            if (cornerCount > limits.MaximumCollectionCount ||
                indexCount > limits.MaximumCollectionCount ||
                renderTriangles > limits.MaximumCollectionCount ||
                collisionTriangles > limits.MaximumCollectionCount)
                return Fail(geometry, "mesh.output", "within configured limit",
                    Number(cornerCount) + "/" + Number(indexCount) + "/" +
                        Number(renderTriangles) + "/" +
                        Number(collisionTriangles),
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);

            var surfaces = new TribesInteriorMeshSurface[
                geometry.Surfaces.Count];
            for (int index = 0; index < surfaces.Length; index++)
            {
                TribesInteriorSurface source = geometry.Surfaces[index];
                bool renderable = !source.IsLink &&
                    source.MaterialIndex != NullMaterial;
                TribesInt2 dimensions = default(TribesInt2);
                if (renderable &&
                    !TryGetDimensions(source.MaterialIndex, materialDimensions,
                        limits, out dimensions))
                    return Fail(geometry, "materialDimensions",
                        "positive bounded dimensions for material " +
                            Number(source.MaterialIndex),
                        source.MaterialIndex < materialDimensions.Count
                            ? Number(materialDimensions[
                                source.MaterialIndex].X) + "x" +
                                Number(materialDimensions[
                                    source.MaterialIndex].Y)
                            : "missing",
                        out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);

                TribesInt2 size = geometry.MipScaledTextureSize(source);
                var vertices = new TribesFloat3[source.VertexCount];
                var textureCoordinates = renderable
                    ? new TribesFloat2[source.VertexCount]
                    : Array.Empty<TribesFloat2>();
                bool nonDegenerate = false;
                for (int vertex = 0; vertex < source.VertexCount; vertex++)
                {
                    TribesInteriorVertex reference = geometry.Vertices[
                        source.VertexIndex + vertex];
                    vertices[vertex] = geometry.Points[reference.PointIndex];
                    if (renderable)
                    {
                        TribesFloat2 native = geometry.TextureCoordinates[
                            reference.TextureIndex];
                        double u = (source.TextureOffset.X +
                            native.X * (double)size.X) / dimensions.X;
                        double v = (source.TextureOffset.Y +
                            native.Y * (double)size.Y) / dimensions.Y;
                        if (!Finite(u) || !Finite(v) ||
                            u < -float.MaxValue || u > float.MaxValue ||
                            v < -float.MaxValue || v > float.MaxValue)
                            return Fail(geometry, "surface.uv", "finite single",
                                "non-finite", out diagnostic);
                        textureCoordinates[vertex] = new TribesFloat2(
                            (float)u, (float)v);
                    }
                    if (vertex >= 2 && HasArea(
                            vertices[0], vertices[vertex - 1], vertices[vertex]))
                        nonDegenerate = true;
                }
                if (!nonDegenerate)
                    return Fail(geometry, "surface.vertices",
                        "non-degenerate polygon", Number(index),
                        out diagnostic);

                var indices = new int[(source.VertexCount - 2) * 3];
                for (int triangle = 0; triangle < source.VertexCount - 2;
                    triangle++)
                {
                    int output = triangle * 3;
                    indices[output] = 0;
                    indices[output + 1] = triangle + 1;
                    indices[output + 2] = triangle + 2;
                }
                TribesInteriorPlane plane = geometry.Planes[source.PlaneIndex];
                if (!HasLength(plane.Normal))
                    return Fail(geometry, "surface.plane",
                        "nonzero finite normal", Number(source.PlaneIndex),
                        out diagnostic);
                TribesFloat3 normal = source.PlaneFront
                    ? plane.Normal
                    : new TribesFloat3(
                        -plane.Normal.X, -plane.Normal.Y, -plane.Normal.Z);
                surfaces[index] = new TribesInteriorMeshSurface(
                    index, source.MaterialIndex, source.PlaneIndex,
                    renderable, collidable[index] && !source.IsLink,
                    source.IsLink, source.VisibleToOutside, normal,
                    vertices, textureCoordinates, indices);
            }

            mesh = new TribesInteriorMesh(
                surfaces, (int)renderTriangles, (int)collisionTriangles);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryGetDimensions(
            int materialIndex,
            IReadOnlyList<TribesInt2> dimensions,
            TribesReadLimits limits,
            out TribesInt2 value)
        {
            value = default(TribesInt2);
            if (materialIndex < 0 || materialIndex >= dimensions.Count)
                return false;
            value = dimensions[materialIndex];
            return value.X > 0 && value.Y > 0 &&
                value.X <= limits.MaximumCollectionCount &&
                value.Y <= limits.MaximumCollectionCount;
        }

        private static bool HasArea(
            TribesFloat3 first, TribesFloat3 second, TribesFloat3 third)
        {
            double ax = second.X - first.X;
            double ay = second.Y - first.Y;
            double az = second.Z - first.Z;
            double bx = third.X - first.X;
            double by = third.Y - first.Y;
            double bz = third.Z - first.Z;
            double x = ay * bz - az * by;
            double y = az * bx - ax * bz;
            double z = ax * by - ay * bx;
            return x * x + y * y + z * z > 0;
        }

        private static bool HasLength(TribesFloat3 value) =>
            (double)value.X * value.X + (double)value.Y * value.Y +
                (double)value.Z * value.Z > 0;

        private static bool Finite(double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value);

        private static bool Fail(
            TribesInteriorGeometry geometry,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, geometry == null ? string.Empty : geometry.LogicalPath,
                0, field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }
}
