using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesShapePlan
    {
        internal TribesShapePlan(
            TribesShape shape, TribesShapeDetailPlan detail)
        {
            Shape = shape;
            Detail = detail;
        }

        public TribesShape Shape { get; }
        public TribesShapeDetailPlan Detail { get; }
    }

    public static class TribesShapePlanBuilder
    {
        public static TribesShapePlan CreateDetailPlan(TribesShape shape, int detailIndex)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            return new TribesShapePlan(shape, shape.BuildDetailPlan(detailIndex));
        }

        // Native always nodes are siblings of detail geometry, and retain full ancestry.
        // Pose queries need this hierarchy; geometry continues using a selected detail.
        public static TribesShapePlan CreateNodePosePlan(TribesShape shape, bool excludeShapeRoot = false)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            int first = excludeShapeRoot ? 1 : 0;
            var nodes = new int[shape.Nodes.Count - first];
            for (int index = 0; index < nodes.Length; index++) nodes[index] = index + first;
            return new TribesShapePlan(shape, new TribesShapeDetailPlan(
                0, first, nodes, Array.Empty<int>()));
        }

        public static bool TryBuild(
            ITribesResourceSource source,
            string shapePath,
            int detailIndex,
            out TribesShapePlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            plan = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || detailIndex < 0)
                return Fail(shapePath, "shapePlan",
                    "resource source and nonnegative detail index", "invalid",
                    out diagnostic);
            if (!TribesResourcePath.TryCanonicalize(
                    shapePath, out string canonicalShape, out diagnostic))
                return false;
            if (!canonicalShape.EndsWith(".dts", StringComparison.Ordinal))
                return Fail(canonicalShape, "shapePath",
                    "canonical .dts resource", canonicalShape,
                    out diagnostic);
            if (!source.TryRead(
                    canonicalShape, out TribesSelectedResource resource,
                    out diagnostic))
                return false;

            TribesShape shape;
            using (var stream = new MemoryStream(resource.ToArray(), false))
                if (!TribesShapeDecoder.TryRead(
                        stream, resource.LogicalPath,
                        out shape, out diagnostic, limits))
                    return false;
            if (detailIndex >= shape.Details.Count)
                return Fail(canonicalShape, "shapeDetailIndex",
                    "index within decoded details",
                    detailIndex.ToString(CultureInfo.InvariantCulture),
                    out diagnostic);

            plan = new TribesShapePlan(
                shape, shape.BuildDetailPlan(detailIndex));
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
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

    public sealed class TribesShapeRenderPlan
    {
        internal TribesShapeRenderPlan(
            TribesShapePlan shape,
            TribesShapeStaticMesh geometry,
            int collisionDetailIndex,
            TribesShapeStaticMesh collisionGeometry,
            TribesShapeSequencePlan[] sequences,
            TribesInteriorMaterialBinding materials,
            TribesPalette[] palettes)
        {
            Shape = shape;
            Geometry = geometry;
            CollisionDetailIndex = collisionDetailIndex;
            CollisionGeometry = collisionGeometry;
            Sequences = new ReadOnlyCollection<TribesShapeSequencePlan>(
                (TribesShapeSequencePlan[])sequences.Clone());
            Materials = materials;
            Palettes = new ReadOnlyCollection<TribesPalette>(
                (TribesPalette[])palettes.Clone());
        }

        public TribesShapePlan Shape { get; }
        public TribesShapeStaticMesh Geometry { get; }
        public int CollisionDetailIndex { get; }
        public TribesShapeStaticMesh CollisionGeometry { get; }
        public IReadOnlyList<TribesShapeSequencePlan> Sequences { get; }
        public TribesInteriorMaterialBinding Materials { get; }
        public IReadOnlyList<TribesPalette> Palettes { get; }

        public TribesShapeRenderPlan WithGeometry(
            TribesShapeStaticMesh geometry)
        {
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));
            return new TribesShapeRenderPlan(
                Shape,
                geometry,
                CollisionDetailIndex,
                CollisionGeometry,
                new List<TribesShapeSequencePlan>(Sequences).ToArray(),
                Materials,
                new List<TribesPalette>(Palettes).ToArray());
        }

        public TribesShapeRenderPlan WithCollisionGeometry(
            TribesShapeStaticMesh collisionGeometry)
        {
            if (collisionGeometry == null)
                throw new ArgumentNullException(nameof(collisionGeometry));
            return new TribesShapeRenderPlan(
                Shape,
                Geometry,
                CollisionDetailIndex,
                collisionGeometry,
                new List<TribesShapeSequencePlan>(Sequences).ToArray(),
                Materials,
                new List<TribesPalette>(Palettes).ToArray());
        }

        public TribesShapeRenderPlan WithMaterials(
            TribesInteriorMaterialBinding materials)
        {
            if (materials == null)
                throw new ArgumentNullException(nameof(materials));
            return new TribesShapeRenderPlan(
                Shape,
                Geometry,
                CollisionDetailIndex,
                CollisionGeometry,
                new List<TribesShapeSequencePlan>(Sequences).ToArray(),
                materials,
                new List<TribesPalette>(Palettes).ToArray());
        }
    }

    public static class TribesShapeRenderPlanBuilder
    {
        public static bool TryBuildPngOnly(
            ITribesResourceSource source,
            string shapePath,
            int detailIndex,
            int materialDetailIndex,
            out TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            if (!TryBuild(
                    source, shapePath, string.Empty, detailIndex,
                    materialDetailIndex, -1, out plan, out diagnostic, limits))
                return false;
            return RequirePngOnly(shapePath, ref plan, out diagnostic);
        }

        public static bool TryBuildStaticPngOnly(
            ITribesResourceSource source,
            string shapePath,
            int detailIndex,
            int materialDetailIndex,
            out TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            if (!TryBuildInternal(
                    source, shapePath, string.Empty, detailIndex,
                    materialDetailIndex, -1, includeSequences: false,
                    out plan, out diagnostic, limits))
                return false;
            return RequirePngOnly(shapePath, ref plan, out diagnostic);
        }

        private static bool RequirePngOnly(
            string shapePath,
            ref TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic)
        {
            if (plan.Materials != null)
                foreach (TribesInteriorMaterialSlot slot in plan.Materials.Slots)
                foreach (TribesInteriorMaterialFrame frame in slot.Frames)
                    if (frame.Png == null)
                    {
                        plan = null;
                        return Fail(shapePath,
                            "shapeRenderPlan.paletteFreeMaterials",
                            "embedded RGB or PNG-only material frames",
                            "palette-dependent bitmap", out diagnostic);
                    }

            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public static bool TryBuild(
            ITribesResourceSource source,
            string shapePath,
            string palettePath,
            int detailIndex,
            int materialDetailIndex,
            out TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null) =>
            TryBuild(source, shapePath, palettePath, detailIndex,
                materialDetailIndex, -1, out plan, out diagnostic, limits);

        public static bool TryBuild(
            ITribesResourceSource source,
            string shapePath,
            string palettePath,
            int detailIndex,
            int materialDetailIndex,
            int collisionDetailIndex,
            out TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null) =>
            TryBuildInternal(
                source, shapePath, palettePath, detailIndex,
                materialDetailIndex, collisionDetailIndex,
                includeSequences: true,
                out plan, out diagnostic, limits);

        private static bool TryBuildInternal(
            ITribesResourceSource source,
            string shapePath,
            string palettePath,
            int detailIndex,
            int materialDetailIndex,
            int collisionDetailIndex,
            bool includeSequences,
            out TribesShapeRenderPlan plan,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits)
        {
            plan = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || detailIndex < 0 || materialDetailIndex < 0 ||
                collisionDetailIndex < -1)
                return Fail(shapePath, "shapeRenderPlan",
                    "resource source, nonnegative render/material details, " +
                        "and optional nonnegative collision detail",
                    "invalid", out diagnostic);
            if (!TribesShapePlanBuilder.TryBuild(
                    source, shapePath, detailIndex,
                    out TribesShapePlan shape,
                    out diagnostic, limits) ||
                !TribesShapeStaticMeshBuilder.TryBuild(
                    shape, out TribesShapeStaticMesh geometry,
                    out diagnostic, limits))
                return false;
            TribesShapeSequencePlan[] sequences =
                Array.Empty<TribesShapeSequencePlan>();
            if (includeSequences &&
                !TribesShapeSequencePlanBuilder.TryBuildAll(
                    shape, out sequences, out diagnostic, limits))
                return false;

            TribesShapeStaticMesh collisionGeometry = null;
            if (collisionDetailIndex >= 0)
            {
                if (collisionDetailIndex >= shape.Shape.Details.Count)
                    return Fail(shape.Shape.LogicalPath,
                        "shapeCollisionDetailIndex",
                        "index within decoded details",
                        collisionDetailIndex.ToString(
                            CultureInfo.InvariantCulture), out diagnostic);
                var collisionShape = new TribesShapePlan(
                    shape.Shape,
                    shape.Shape.BuildDetailPlan(collisionDetailIndex));
                if (!TribesShapeStaticMeshBuilder.TryBuild(
                        collisionShape, out collisionGeometry,
                        out diagnostic, limits))
                    return false;
            }

            TribesInteriorMaterialBinding materials = null;
            var requiredMaterialIndices = new SortedSet<int>();
            foreach (TribesShapeStaticTriangle triangle in geometry.Triangles)
                requiredMaterialIndices.Add(triangle.MaterialIndex);
            // Also bind materials referenced by hidden-at-rest detail objects (e.g. weapon muzzle flashes,
            // damage/visibility debris sub-meshes) so animated shapes never lose their textures.
            if (shape.Shape.Materials != null)
            {
                int matCount = shape.Shape.Materials.MaterialCount;
                foreach (int objIdx in shape.Detail.ObjectIndices)
                {
                    if (objIdx < 0 || objIdx >= shape.Shape.Objects.Count) continue;
                    int meshIdx = shape.Shape.Objects[objIdx].MeshIndex;
                    if (meshIdx < 0 || meshIdx >= shape.Shape.Meshes.Count) continue;
                    foreach (TribesShapeFace face in shape.Shape.Meshes[meshIdx].Faces)
                        if (face.MaterialIndex >= 0 && face.MaterialIndex < matCount)
                            requiredMaterialIndices.Add(face.MaterialIndex);
                }
            }
            if (shape.Shape.Materials == null)
            {
                if (geometry.Triangles.Count != 0)
                    return Fail(shape.Shape.LogicalPath,
                        "shapeRenderPlan.materials",
                        "embedded material list for rendered faces",
                        "missing", out diagnostic);
            }
            else
            {
                foreach (int materialIndex in requiredMaterialIndices)
                    if (materialIndex < 0 || materialIndex >=
                        shape.Shape.Materials.MaterialCount)
                        return Fail(shape.Shape.LogicalPath,
                            "shapeRenderPlan.materialIndex",
                            "index within selected material detail",
                            materialIndex.ToString(
                                CultureInfo.InvariantCulture), out diagnostic);
                if (!TribesInteriorMaterialBinder.TryBind(
                        source, shape.Shape.Materials,
                        shape.Shape.LogicalPath, shape.Shape.Sha256,
                        materialDetailIndex, requiredMaterialIndices,
                        out materials,
                        out diagnostic, limits))
                    return false;
            }

            if (!TribesInteriorPlanBuilder.TryReadPalettes(
                    source, palettePath, limits,
                    out TribesPalette[] palettes, out diagnostic))
                return false;
            plan = new TribesShapeRenderPlan(
                shape, geometry, collisionDetailIndex, collisionGeometry,
                sequences, materials, palettes);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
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
