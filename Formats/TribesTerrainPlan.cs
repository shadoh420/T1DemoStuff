using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesTerrainPlan
    {
        internal TribesTerrainPlan(
            TribesTerrainLayout layout,
            TribesTerrainLodSelection selection,
            int chunkSquares,
            TribesInteriorMaterialBinding materials,
            TribesPalette[] palettes)
        {
            Layout = layout;
            Selection = selection;
            ChunkSquares = chunkSquares;
            Materials = materials;
            Palettes = new ReadOnlyCollection<TribesPalette>(
                (TribesPalette[])palettes.Clone());
        }

        public TribesTerrainLayout Layout { get; }
        public TribesTerrainLodSelection Selection { get; }
        public int ChunkSquares { get; }
        public TribesInteriorMaterialBinding Materials { get; }
        public IReadOnlyList<TribesPalette> Palettes { get; }
    }

    public static class TribesTerrainPlanBuilder
    {
        public static bool TryBuild(
            ITribesResourceSource source,
            string terrainPath,
            string palettePath,
            int materialDetailIndex,
            int chunkSquares,
            float observerFileX,
            float observerFileY,
            float distancePerLod,
            out TribesTerrainPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            plan = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || materialDetailIndex < 0)
                return Fail(terrainPath, "terrainPlan",
                    "resource source and nonnegative material detail",
                    "invalid", out diagnostic);
            if (!TribesResourcePath.TryCanonicalize(
                    terrainPath, out string canonicalTerrain,
                    out diagnostic))
                return false;
            if (!canonicalTerrain.EndsWith(".dtf", StringComparison.Ordinal))
                return Fail(canonicalTerrain, "terrainPath",
                    "canonical .dtf resource", canonicalTerrain,
                    out diagnostic);
            if (!TryReadIndex(
                    source, canonicalTerrain, limits,
                    out TribesTerrainIndex index, out diagnostic))
                return false;
            if (!TribesInteriorMaterialBinder.TryBind(
                    source, index.MaterialListPath, materialDetailIndex,
                    out TribesInteriorMaterialBinding materials,
                    out diagnostic, limits) ||
                !TribesInteriorPlanBuilder.TryReadPalettes(
                    source, palettePath, limits,
                    out TribesPalette[] palettes, out diagnostic))
                return false;

            var blocks = new Dictionary<int, TribesTerrainBlock>();
            foreach (TribesTerrainBlockReference reference in index.Blocks)
            {
                if (!source.TryRead(
                        reference.LogicalPath,
                        out TribesSelectedResource resource,
                        out diagnostic))
                    return false;
                TribesTerrainBlock block;
                using (var stream = new MemoryStream(
                    resource.ToArray(), false))
                {
                    if (!TribesTerrainBlockDecoder.TryRead(
                            stream, resource.LogicalPath,
                            out block, out diagnostic, limits))
                        return false;
                }
                blocks.Add(reference.BlockId, block);
            }

            if (!TribesTerrainLayout.TryCreate(
                    index, blocks, out TribesTerrainLayout layout,
                    out diagnostic) ||
                !TribesTerrainLodSelector.TrySelect(
                    layout, chunkSquares, observerFileX, observerFileY,
                    distancePerLod,
                    out TribesTerrainLodSelection selection,
                    out diagnostic, limits))
                return false;

            plan = new TribesTerrainPlan(
                layout, selection, chunkSquares, materials, palettes);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadIndex(
            ITribesResourceSource source,
            string path,
            TribesReadLimits limits,
            out TribesTerrainIndex index,
            out TribesDiagnostic diagnostic)
        {
            index = null;
            if (!source.TryRead(
                    path, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            using (var stream = new MemoryStream(resource.ToArray(), false))
                return TribesTerrainIndexDecoder.TryRead(
                    stream, resource.LogicalPath,
                    out index, out diagnostic, limits);
        }

        private static bool Fail(
            string path,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic)
        {
            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.InvalidArgument,
                path ?? string.Empty, 0, field, expected, actual);
            return false;
        }
    }
}
