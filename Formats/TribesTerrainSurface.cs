using System;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesFloat2
    {
        public TribesFloat2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }
    }

    public enum TribesTerrainCorner
    {
        LowerLeft = 0,
        LowerRight = 1,
        UpperRight = 2,
        UpperLeft = 3,
    }

    public static class TribesTerrainSurface
    {
        private static readonly TribesFloat2[][] TextureCoordinates =
            BuildTextureCoordinates();

        public static bool TrySampleHeight(
            TribesTerrainBlock block,
            int scale,
            float x,
            float y,
            bool ignoreEmpty,
            out float height,
            out TribesTerrainMaterial material)
        {
            height = 0;
            material = default(TribesTerrainMaterial);
            if (block == null || scale < 0 || scale > 30 ||
                !Finite(x) || !Finite(y) || x < 0 || y < 0 ||
                x > int.MaxValue || y > int.MaxValue)
                return false;
            long cellWidth = 1L << scale;
            if (x >= block.Size.X * (double)cellWidth ||
                y >= block.Size.Y * (double)cellWidth)
                return false;

            int squareX = ((int)x) >> scale;
            int squareY = ((int)y) >> scale;
            material = block.MaterialAt(squareX, squareY);
            if (!ignoreEmpty && material.EmptyLevel != 0)
                return false;

            float width = cellWidth;
            float localX = x - squareX * width;
            float localY = y - squareY * width;
            float ll = block.HeightAt(squareX, squareY);
            float lr = block.HeightAt(squareX + 1, squareY);
            float ul = block.HeightAt(squareX, squareY + 1);
            float ur = block.HeightAt(squareX + 1, squareY + 1);

            if (TribesTerrainBlock.SplitAt(squareX, squareY) ==
                TribesTerrainSplit.Diagonal45)
            {
                height = localX <= localY
                    ? ul + ((ur - ul) * localX +
                        (ll - ul) * (width - localY)) / width
                    : lr + ((ll - lr) * (width - localX) +
                        (ur - lr) * localY) / width;
            }
            else
            {
                height = width - localX > localY
                    ? ll + ((lr - ll) * localX +
                        (ul - ll) * localY) / width
                    : ur + ((ul - ur) * (width - localX) +
                        (lr - ur) * (width - localY)) / width;
            }
            return Finite(height);
        }

        public static TribesTerrainCorner[] TriangleCorners(int x, int y)
        {
            return TribesTerrainBlock.SplitAt(x, y) ==
                TribesTerrainSplit.Diagonal45
                ? new[]
                {
                    TribesTerrainCorner.LowerLeft,
                    TribesTerrainCorner.UpperRight,
                    TribesTerrainCorner.LowerRight,
                    TribesTerrainCorner.LowerLeft,
                    TribesTerrainCorner.UpperLeft,
                    TribesTerrainCorner.UpperRight,
                }
                : new[]
                {
                    TribesTerrainCorner.LowerLeft,
                    TribesTerrainCorner.UpperLeft,
                    TribesTerrainCorner.LowerRight,
                    TribesTerrainCorner.LowerRight,
                    TribesTerrainCorner.UpperLeft,
                    TribesTerrainCorner.UpperRight,
                };
        }

        public static TribesFloat2 TextureCoordinate(
            int orientation, int pointIndex)
        {
            if (orientation < 0 || orientation >= TextureCoordinates.Length)
                throw new ArgumentOutOfRangeException(nameof(orientation));
            if (pointIndex < 0 || pointIndex >= 9)
                throw new ArgumentOutOfRangeException(nameof(pointIndex));
            return TextureCoordinates[orientation][pointIndex];
        }

        private static TribesFloat2[][] BuildTextureCoordinates()
        {
            var plain = new[]
            {
                new TribesFloat2(0f, 1f),
                new TribesFloat2(0f, 0.5f),
                new TribesFloat2(0f, 0f),
                new TribesFloat2(0.5f, 0f),
                new TribesFloat2(1f, 0f),
                new TribesFloat2(1f, 0.5f),
                new TribesFloat2(1f, 1f),
                new TribesFloat2(0.5f, 1f),
                new TribesFloat2(0.5f, 0.5f),
            };
            var result = new TribesFloat2[8][];
            result[0] = plain;
            for (int orientation = 1; orientation < result.Length;
                orientation++)
            {
                var coordinates = (TribesFloat2[])plain.Clone();
                if ((orientation & 2) != 0)
                {
                    Swap(coordinates, 0, 6);
                    Swap(coordinates, 1, 5);
                    Swap(coordinates, 2, 4);
                }
                if ((orientation & 4) != 0)
                {
                    Swap(coordinates, 0, 2);
                    Swap(coordinates, 3, 7);
                    Swap(coordinates, 4, 6);
                }
                if ((orientation & 1) != 0)
                {
                    Swap(coordinates, 2, 4);
                    Swap(coordinates, 2, 6);
                    Swap(coordinates, 2, 0);
                    Swap(coordinates, 7, 1);
                    Swap(coordinates, 7, 3);
                    Swap(coordinates, 7, 5);
                }
                result[orientation] = coordinates;
            }
            return result;
        }

        private static void Swap(
            TribesFloat2[] coordinates, int first, int second)
        {
            TribesFloat2 value = coordinates[first];
            coordinates[first] = coordinates[second];
            coordinates[second] = value;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
