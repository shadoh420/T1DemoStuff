using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesInteriorMaterialFrame
    {
        internal TribesInteriorMaterialFrame(
            string logicalPath, string sha256, int holdCount,
            TribesBitmap bitmap, TribesPngImage png = null)
        {
            if ((bitmap == null) == (png == null))
                throw new ArgumentException(
                    "Exactly one decoded image representation is required.");
            LogicalPath = logicalPath;
            Sha256 = sha256;
            HoldCount = holdCount;
            Bitmap = bitmap;
            Png = png;
        }

        public string LogicalPath { get; }
        public string Sha256 { get; }
        public int HoldCount { get; }
        public TribesBitmap Bitmap { get; }
        public TribesPngImage Png { get; }
        public int Width => Bitmap == null ? Png.Width : Bitmap.Width;
        public int Height => Bitmap == null ? Png.Height : Bitmap.Height;
    }

    public sealed class TribesInteriorMaterialSlot
    {
        internal TribesInteriorMaterialSlot(
            int materialIndex, TribesMaterial material,
            TribesInteriorMaterialFrame[] frames)
        {
            MaterialIndex = materialIndex;
            Material = material;
            Frames = new ReadOnlyCollection<TribesInteriorMaterialFrame>(
                (TribesInteriorMaterialFrame[])frames.Clone());
        }

        public int MaterialIndex { get; }
        public TribesMaterial Material { get; }
        public IReadOnlyList<TribesInteriorMaterialFrame> Frames { get; }
    }

    public sealed class TribesInteriorMaterialBinding
    {
        internal TribesInteriorMaterialBinding(
            string materialListPath, string materialListSha256,
            int detailIndex, TribesInt2[] dimensions,
            TribesInteriorMaterialSlot[] slots)
        {
            MaterialListPath = materialListPath;
            MaterialListSha256 = materialListSha256;
            DetailIndex = detailIndex;
            Dimensions = new ReadOnlyCollection<TribesInt2>(
                (TribesInt2[])dimensions.Clone());
            Slots = new ReadOnlyCollection<TribesInteriorMaterialSlot>(
                (TribesInteriorMaterialSlot[])slots.Clone());
        }

        public string MaterialListPath { get; }
        public string MaterialListSha256 { get; }
        public int DetailIndex { get; }
        public IReadOnlyList<TribesInt2> Dimensions { get; }
        public IReadOnlyList<TribesInteriorMaterialSlot> Slots { get; }
    }

    public static class TribesInteriorMaterialBinder
    {
        private sealed class DecodedImage
        {
            internal string LogicalPath;
            internal string Sha256;
            internal TribesBitmap Bitmap;
            internal TribesPngImage Png;
        }

        public static bool TryReplaceSlot(
            TribesInteriorMaterialBinding source,
            int materialIndex,
            TribesInteriorMaterialBinding replacement,
            out TribesInteriorMaterialBinding binding)
        {
            binding = null;
            if (source == null || replacement == null ||
                replacement.Slots.Count != 1 ||
                replacement.Slots[0].Frames.Count != 1 ||
                replacement.Dimensions.Count != 1 ||
                materialIndex < 0 || materialIndex >= source.Dimensions.Count)
                return false;

            var slots = new TribesInteriorMaterialSlot[source.Slots.Count];
            int replaced = 0;
            for (int index = 0; index < source.Slots.Count; index++)
            {
                TribesInteriorMaterialSlot slot = source.Slots[index];
                if (slot.MaterialIndex != materialIndex)
                {
                    slots[index] = slot;
                    continue;
                }

                TribesInteriorMaterialSlot replacementSlot =
                    replacement.Slots[0];
                var frames = new TribesInteriorMaterialFrame[
                    replacementSlot.Frames.Count];
                for (int frame = 0; frame < frames.Length; frame++)
                    frames[frame] = replacementSlot.Frames[frame];
                slots[index] = new TribesInteriorMaterialSlot(
                    materialIndex, slot.Material, frames);
                replaced++;
            }
            if (replaced != 1)
                return false;

            var dimensions = new TribesInt2[source.Dimensions.Count];
            for (int index = 0; index < dimensions.Length; index++)
                dimensions[index] = source.Dimensions[index];
            dimensions[materialIndex] = replacement.Dimensions[0];
            binding = new TribesInteriorMaterialBinding(
                source.MaterialListPath,
                source.MaterialListSha256,
                source.DetailIndex,
                dimensions,
                slots);
            return true;
        }

        public static bool TryBindSingleImage(
            ITribesResourceSource source, string path,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic)
        {
            binding = null;
            var frames = new List<TribesInteriorMaterialFrame>();
            if (!TryReadFrame(source, path, 1, TribesReadLimits.Default,
                    new Dictionary<string, DecodedImage>(StringComparer.Ordinal),
                    frames, out diagnostic)) return false;
            TribesInteriorMaterialFrame frame = frames[0];
            // A Planet reads BMA_TRANSPARENT from its bitmap, without a DML flag.
            int flags = 0x0103 | (((frame.Bitmap?.Flags ?? 0u) & 1u) != 0 ? 0x1000 : 0);
            var material = new TribesMaterial(0, 0, flags, 1f, -1,
                new TribesColor32(255, 255, 255, 0), frame.LogicalPath,
                null, null, null, null);
            binding = new TribesInteriorMaterialBinding(path, frame.Sha256, 0,
                new[] { new TribesInt2(frame.Width, frame.Height) },
                new[] { new TribesInteriorMaterialSlot(0, material, frames.ToArray()) });
            return true;
        }

        public static bool TryCreateSinglePngBinding(
            ITribesResourceSource source,
            string logicalPath,
            string requestedTexturePath,
            int materialFlags,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            binding = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || string.IsNullOrWhiteSpace(logicalPath) ||
                string.IsNullOrWhiteSpace(requestedTexturePath))
                return Fail(logicalPath, "pngMaterialBinding",
                    "source and exact image paths", "invalid",
                    out diagnostic);
            if (!source.TryRead(
                    logicalPath, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            TribesPngImage image;
            using (var stream = new MemoryStream(
                       resource.ToArray(), writable: false))
                if (!TribesResourceDecoders.TryReadPng(
                        stream, resource.LogicalPath,
                        out image, out diagnostic, limits))
                    return false;
            var material = new TribesMaterial(
                0, 0, materialFlags, 1f, -1,
                new TribesColor32(255, 255, 255, 0),
                requestedTexturePath, null, null, null, null);
            var frame = new TribesInteriorMaterialFrame(
                resource.LogicalPath, resource.Sha256, 1, null, image);
            binding = new TribesInteriorMaterialBinding(
                resource.LogicalPath, resource.Sha256, 0,
                new[] { new TribesInt2(image.Width, image.Height) },
                new[]
                {
                    new TribesInteriorMaterialSlot(
                        0, material, new[] { frame }),
                });
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public static bool TryBind(
            ITribesResourceSource source,
            string materialListPath,
            int detailIndex,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            binding = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || detailIndex < 0)
                return Fail(materialListPath, "materialBinding",
                    "resource source and nonnegative detail", "invalid",
                    out diagnostic);
            if (!source.TryRead(materialListPath,
                    out TribesSelectedResource dmlResource, out diagnostic))
                return false;
            TribesMaterialList materials;
            using (var stream = new MemoryStream(dmlResource.ToArray(), false))
                if (!TribesResourceDecoders.TryReadMaterialList(
                        stream, dmlResource.LogicalPath, out materials,
                        out diagnostic, limits))
                    return false;
            return TryBindDecoded(
                source, materials, dmlResource.LogicalPath,
                dmlResource.Sha256, detailIndex, null,
                out binding, out diagnostic, limits);
        }

        public static bool TryBind(
            ITribesResourceSource source,
            TribesMaterialList materials,
            string materialListPath,
            string materialListSha256,
            int detailIndex,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            binding = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || materials == null || detailIndex < 0 ||
                string.IsNullOrEmpty(materialListSha256))
                return Fail(materialListPath, "materialBinding",
                    "source, decoded materials, identity, and nonnegative detail",
                    "invalid", out diagnostic);
            if (!TribesResourcePath.TryCanonicalize(
                    materialListPath, out string canonicalPath,
                    out diagnostic))
                return false;
            return TryBindDecoded(
                source, materials, canonicalPath, materialListSha256,
                detailIndex, null, out binding, out diagnostic, limits);
        }

        public static bool TryBind(
            ITribesResourceSource source,
            TribesMaterialList materials,
            string materialListPath,
            string materialListSha256,
            int detailIndex,
            IReadOnlyCollection<int> requiredMaterialIndices,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            binding = null;
            limits = limits ?? TribesReadLimits.Default;
            if (source == null || materials == null || detailIndex < 0 ||
                requiredMaterialIndices == null ||
                string.IsNullOrEmpty(materialListSha256))
                return Fail(materialListPath, "materialBinding",
                    "source, decoded materials, identity, detail, and required slots",
                    "invalid", out diagnostic);
            if (!TribesResourcePath.TryCanonicalize(
                    materialListPath, out string canonicalPath,
                    out diagnostic))
                return false;
            return TryBindDecoded(
                source, materials, canonicalPath, materialListSha256,
                detailIndex, requiredMaterialIndices,
                out binding, out diagnostic, limits);
        }

        private static bool TryBindDecoded(
            ITribesResourceSource source,
            TribesMaterialList materials,
            string materialListPath,
            string materialListSha256,
            int detailIndex,
            IReadOnlyCollection<int> requiredMaterialIndices,
            out TribesInteriorMaterialBinding binding,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits)
        {
            binding = null;
            if (detailIndex >= materials.DetailCount)
                return Fail(materialListPath, "detailIndex",
                    "index within material details", Number(detailIndex),
                    out diagnostic, TribesDiagnosticCode.OffsetOutOfRange);

            bool[] required = null;
            if (requiredMaterialIndices != null)
            {
                required = new bool[materials.MaterialCount];
                foreach (int materialIndex in requiredMaterialIndices)
                {
                    if (materialIndex < 0 ||
                        materialIndex >= materials.MaterialCount)
                        return Fail(materialListPath, "materialIndex",
                            "index within selected material detail",
                            Number(materialIndex), out diagnostic,
                            TribesDiagnosticCode.OffsetOutOfRange);
                    required[materialIndex] = true;
                }
            }
            var slots = new List<TribesInteriorMaterialSlot>();
            var dimensions = new TribesInt2[materials.MaterialCount];
            var images = new Dictionary<string, DecodedImage>(
                StringComparer.Ordinal);
            int totalFrames = 0;
            for (int index = 0;
                index < materials.MaterialCount; index++)
            {
                if (required != null && !required[index])
                    continue;
                TribesMaterial material = materials.Materials[
                    detailIndex * materials.MaterialCount + index];
                var frames = new List<TribesInteriorMaterialFrame>();
                bool embeddedRgb = (material.Flags & 0x0f) == 0x02;
                if (embeddedRgb)
                {
                    if (!string.IsNullOrEmpty(material.TexturePath))
                        return Fail(materialListPath, "material.rgbTexture",
                            "empty path for embedded RGB material",
                            material.TexturePath, out diagnostic);
                }
                else if (material.TexturePath.EndsWith(
                        ".ifl", StringComparison.Ordinal))
                {
                    // A missing animation or frame leaves the slot without
                    // frames, as a missing bitmap does.
                    if (!source.TryRead(material.TexturePath,
                            out TribesSelectedResource iflResource,
                            out diagnostic))
                    {
                        if (diagnostic.Code != TribesDiagnosticCode.ResourceMissing)
                            return false;
                    }
                    else
                    {
                        TribesIflAnimation animation;
                        using (var stream = new MemoryStream(
                            iflResource.ToArray(), false))
                            if (!TribesResourceDecoders.TryReadIfl(
                                    stream, iflResource.LogicalPath,
                                    out animation, out diagnostic, limits))
                                return false;
                        foreach (TribesIflFrame frame in animation.Frames)
                            if (!TryReadFrame(
                                    source, frame.TexturePath, frame.HoldCount,
                                    limits, images, frames, out diagnostic) &&
                                diagnostic.Code != TribesDiagnosticCode.ResourceMissing)
                                return false;
                    }
                }
                else if (!TryReadFrame(
                        source, material.TexturePath, 1, limits,
                        images, frames, out diagnostic) &&
                    diagnostic.Code != TribesDiagnosticCode.ResourceMissing)
                    return false;
                // A bitmap packed nowhere (CanyonCrusadeDeluxeLT's comm tower names AAATRIGGER.bmp) does not stop
                // the game loading the map: the slot is kept without frames.

                totalFrames = checked(totalFrames + frames.Count);
                if (totalFrames > limits.MaximumCollectionCount)
                    return Fail(materialListPath, "materialFrames",
                        "within configured limit", Number(totalFrames),
                        out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                for (int frame = 1; frame < frames.Count; frame++)
                    if (frames[frame].Width != frames[0].Width ||
                        frames[frame].Height != frames[0].Height)
                        return Fail(material.TexturePath, "ifl.dimensions",
                            Number(frames[0].Width) + "x" +
                                Number(frames[0].Height),
                            Number(frames[frame].Width) + "x" +
                                Number(frames[frame].Height),
                            out diagnostic);
                if (frames.Count != 0)
                    dimensions[index] = new TribesInt2(
                        frames[0].Width, frames[0].Height);
                else if (!embeddedRgb)
                    // Missing bitmap: a stand-in size, so faces using it still
                    // build (the viewer skips drawing them).
                    dimensions[index] = new TribesInt2(256, 256);
                slots.Add(new TribesInteriorMaterialSlot(
                    index, material, frames.ToArray()));
            }
            binding = new TribesInteriorMaterialBinding(
                materialListPath, materialListSha256,
                detailIndex, dimensions, slots.ToArray());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadFrame(
            ITribesResourceSource source,
            string path,
            int holdCount,
            TribesReadLimits limits,
            IDictionary<string, DecodedImage> images,
            List<TribesInteriorMaterialFrame> frames,
            out TribesDiagnostic diagnostic)
        {
            if (!TribesImageResourceResolver.TryRead(
                    source, path, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            if (images.TryGetValue(
                    resource.LogicalPath, out DecodedImage decoded))
            {
                frames.Add(new TribesInteriorMaterialFrame(
                    decoded.LogicalPath, decoded.Sha256, holdCount,
                    decoded.Bitmap, decoded.Png));
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            byte[] bytes = resource.ToArray();
            TribesBitmap bitmap = null;
            TribesPngImage png = null;
            using (var stream = new MemoryStream(bytes, false))
            {
                bool isPng = bytes.Length >= 8 && bytes[0] == 137 &&
                    bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
                    bytes[4] == 13 && bytes[5] == 10 &&
                    bytes[6] == 26 && bytes[7] == 10;
                if (isPng)
                {
                    if (!TribesResourceDecoders.TryReadPng(
                            stream, resource.LogicalPath, out png,
                            out diagnostic, limits))
                        return false;
                }
                else if (!TribesResourceDecoders.TryReadBitmap(
                        stream, resource.LogicalPath, out bitmap,
                        out diagnostic, limits))
                    return false;
            }
            decoded = new DecodedImage
            {
                LogicalPath = resource.LogicalPath,
                Sha256 = resource.Sha256,
                Bitmap = bitmap,
                Png = png,
            };
            images.Add(resource.LogicalPath, decoded);
            frames.Add(new TribesInteriorMaterialFrame(
                decoded.LogicalPath, decoded.Sha256, holdCount,
                decoded.Bitmap, decoded.Png));
            return true;
        }

        private static bool Fail(
            string path, string field, string expected, string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.InvalidArgument)
        {
            diagnostic = new TribesDiagnostic(
                code, path ?? string.Empty, 0, field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }

    internal static class TribesImageResourceResolver
    {
        internal static bool TryRead(
            ITribesResourceSource source,
            string requestedPath,
            out TribesSelectedResource resource,
            out TribesDiagnostic diagnostic)
        {
            if (source.TryRead(requestedPath, out resource, out diagnostic))
                return true;
            if (diagnostic.Code != TribesDiagnosticCode.ResourceMissing ||
                !requestedPath.EndsWith(".bmp",
                    StringComparison.OrdinalIgnoreCase))
                return false;
            string pngPath = requestedPath.Substring(
                0, requestedPath.Length - 4) + ".png";
            return source.TryRead(pngPath, out resource, out diagnostic);
        }
    }
}
