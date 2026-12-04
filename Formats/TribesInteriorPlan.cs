using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorPlan
    {
        internal TribesInteriorPlan(
            TribesInteriorManifest manifest,
            TribesInteriorLodSelection selection,
            TribesInteriorMaterialBinding materials,
            TribesPalette[] palettes,
            TribesInteriorMesh renderMesh,
            TribesInteriorMesh collisionMesh,
            TribesInteriorGeometry collisionGeometry)
        {
            Manifest = manifest;
            Selection = selection;
            Materials = materials;
            Palettes = new ReadOnlyCollection<TribesPalette>(
                (TribesPalette[])palettes.Clone());
            RenderMesh = renderMesh;
            CollisionMesh = collisionMesh;
            CollisionGeometry = collisionGeometry;
        }

        public TribesInteriorManifest Manifest { get; }
        public TribesInteriorLodSelection Selection { get; }
        public TribesInteriorMaterialBinding Materials { get; }
        public IReadOnlyList<TribesPalette> Palettes { get; }
        public TribesInteriorMesh RenderMesh { get; }
        public TribesInteriorMesh CollisionMesh { get; }
        public TribesInteriorGeometry CollisionGeometry { get; }
    }

    public static class TribesInteriorPlanBuilder
    {
        public static bool TryBuild(
            ITribesResourceSource source,
            string interiorPath,
            string palettePath,
            int stateIndex,
            uint projectedPixels,
            int materialDetailIndex,
            bool includeCollision,
            out TribesInteriorPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            plan = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || stateIndex < 0 || materialDetailIndex < 0)
                return Fail(interiorPath, "interiorPlan",
                    "resource source and nonnegative indices", "invalid",
                    out diagnostic);
            if (!TribesResourcePath.TryCanonicalize(
                    interiorPath, out string canonicalInterior,
                    out diagnostic))
                return false;
            if (!canonicalInterior.EndsWith(".dis", StringComparison.Ordinal))
                return Fail(canonicalInterior, "interiorPath",
                    "canonical .dis resource", canonicalInterior,
                    out diagnostic);

            TribesInteriorManifest manifest;
            if (!TryReadManifest(
                    source, canonicalInterior, limits,
                    out manifest, out diagnostic))
            {
                // 1.11 InteriorShape load (0x47ec6c): a missing mission-lit name <base>.<digits>.dis
                // (0x47eaac) falls back to the unlit <base>.dis (0x47eb04). Missions whose lit copies
                // were never packed (Close_Combat's empty .vol) still show their buildings.
                if (diagnostic.Code != TribesDiagnosticCode.ResourceMissing ||
                    diagnostic.LogicalPath != canonicalInterior ||
                    !TryUnlitInteriorPath(canonicalInterior, out string unlit) ||
                    !TryReadManifest(source, unlit, limits, out manifest, out diagnostic))
                    return false;
            }
            if (!TribesInteriorLodSelector.TrySelect(
                    manifest, stateIndex, projectedPixels,
                    out TribesInteriorLodSelection selection,
                    out diagnostic) ||
                !TribesInteriorMaterialBinder.TryBind(
                    source, manifest.MaterialListPath, materialDetailIndex,
                    out TribesInteriorMaterialBinding materials,
                    out diagnostic, limits))
                return false;

            if (!TryReadMesh(
                    source, selection.Lod.GeometryPath,
                    materials.Dimensions, limits,
                    out TribesInteriorMesh renderMesh,
                    out TribesInteriorGeometry renderGeometry,
                    out diagnostic))
                return false;

            TribesInteriorMesh collisionMesh = null;
            TribesInteriorGeometry collisionGeometry = null;
            if (includeCollision)
            {
                TribesInteriorState state = manifest.States[stateIndex];
                string collisionPath =
                    manifest.Lods[state.LodIndex].GeometryPath;
                if (string.Equals(
                        collisionPath,
                        selection.Lod.GeometryPath,
                        StringComparison.Ordinal))
                {
                    collisionMesh = renderMesh;
                    collisionGeometry = renderGeometry;
                }
                else if (!TryReadMesh(
                        source, collisionPath,
                        materials.Dimensions, limits,
                        out collisionMesh, out collisionGeometry, out diagnostic))
                    return false;
            }

            if (!TryReadPalettes(
                    source, palettePath, limits,
                    out TribesPalette[] palettes, out diagnostic))
                return false;
            plan = new TribesInteriorPlan(
                manifest, selection, materials, palettes,
                renderMesh, collisionMesh, collisionGeometry);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        // Select an exact authored index; repeated pixel thresholds must not
        // prevent preparing a level. Reuse the frozen material/palette binding
        // and the independent highest-detail collision plan.
        public static bool TryBuildRenderLod(
            ITribesResourceSource source, TribesInteriorPlan basis, int localLodIndex,
            out TribesInteriorPlan plan, out TribesDiagnostic diagnostic)
        {
            plan = null;
            if (source == null || basis == null || localLodIndex < 0 ||
                localLodIndex >= basis.Selection.State.LodCount)
                return Fail(basis?.Manifest.LogicalPath, "renderLod",
                    "index within selected state", localLodIndex.ToString(), out diagnostic);
            if (localLodIndex == basis.Selection.LocalLodIndex)
            {
                plan = basis;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            var manifest = basis.Manifest;
            int index = basis.Selection.State.LodIndex + localLodIndex;
            var lod = manifest.Lods[index];
            var lighting = new string[manifest.LightStateNames.Count];
            for (int i = 0; i < lighting.Length; i++)
                lighting[i] = manifest.LightingPaths[lod.LightStateIndex + i];
            var selection = new TribesInteriorLodSelection(
                basis.Selection.StateIndex, localLodIndex, index,
                basis.Selection.State, lod, lighting);
            if (!TryReadMesh(source, lod.GeometryPath, basis.Materials.Dimensions,
                    TribesReadLimits.Default, out var mesh, out _, out diagnostic))
                return false;
            var palettes = new TribesPalette[basis.Palettes.Count];
            for (int i = 0; i < palettes.Length; i++) palettes[i] = basis.Palettes[i];
            plan = new TribesInteriorPlan(manifest, selection, basis.Materials,
                palettes, mesh, basis.CollisionMesh, basis.CollisionGeometry);
            return true;
        }

        private static bool TryReadManifest(
            ITribesResourceSource source,
            string path,
            TribesReadLimits limits,
            out TribesInteriorManifest manifest,
            out TribesDiagnostic diagnostic)
        {
            manifest = null;
            if (!source.TryRead(
                    path, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            using (var stream = new MemoryStream(resource.ToArray(), false))
                return TribesInteriorManifestDecoder.TryRead(
                    stream, resource.LogicalPath,
                    out manifest, out diagnostic, limits);
        }

        private static bool TryReadMesh(
            ITribesResourceSource source,
            string path,
            IReadOnlyList<TribesInt2> dimensions,
            TribesReadLimits limits,
            out TribesInteriorMesh mesh,
            out TribesInteriorGeometry geometry,
            out TribesDiagnostic diagnostic)
        {
            mesh = null;
            geometry = null;
            if (!source.TryRead(
                    path, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            using (var stream = new MemoryStream(resource.ToArray(), false))
                if (!TribesInteriorGeometryDecoder.TryRead(
                        stream, resource.LogicalPath,
                        out geometry, out diagnostic, limits))
                    return false;
            return TribesInteriorMeshBuilder.TryBuild(
                geometry, dimensions, out mesh, out diagnostic, limits);
        }

        internal static bool TryReadPalettes(
            ITribesResourceSource source,
            string path,
            TribesReadLimits limits,
            out TribesPalette[] palettes,
            out TribesDiagnostic diagnostic)
        {
            palettes = Array.Empty<TribesPalette>();
            if (string.IsNullOrEmpty(path))
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (!TribesResourcePath.TryCanonicalize(
                    path, out string canonical, out diagnostic))
                return false;
            if (!source.TryRead(
                    canonical, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            TribesPaletteSet set;
            using (var stream = new MemoryStream(resource.ToArray(), false))
                if (!TribesResourceDecoders.TryReadPl98(
                        stream, resource.LogicalPath,
                        out set, out diagnostic, limits))
                    return false;
            palettes = new TribesPalette[set.Palettes.Count];
            for (int index = 0; index < palettes.Length; index++)
                palettes[index] = set.Palettes[index];
            return true;
        }

        /// <summary>1.11's mission-lit test and rewrite: "phoenixtower.0.dis" -> "phoenixtower.dis".
        /// The part between the last two dots must be digits (empty counts, as in the exe).</summary>
        internal static bool TryUnlitInteriorPath(string path, out string unlit)
        {
            unlit = null;
            int last = path.LastIndexOf('.');
            int previous = last > 0 ? path.LastIndexOf('.', last - 1) : -1;
            if (previous < 0) return false;
            for (int i = previous + 1; i < last; i++)
                if (path[i] < '0' || path[i] > '9') return false;
            unlit = path.Substring(0, previous) + ".dis";
            return true;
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
