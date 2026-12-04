using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesTerrainCell
    {
        internal TribesTerrainCell(
            int x, int y, int blockId, TribesTerrainBlock block,
            long fileX, long fileY)
        {
            X = x;
            Y = y;
            BlockId = blockId;
            Block = block;
            FileX = fileX;
            FileY = fileY;
        }

        public int X { get; }
        public int Y { get; }
        public int BlockId { get; }
        public TribesTerrainBlock Block { get; }
        public long FileX { get; }
        public long FileY { get; }
    }

    public sealed class TribesTerrainLayout
    {
        private readonly TribesTerrainCell[] _cells;

        private TribesTerrainLayout(
            TribesTerrainIndex index,
            int groundShift,
            long blockWidth,
            TribesTerrainCell[] cells)
        {
            Index = index;
            GroundShift = groundShift;
            BlockWidth = blockWidth;
            _cells = (TribesTerrainCell[])cells.Clone();
            Cells = new ReadOnlyCollection<TribesTerrainCell>(_cells);
        }

        public TribesTerrainIndex Index { get; }
        public int GroundShift { get; }
        public long BlockWidth { get; }
        public IReadOnlyList<TribesTerrainCell> Cells { get; }

        public TribesTerrainCell CellAt(int x, int y)
        {
            if (x < 0 || x >= Index.Size.X)
                throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Index.Size.Y)
                throw new ArgumentOutOfRangeException(nameof(y));
            return _cells[y * Index.Size.X + x];
        }

        public bool TrySampleHeight(
            float fileX,
            float fileY,
            bool ignoreEmpty,
            out float height,
            out int blockId,
            out TribesTerrainMaterial material)
        {
            height = 0;
            blockId = 0;
            material = default(TribesTerrainMaterial);
            if (!Finite(fileX) || !Finite(fileY) ||
                fileX < 0 || fileY < 0 ||
                fileX > int.MaxValue || fileY > int.MaxValue)
                return false;
            int cellX = ((int)fileX) >> GroundShift;
            int cellY = ((int)fileY) >> GroundShift;
            if (cellX < 0 || cellX >= Index.Size.X ||
                cellY < 0 || cellY >= Index.Size.Y)
                return false;
            TribesTerrainCell cell = CellAt(cellX, cellY);
            blockId = cell.BlockId;
            return TribesTerrainSurface.TrySampleHeight(
                cell.Block, Index.Scale,
                fileX - cell.FileX, fileY - cell.FileY,
                ignoreEmpty, out height, out material);
        }

        public static bool TryCreate(
            TribesTerrainIndex index,
            IReadOnlyDictionary<int, TribesTerrainBlock> blocks,
            out TribesTerrainLayout layout,
            out TribesDiagnostic diagnostic)
        {
            layout = null;
            if (index == null || blocks == null)
            {
                diagnostic = Failure(
                    index, "layout", "non-null index and blocks", "null",
                    TribesDiagnosticCode.InvalidArgument);
                return false;
            }
            int blockSquares = 1 << (index.DetailCount - 1);
            int groundShift = index.DetailCount - 1 + index.Scale;
            long blockWidth = 1L << groundShift;
            var resolved = new Dictionary<int, TribesTerrainBlock>();
            foreach (TribesTerrainBlockReference reference in index.Blocks)
            {
                if (!blocks.TryGetValue(reference.BlockId,
                        out TribesTerrainBlock block) || block == null)
                {
                    diagnostic = Failure(
                        index, "block", "resolved referenced block",
                        Number(reference.BlockId),
                        TribesDiagnosticCode.ResourceMissing);
                    return false;
                }
                if (block.DetailCount != index.DetailCount ||
                    block.Size.X != blockSquares ||
                    block.Size.Y != blockSquares)
                {
                    diagnostic = Failure(
                        index, "block.layout",
                        "matching detail count and square dimensions",
                        Number(reference.BlockId),
                        TribesDiagnosticCode.CountOutOfRange);
                    return false;
                }
                resolved.Add(reference.BlockId, block);
            }
            if (blocks.Count != resolved.Count)
            {
                diagnostic = Failure(
                    index, "blocks", "exact referenced block set",
                    Number(blocks.Count),
                    TribesDiagnosticCode.DependencyCountLimitExceeded);
                return false;
            }

            var cells = new TribesTerrainCell[index.BlockMap.Count];
            for (int y = 0; y < index.Size.Y; y++)
            {
                for (int x = 0; x < index.Size.X; x++)
                {
                    int cellIndex = y * index.Size.X + x;
                    int blockId = index.BlockMap[cellIndex];
                    cells[cellIndex] = new TribesTerrainCell(
                        x, y, blockId, resolved[blockId],
                        checked(x * blockWidth), checked(y * blockWidth));
                }
            }
            // No seam check: stock maps such as CloakOfNight and TwinPeaksLT repeat one block whose
            // opposite edges differ, and the game loads them (a step shows at the repeat edge).
            layout = new TribesTerrainLayout(
                index, groundShift, blockWidth, cells);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static TribesDiagnostic Failure(
            TribesTerrainIndex index,
            string field,
            string expected,
            string actual,
            TribesDiagnosticCode code) =>
            new TribesDiagnostic(
                code, index == null ? string.Empty : index.LogicalPath,
                0, field, expected, actual);

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public readonly struct TribesCommandBackdropSegmentV1
    {
        public TribesCommandBackdropSegmentV1(
            TribesFloat2 start,
            TribesFloat2 end)
        {
            Start = start;
            End = end;
        }

        public TribesFloat2 Start { get; }
        public TribesFloat2 End { get; }
    }

    public sealed class TribesCommandBackdropInteriorV1
    {
        public TribesCommandBackdropInteriorV1(
            TribesInteriorMesh renderMesh,
            TribesFloat3 filePosition,
            TribesFloat3 fileEulerRadians)
        {
            RenderMesh = renderMesh ?? throw new ArgumentNullException(
                nameof(renderMesh));
            FilePosition = filePosition;
            FileEulerRadians = fileEulerRadians;
        }

        public TribesInteriorMesh RenderMesh { get; }
        public TribesFloat3 FilePosition { get; }
        public TribesFloat3 FileEulerRadians { get; }
    }

    public sealed class TribesCommandBackdropPlanV1
    {
        public const int MaximumTerrainSegments = 8192;
        // FreeForAll's complete projected stock geometry has 18,395 unique edges in Unity.
        public const int MaximumInteriorSegments = 32768;
        private const int TerrainGridCells = 64;
        private const int TerrainContourCount = 12;

        private TribesCommandBackdropPlanV1(
            TribesCommandBackdropSegmentV1[] terrainContours,
            TribesCommandBackdropSegmentV1[] interiorBoundaries)
        {
            TerrainContours = new ReadOnlyCollection<
                TribesCommandBackdropSegmentV1>(
                (TribesCommandBackdropSegmentV1[])terrainContours.Clone());
            InteriorBoundaries = new ReadOnlyCollection<
                TribesCommandBackdropSegmentV1>(
                (TribesCommandBackdropSegmentV1[])interiorBoundaries.Clone());
        }

        public IReadOnlyList<TribesCommandBackdropSegmentV1>
            TerrainContours { get; }
        public IReadOnlyList<TribesCommandBackdropSegmentV1>
            InteriorBoundaries { get; }

        public static bool TryBuild(
            TribesTerrainLayout terrain,
            TribesFloat3 terrainPosition,
            IReadOnlyList<TribesCommandBackdropInteriorV1> interiors,
            out TribesCommandBackdropPlanV1 plan,
            out TribesDiagnostic diagnostic)
        {
            plan = null;
            if (terrain == null || interiors == null || interiors.Count == 0 ||
                !Finite(terrainPosition))
                return Fail(
                    "commandBackdrop", "terrain and one or more interiors",
                    "missing", out diagnostic);

            var contours = new List<TribesCommandBackdropSegmentV1>();
            if (!TryBuildTerrainContours(
                    terrain, terrainPosition, contours, out diagnostic))
                return false;
            var boundaries = new List<TribesCommandBackdropSegmentV1>();
            var uniqueBoundaries = new HashSet<SegmentKey>();
            foreach (TribesCommandBackdropInteriorV1 interior in interiors)
            {
                if (interior?.RenderMesh == null ||
                    !Finite(interior.FilePosition) ||
                    !TribesMissionRotationBasisV1.TryCreate(
                        interior.FileEulerRadians,
                        out TribesMissionRotationBasisV1 rotation,
                        out diagnostic))
                    return false;
                foreach (TribesInteriorMeshSurface surface in
                         interior.RenderMesh.Surfaces)
                {
                    if (!surface.IsRenderable || surface.Vertices.Count < 3)
                        continue;
                    for (int index = 0; index < surface.Vertices.Count; index++)
                    {
                        TribesFloat2 start = TransformHorizontal(
                            surface.Vertices[index],
                            interior.FilePosition, rotation);
                        TribesFloat2 end = TransformHorizontal(
                            surface.Vertices[(index + 1) %
                                surface.Vertices.Count],
                            interior.FilePosition, rotation);
                        if (!Finite(start) || !Finite(end))
                            return Fail(
                                "commandBackdrop.interior", "finite projected boundary",
                                "invalid", out diagnostic);
                        if (Same(start, end))
                            continue;
                        var key = new SegmentKey(start, end);
                        if (!uniqueBoundaries.Add(key))
                            continue;
                        boundaries.Add(new TribesCommandBackdropSegmentV1(
                            start, end));
                        if (boundaries.Count > MaximumInteriorSegments)
                            return Fail(
                                "commandBackdrop.interiorCount",
                                "at most " + MaximumInteriorSegments,
                                boundaries.Count.ToString(
                                    CultureInfo.InvariantCulture),
                                out diagnostic);
                    }
                }
            }
            if (contours.Count == 0 || boundaries.Count == 0)
                return Fail(
                    "commandBackdrop.segments",
                    "terrain contours and interior boundaries",
                    contours.Count + "/" + boundaries.Count,
                    out diagnostic);

            plan = new TribesCommandBackdropPlanV1(
                contours.ToArray(), boundaries.ToArray());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryBuildTerrainContours(
            TribesTerrainLayout terrain,
            TribesFloat3 position,
            List<TribesCommandBackdropSegmentV1> output,
            out TribesDiagnostic diagnostic)
        {
            double width = terrain.Index.Size.X * (double)terrain.BlockWidth;
            double height = terrain.Index.Size.Y * (double)terrain.BlockWidth;
            if (!Finite(width) || !Finite(height) || width <= 1d || height <= 1d)
                return Fail(
                    "commandBackdrop.terrainBounds", "finite positive bounds",
                    width + "x" + height, out diagnostic);

            int cellsX = Math.Min(TerrainGridCells,
                Math.Max(1, terrain.Index.Size.X * 8));
            int cellsY = Math.Min(TerrainGridCells,
                Math.Max(1, terrain.Index.Size.Y * 8));
            var samples = new float[cellsX + 1, cellsY + 1];
            float minimum = float.PositiveInfinity;
            float maximum = float.NegativeInfinity;
            for (int y = 0; y <= cellsY; y++)
                for (int x = 0; x <= cellsX; x++)
                {
                    float fileX = (float)Math.Min(
                        width - .001d, width * x / cellsX);
                    float fileY = (float)Math.Min(
                        height - .001d, height * y / cellsY);
                    if (!terrain.TrySampleHeight(
                            fileX, fileY, ignoreEmpty: true,
                            out float sample, out _, out _))
                        return Fail(
                            "commandBackdrop.terrainSample",
                            "exact nonempty terrain height",
                            fileX + "," + fileY, out diagnostic);
                    samples[x, y] = sample;
                    minimum = Math.Min(minimum, sample);
                    maximum = Math.Max(maximum, sample);
                }
            if (!Finite(minimum) || !Finite(maximum) || maximum <= minimum)
                return Fail(
                    "commandBackdrop.terrainRange", "non-flat finite terrain",
                    minimum + ".." + maximum, out diagnostic);

            return TryBuildSampledTerrainContours(samples, position, width, height, minimum, maximum, output, out diagnostic);
        }

        internal static bool TryBuildSampledTerrainContours(float[,] samples, TribesFloat3 position,
            double width, double height, float minimum, float maximum,
            List<TribesCommandBackdropSegmentV1> output, out TribesDiagnostic diagnostic)
        {
            // Keep every terrain cell. Only overflowing maps reduce elevation detail, rebuilding the complete extent
            // instead of retaining a prefix of the map. At one level, 64*64 cells emit at most two segments each: 8192.
            for (int levels = TerrainContourCount; levels > 0; levels /= 2)
            {
                output.Clear();
                if (TryTraceContourLevels(samples, position, width, height, minimum, maximum, levels, output))
                {
                    diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                    return true;
                }
            }
            return Fail("commandBackdrop.terrainCount", "at most " + MaximumTerrainSegments,
                output.Count.ToString(CultureInfo.InvariantCulture), out diagnostic);
        }

        private static bool TryTraceContourLevels(float[,] samples, TribesFloat3 position,
            double width, double height, float minimum, float maximum, int levels,
            List<TribesCommandBackdropSegmentV1> output)
        {
            int cellsX = samples.GetLength(0) - 1, cellsY = samples.GetLength(1) - 1;
            for (int contour = 1; contour <= levels; contour++)
            {
                float level = MathfLerp(
                    minimum, maximum,
                    contour / (float)(levels + 1));
                for (int y = 0; y < cellsY; y++)
                    for (int x = 0; x < cellsX; x++)
                    {
                        var intersections = new TribesFloat2[4];
                        int count = 0;
                        float x0 = (float)(width * x / cellsX) + position.X;
                        float x1 = (float)(width * (x + 1) / cellsX) +
                            position.X;
                        float y0 = (float)(height * y / cellsY) + position.Y;
                        float y1 = (float)(height * (y + 1) / cellsY) +
                            position.Y;
                        AddIntersection(
                            new TribesFloat2(x0, y0), samples[x, y],
                            new TribesFloat2(x1, y0), samples[x + 1, y],
                            level, intersections, ref count);
                        AddIntersection(
                            new TribesFloat2(x1, y0), samples[x + 1, y],
                            new TribesFloat2(x1, y1), samples[x + 1, y + 1],
                            level, intersections, ref count);
                        AddIntersection(
                            new TribesFloat2(x1, y1), samples[x + 1, y + 1],
                            new TribesFloat2(x0, y1), samples[x, y + 1],
                            level, intersections, ref count);
                        AddIntersection(
                            new TribesFloat2(x0, y1), samples[x, y + 1],
                            new TribesFloat2(x0, y0), samples[x, y],
                            level, intersections, ref count);
                        for (int edge = 0; edge + 1 < count; edge += 2)
                        {
                            if (Same(intersections[edge],
                                    intersections[edge + 1]))
                                continue;
                            if (output.Count == MaximumTerrainSegments) return false;
                            output.Add(new TribesCommandBackdropSegmentV1(
                                intersections[edge],
                                intersections[edge + 1]));
                        }
                    }
            }
            return true;
        }

        private static void AddIntersection(
            TribesFloat2 start,
            float startHeight,
            TribesFloat2 end,
            float endHeight,
            float level,
            TribesFloat2[] intersections,
            ref int count)
        {
            bool startAbove = startHeight >= level;
            bool endAbove = endHeight >= level;
            if (startAbove == endAbove || count >= intersections.Length)
                return;
            float position = (level - startHeight) /
                (endHeight - startHeight);
            intersections[count++] = new TribesFloat2(
                start.X + (end.X - start.X) * position,
                start.Y + (end.Y - start.Y) * position);
        }

        private static TribesFloat2 TransformHorizontal(
            TribesFloat3 point,
            TribesFloat3 position,
            TribesMissionRotationBasisV1 rotation)
        {
            float unityX = rotation.UnityRight.X * point.X +
                rotation.UnityUp.X * point.Z +
                rotation.UnityForward.X * point.Y;
            float unityZ = rotation.UnityRight.Z * point.X +
                rotation.UnityUp.Z * point.Z +
                rotation.UnityForward.Z * point.Y;
            return new TribesFloat2(
                position.X + unityX, position.Y + unityZ);
        }

        private static float MathfLerp(float start, float end, float amount) =>
            start + (end - start) * amount;

        private static bool Same(TribesFloat2 left, TribesFloat2 right) =>
            left.X == right.X && left.Y == right.Y;

        private static bool Finite(TribesFloat2 value) =>
            Finite(value.X) && Finite(value.Y);

        private static bool Finite(TribesFloat3 value) =>
            Finite(value.X) && Finite(value.Y) && Finite(value.Z);

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool Finite(double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value);

        private static bool Fail(
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic)
        {
            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.InvalidArgument,
                field: field, expected: expected, actual: actual);
            return false;
        }

        private readonly struct SegmentKey : IEquatable<SegmentKey>
        {
            private readonly int _ax;
            private readonly int _ay;
            private readonly int _bx;
            private readonly int _by;

            internal SegmentKey(TribesFloat2 start, TribesFloat2 end)
            {
                int sx = BitConverter.SingleToInt32Bits(start.X);
                int sy = BitConverter.SingleToInt32Bits(start.Y);
                int ex = BitConverter.SingleToInt32Bits(end.X);
                int ey = BitConverter.SingleToInt32Bits(end.Y);
                bool reverse = sx > ex || sx == ex && sy > ey;
                _ax = reverse ? ex : sx;
                _ay = reverse ? ey : sy;
                _bx = reverse ? sx : ex;
                _by = reverse ? sy : ey;
            }

            public bool Equals(SegmentKey other) =>
                _ax == other._ax && _ay == other._ay &&
                _bx == other._bx && _by == other._by;

            public override bool Equals(object value) =>
                value is SegmentKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = _ax;
                    hash = hash * 397 ^ _ay;
                    hash = hash * 397 ^ _bx;
                    return hash * 397 ^ _by;
                }
            }
        }
    }
}
