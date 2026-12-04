using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public enum TribesTerrainChunkPurpose
    {
        Render = 0,
        Collision = 1,
    }

    public struct TribesTerrainLodEdges
    {
        public TribesTerrainLodEdges(int left, int right, int bottom, int top)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
        }
        public int Left { get; }
        public int Right { get; }
        public int Bottom { get; }
        public int Top { get; }
    }

    public sealed class TribesTerrainChunk
    {
        internal TribesTerrainChunk(
            int cellX, int cellY, int blockId, int lod,
            int squareX, int squareY, int squareWidth, int squareHeight,
            long fileX, long fileY, TribesFloat3[] vertices,
            TribesFloat3[] normals, TribesFloat2[] textureCoordinates, int[] indices,
            byte[] materialIndices, byte[] materialFlags)
        {
            CellX = cellX;
            CellY = cellY;
            BlockId = blockId;
            Lod = lod;
            SquareX = squareX;
            SquareY = squareY;
            SquareWidth = squareWidth;
            SquareHeight = squareHeight;
            FileX = fileX;
            FileY = fileY;
            Vertices = ReadOnly(vertices);
            Normals = ReadOnly(normals);
            TextureCoordinates = ReadOnly(textureCoordinates);
            Indices = ReadOnly(indices);
            MaterialIndices = ReadOnly(materialIndices);
            MaterialFlags = ReadOnly(materialFlags);
        }

        public int CellX { get; }
        public int CellY { get; }
        public int BlockId { get; }
        public int Lod { get; }
        public int SquareX { get; }
        public int SquareY { get; }
        public int SquareWidth { get; }
        public int SquareHeight { get; }
        public long FileX { get; }
        public long FileY { get; }
        public IReadOnlyList<TribesFloat3> Vertices { get; }
        public IReadOnlyList<TribesFloat3> Normals { get; }
        public IReadOnlyList<TribesFloat2> TextureCoordinates { get; }
        public IReadOnlyList<int> Indices { get; }
        public IReadOnlyList<byte> MaterialIndices { get; }
        public IReadOnlyList<byte> MaterialFlags { get; }

        private static IReadOnlyList<T> ReadOnly<T>(T[] values) =>
            new ReadOnlyCollection<T>((T[])values.Clone());
    }

    public struct TribesTerrainLodChunk
    {
        internal TribesTerrainLodChunk(
            int cellX, int cellY, int chunkX, int chunkY, int lod,
            TribesTerrainLodEdges edges)
        {
            CellX = cellX;
            CellY = cellY;
            ChunkX = chunkX;
            ChunkY = chunkY;
            Lod = lod;
            Edges = edges;
        }

        public int CellX { get; }
        public int CellY { get; }
        public int ChunkX { get; }
        public int ChunkY { get; }
        public int Lod { get; }
        public TribesTerrainLodEdges Edges { get; }
    }

    public sealed class TribesTerrainLodSelection
    {
        private readonly TribesTerrainLodChunk[] _chunks;

        internal TribesTerrainLodSelection(
            int width, int height, TribesTerrainLodChunk[] chunks)
        {
            Width = width;
            Height = height;
            _chunks = (TribesTerrainLodChunk[])chunks.Clone();
            Chunks = new ReadOnlyCollection<TribesTerrainLodChunk>(_chunks);
        }

        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<TribesTerrainLodChunk> Chunks { get; }

        public TribesTerrainLodChunk ChunkAt(int x, int y)
        {
            if (x < 0 || x >= Width)
                throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= Height)
                throw new ArgumentOutOfRangeException(nameof(y));
            return _chunks[y * Width + x];
        }
    }

    public static class TribesTerrainLodSelector
    {
        public static bool TrySelect(
            TribesTerrainLayout layout,
            int chunkSquares,
            float observerFileX,
            float observerFileY,
            float distancePerLod,
            out TribesTerrainLodSelection selection,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            selection = null;
            limits = limits ?? TribesReadLimits.Default;
            if (layout == null || chunkSquares <= 0 ||
                chunkSquares > TribesTerrainChunkBuilder.MaximumChunkSquares ||
                (chunkSquares & (chunkSquares - 1)) != 0 ||
                !Finite(observerFileX) || !Finite(observerFileY) ||
                !Finite(distancePerLod) || distancePerLod <= 0)
                return Fail(layout, "lodSelection", "bounded finite request",
                    "invalid", out diagnostic);

            int blockSquares = 1 << (layout.Index.DetailCount - 1);
            int chunksPerCell = checked(
                (blockSquares + chunkSquares - 1) / chunkSquares);
            long widthValue = (long)layout.Index.Size.X * chunksPerCell;
            long heightValue = (long)layout.Index.Size.Y * chunksPerCell;
            if (widthValue > int.MaxValue || heightValue > int.MaxValue)
                return Fail(layout, "lodSelection.count",
                    "addressable dimensions", "overflow",
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            long count = widthValue * heightValue;
            if (count > limits.MaximumCollectionCount || count > int.MaxValue)
                return Fail(layout, "lodSelection.count",
                    "within configured limit", count.ToString(),
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            int width = (int)widthValue;
            int height = (int)heightValue;

            int maximumLod = Math.Min(
                layout.Index.DetailCount - 1, Log2(chunkSquares));
            int[] lods = new int[(int)count];
            long unit = 1L << layout.Index.Scale;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int cellX = x / chunksPerCell;
                    int cellY = y / chunksPerCell;
                    int chunkX = x % chunksPerCell;
                    int chunkY = y % chunksPerCell;
                    TribesTerrainCell cell = layout.CellAt(cellX, cellY);
                    int squareX = checked(chunkX * chunkSquares);
                    int squareY = checked(chunkY * chunkSquares);
                    int squareWidth = Math.Min(
                        chunkSquares, blockSquares - squareX);
                    int squareHeight = Math.Min(
                        chunkSquares, blockSquares - squareY);
                    long minimumX = checked(cell.FileX + squareX * unit);
                    long minimumY = checked(cell.FileY + squareY * unit);
                    long maximumX = checked(minimumX + squareWidth * unit);
                    long maximumY = checked(minimumY + squareHeight * unit);
                    double dx = AxisDistance(
                        observerFileX, minimumX, maximumX);
                    double dy = AxisDistance(
                        observerFileY, minimumY, maximumY);
                    double squaredDistance = dx * dx + dy * dy;
                    int lod = 0;
                    while (lod < maximumLod)
                    {
                        double threshold = (lod + 1) * (double)distancePerLod;
                        if (squaredDistance < threshold * threshold)
                            break;
                        lod++;
                    }
                    lods[y * width + x] = lod;
                }
            }

            Balance(lods, width, height);
            var chunks = new TribesTerrainLodChunk[lods.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    int lod = lods[index];
                    chunks[index] = new TribesTerrainLodChunk(
                        x / chunksPerCell, y / chunksPerCell,
                        x % chunksPerCell, y % chunksPerCell, lod,
                        new TribesTerrainLodEdges(
                            x > 0 ? lods[index - 1] : lod,
                            x + 1 < width ? lods[index + 1] : lod,
                            y > 0 ? lods[index - width] : lod,
                            y + 1 < height ? lods[index + width] : lod));
                }
            }

            selection = new TribesTerrainLodSelection(width, height, chunks);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static void Balance(int[] lods, int width, int height)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (x > 0)
                        lods[index] = Math.Min(lods[index], lods[index - 1] + 1);
                    if (y > 0)
                        lods[index] = Math.Min(lods[index], lods[index - width] + 1);
                }
            }
            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = width - 1; x >= 0; x--)
                {
                    int index = y * width + x;
                    if (x + 1 < width)
                        lods[index] = Math.Min(lods[index], lods[index + 1] + 1);
                    if (y + 1 < height)
                        lods[index] = Math.Min(lods[index], lods[index + width] + 1);
                }
            }
        }

        private static int Log2(int value)
        {
            int result = 0;
            while ((value >>= 1) != 0)
                result++;
            return result;
        }

        private static double AxisDistance(double value, long minimum, long maximum)
        {
            if (value < minimum) return minimum - value;
            if (value > maximum) return value - maximum;
            return 0;
        }

        private static bool Fail(
            TribesTerrainLayout layout, string field, string expected,
            string actual, out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, layout == null ? string.Empty : layout.Index.LogicalPath,
                0, field, expected, actual);
            return false;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public static class TribesTerrainChunkBuilder
    {
        public const int DefaultChunkSquares = 32;
        public const int MaximumChunkSquares = 64;

        public static bool TryBuild(
            TribesTerrainLayout layout,
            int cellX,
            int cellY,
            int lod,
            int chunkX,
            int chunkY,
            int chunkSquares,
            TribesTerrainChunkPurpose purpose,
            out TribesTerrainChunk chunk,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            return TryBuild(layout, cellX, cellY, lod, chunkX, chunkY,
                chunkSquares, purpose,
                new TribesTerrainLodEdges(lod, lod, lod, lod),
                out chunk, out diagnostic, limits);
        }

        public static bool TryBuild(
            TribesTerrainLayout layout, int cellX, int cellY, int lod,
            int chunkX, int chunkY, int chunkSquares,
            TribesTerrainChunkPurpose purpose, TribesTerrainLodEdges edges,
            out TribesTerrainChunk chunk, out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            chunk = null;
            limits = limits ?? TribesReadLimits.Default;
            if (layout == null || cellX < 0 || cellY < 0 ||
                cellX >= (layout == null ? 0 : layout.Index.Size.X) ||
                cellY >= (layout == null ? 0 : layout.Index.Size.Y) ||
                lod < 0 || lod >= (layout == null ? 0 : layout.Index.DetailCount) ||
                chunkX < 0 || chunkY < 0 || chunkSquares <= 0 ||
                chunkSquares > MaximumChunkSquares ||
                (chunkSquares & (chunkSquares - 1)) != 0 ||
                chunkX > int.MaxValue / chunkSquares ||
                chunkY > int.MaxValue / chunkSquares ||
                !Enum.IsDefined(typeof(TribesTerrainChunkPurpose), purpose))
                return Fail(layout, "chunk", "bounded aligned chunk request",
                    "invalid", out diagnostic);

            int step = 1 << lod;
            int maximumLod = layout.Index.DetailCount - 1;
            if (edges.Left < 0 || edges.Left > maximumLod ||
                edges.Right < 0 || edges.Right > maximumLod ||
                edges.Bottom < 0 || edges.Bottom > maximumLod ||
                edges.Top < 0 || edges.Top > maximumLod ||
                edges.Left > lod + 1 || edges.Right > lod + 1 ||
                edges.Bottom > lod + 1 || edges.Top > lod + 1)
                return Fail(layout, "lodEdges", "valid terrain LODs", "invalid",
                    out diagnostic);
            if (chunkSquares < step)
                return Fail(layout, "chunkSquares", "at least LOD step",
                    chunkSquares.ToString(), out diagnostic);
            TribesTerrainCell cell = layout.CellAt(cellX, cellY);
            int startX = checked(chunkX * chunkSquares);
            int startY = checked(chunkY * chunkSquares);
            if (startX >= cell.Block.Size.X || startY >= cell.Block.Size.Y)
                return Fail(layout, "chunkPosition", "inside block", "outside",
                    out diagnostic);
            int width = Math.Min(chunkSquares, cell.Block.Size.X - startX);
            int height = Math.Min(chunkSquares, cell.Block.Size.Y - startY);
            if ((startX % step) != 0 || (startY % step) != 0 ||
                (width % step) != 0 || (height % step) != 0)
                return Fail(layout, "chunkAlignment", "aligned to LOD step",
                    "misaligned", out diagnostic);

            int squares = checked((width / step) * (height / step));
            long vertexLimit = checked((long)squares * 4);
            long indexLimit = checked((long)squares * 6);
            if (vertexLimit > limits.MaximumCollectionCount ||
                indexLimit > limits.MaximumCollectionCount)
                return Fail(layout, "chunkCounts", "within configured limit",
                    vertexLimit + "/" + indexLimit, out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);

            var vertices = new List<TribesFloat3>((int)vertexLimit);
            var uvs = new List<TribesFloat2>((int)vertexLimit);
            var normals = new List<TribesFloat3>((int)vertexLimit);
            var indices = new List<int>((int)indexLimit);
            var materialIndices = new List<byte>(squares * 2);
            var materialFlags = new List<byte>(squares * 2);
            float unit = 1 << layout.Index.Scale;
            for (int y = startY; y < startY + height; y += step)
            {
                for (int x = startX; x < startX + width; x += step)
                {
                    TribesTerrainMaterial material = cell.Block.MaterialAt(x, y);
                    bool empty = purpose == TribesTerrainChunkPurpose.Collision
                        ? material.EmptyLevel != 0
                        : lod < material.EmptyLevel;
                    if (empty)
                        continue;
                    int first = vertices.Count;
                    float localX = (x - startX) * unit;
                    float localY = (y - startY) * unit;
                    float side = step * unit;
                    vertices.Add(new TribesFloat3(localX, localY,
                        Height(cell.Block, x, y, startX, startY,
                            width, height, lod, edges)));
                    normals.Add(Normal(cell.Block, x, y, step, unit));
                    vertices.Add(new TribesFloat3(localX + side, localY,
                        Height(cell.Block, x + step, y, startX, startY,
                            width, height, lod, edges)));
                    normals.Add(Normal(cell.Block, x + step, y, step, unit));
                    vertices.Add(new TribesFloat3(localX + side, localY + side,
                        Height(cell.Block, x + step, y + step, startX, startY,
                            width, height, lod, edges)));
                    normals.Add(Normal(
                        cell.Block, x + step, y + step, step, unit));
                    vertices.Add(new TribesFloat3(localX, localY + side,
                        Height(cell.Block, x, y + step, startX, startY,
                            width, height, lod, edges)));
                    normals.Add(Normal(cell.Block, x, y + step, step, unit));
                    AddUvs(uvs, material.Orientation);
                    if (TribesTerrainBlock.SplitAt(x / step, y / step) ==
                        TribesTerrainSplit.Diagonal45)
                        Add(indices, first, 0, 2, 1, 0, 3, 2);
                    else
                        Add(indices, first, 0, 3, 1, 1, 3, 2);
                    materialIndices.Add(material.Index);
                    materialIndices.Add(material.Index);
                    materialFlags.Add(material.Flags);
                    materialFlags.Add(material.Flags);
                }
            }

            long fileX = checked(cell.FileX + (long)startX * (1L << layout.Index.Scale));
            long fileY = checked(cell.FileY + (long)startY * (1L << layout.Index.Scale));
            chunk = new TribesTerrainChunk(
                cellX, cellY, cell.BlockId, lod, startX, startY, width, height,
                fileX, fileY, vertices.ToArray(), normals.ToArray(),
                uvs.ToArray(), indices.ToArray(),
                materialIndices.ToArray(), materialFlags.ToArray());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static float Height(
            TribesTerrainBlock block, int x, int y,
            int startX, int startY, int width, int height, int lod,
            TribesTerrainLodEdges edges)
        {
            int coarse = lod;
            int coordinate = 0;
            bool alongY = false;
            if (x == startX && edges.Left > coarse)
            { coarse = edges.Left; coordinate = y; alongY = true; }
            if (x == startX + width && edges.Right > coarse)
            { coarse = edges.Right; coordinate = y; alongY = true; }
            if (y == startY && edges.Bottom > coarse)
            { coarse = edges.Bottom; coordinate = x; alongY = false; }
            if (y == startY + height && edges.Top > coarse)
            { coarse = edges.Top; coordinate = x; alongY = false; }
            if (coarse == lod)
                return block.HeightAt(x, y);
            int stride = 1 << coarse;
            int lower = (coordinate / stride) * stride;
            int upper = Math.Min(lower + stride,
                alongY ? block.Size.Y : block.Size.X);
            if (upper == lower)
                return block.HeightAt(x, y);
            float first = alongY
                ? block.HeightAt(x, lower) : block.HeightAt(lower, y);
            float second = alongY
                ? block.HeightAt(x, upper) : block.HeightAt(upper, y);
            return first + (second - first) *
                ((coordinate - lower) / (float)(upper - lower));
        }

        private static TribesFloat3 Normal(
            TribesTerrainBlock block, int x, int y, int step, float unit)
        {
            float center = block.HeightAt(x, y);
            float nx = (x >= step ? block.HeightAt(x - step, y) : center) -
                (x + step <= block.Size.X
                    ? block.HeightAt(x + step, y) : center);
            float ny = (y >= step ? block.HeightAt(x, y - step) : center) -
                (y + step <= block.Size.Y
                    ? block.HeightAt(x, y + step) : center);
            float nz = 2f * step * unit;
            float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            return new TribesFloat3(nx / length, ny / length, nz / length);
        }

        private static void AddUvs(List<TribesFloat2> values, int orientation)
        {
            values.Add(TribesTerrainSurface.TextureCoordinate(orientation, 0));
            values.Add(TribesTerrainSurface.TextureCoordinate(orientation, 6));
            values.Add(TribesTerrainSurface.TextureCoordinate(orientation, 4));
            values.Add(TribesTerrainSurface.TextureCoordinate(orientation, 2));
        }

        private static void Add(
            List<int> values, int first,
            int a, int b, int c, int d, int e, int f)
        {
            values.Add(first + a); values.Add(first + b); values.Add(first + c);
            values.Add(first + d); values.Add(first + e); values.Add(first + f);
        }

        private static bool Fail(
            TribesTerrainLayout layout, string field, string expected,
            string actual, out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, layout == null ? string.Empty : layout.Index.LogicalPath,
                0, field, expected, actual);
            return false;
        }
    }
}
