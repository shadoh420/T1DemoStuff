using System;
using System.Collections.Generic;
using System.Globalization;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesRgba32 : IEquatable<TribesRgba32>
    {
        public TribesRgba32(byte red, byte green, byte blue, byte alpha)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }

        public byte Red { get; }
        public byte Green { get; }
        public byte Blue { get; }
        public byte Alpha { get; }

        public bool Equals(TribesRgba32 other) =>
            Red == other.Red && Green == other.Green &&
            Blue == other.Blue && Alpha == other.Alpha;

        public override bool Equals(object obj) =>
            obj is TribesRgba32 other && Equals(other);

        public override int GetHashCode() =>
            Red | Green << 8 | Blue << 16 | Alpha << 24;
    }

    public static class TribesBitmapRgbaDecoder
    {
        private const uint UnsupportedPresentationFlags = 0x77;

        public static bool TryDecode(
            TribesBitmap bitmap,
            string logicalPath,
            int materialPaletteIndex,
            IReadOnlyList<TribesPalette> palettes,
            out TribesRgba32[] pixels,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            return TryDecodeMipLevel(
                bitmap, 0, logicalPath, materialPaletteIndex, palettes,
                out pixels, out diagnostic, limits);
        }

        public static bool TryDecodeMipLevel(
            TribesBitmap bitmap,
            int mipLevel,
            string logicalPath,
            int materialPaletteIndex,
            IReadOnlyList<TribesPalette> palettes,
            out TribesRgba32[] pixels,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null,
            bool allowEnvironmentIndexedColorKey = false,
            bool allowDrawFlags = false)
        {
            pixels = null;
            limits = limits ?? TribesReadLimits.Default;
            if (bitmap == null || palettes == null)
                return Fail(logicalPath, "bitmapRgba",
                    "bitmap and explicit palette collection", "invalid",
                    out diagnostic);
            if (mipLevel < 0 || mipLevel >= bitmap.MipLevels.Count)
                return Fail(logicalPath, "mipLevel", "decoded PBMP level",
                    Number(mipLevel), out diagnostic,
                    TribesDiagnosticCode.OffsetOutOfRange);

            try
            {
                TribesBitmapMipLevel level = bitmap.MipLevels[mipLevel];
                long longCount = checked((long)level.Width * level.Height);
                long rgbaBytes = checked(longCount * 4);
                if (longCount > int.MaxValue ||
                    rgbaBytes > limits.MaximumInputBytes)
                    return Fail(logicalPath, "rgbaBytes",
                        "within configured byte limit",
                        Number(rgbaBytes), out diagnostic,
                        TribesDiagnosticCode.InputTooLarge);
                int count = (int)longCount;
                byte[] source = level.CopyPixels();
                var decoded = new TribesRgba32[count];
                bool indexedColorKey = (allowEnvironmentIndexedColorKey || allowDrawFlags) &&
                    bitmap.PixelFormat == TribesPixelFormat.Indexed8 &&
                    (bitmap.Flags & 1u) != 0;
                // allowDrawFlags: the caller blends as the PNG path does (additive 0x10, subtractive 0x20 through
                // the material); the colors decode unchanged. Other presentation bits still fail.
                uint unsupportedFlags = bitmap.Flags &
                    (UnsupportedPresentationFlags & (indexedColorKey ? ~1u : uint.MaxValue) &
                     (allowDrawFlags ? ~0x30u : uint.MaxValue));
                if (unsupportedFlags != 0)
                    return Fail(logicalPath, "bitmapFlags",
                        "opaque bitmap flags only",
                        "0x" + unsupportedFlags.ToString("x",
                            CultureInfo.InvariantCulture),
                        out diagnostic,
                        TribesDiagnosticCode.UnsupportedPixelFormat);
                switch (bitmap.PixelFormat)
                {
                    case TribesPixelFormat.Indexed8:
                        if (source.Length != count)
                            return LengthFailure(
                                logicalPath, count, source.Length,
                                out diagnostic);
                        if (!TryResolvePalette(
                                bitmap, logicalPath, materialPaletteIndex,
                                palettes, out IReadOnlyList<TribesColor32> colors,
                                out diagnostic))
                            return false;
                        for (int index = 0; index < source.Length; index++)
                        {
                            int colorIndex = source[index];
                            if (colorIndex >= colors.Count)
                                return Fail(logicalPath, "pixel.paletteIndex",
                                    "index within selected palette",
                                    Number(colorIndex), out diagnostic,
                                    TribesDiagnosticCode.OffsetOutOfRange);
                            TribesColor32 color = colors[colorIndex];
                            decoded[index] = new TribesRgba32(
                                color.Red, color.Green, color.Blue,
                                indexedColorKey && colorIndex == 0 ? (byte)0 : (byte)255);
                        }
                        break;
                    case TribesPixelFormat.Bgr24:
                        if (source.Length != checked(count * 3))
                            return LengthFailure(
                                logicalPath, checked(count * 3), source.Length,
                                out diagnostic);
                        for (int index = 0; index < count; index++)
                        {
                            int offset = index * 3;
                            decoded[index] = new TribesRgba32(
                                source[offset + 2], source[offset + 1],
                                source[offset], 255);
                        }
                        break;
                    case TribesPixelFormat.Bgra32:
                        if (source.Length != checked(count * 4))
                            return LengthFailure(
                                logicalPath, checked(count * 4), source.Length,
                                out diagnostic);
                        for (int index = 0; index < count; index++)
                        {
                            int offset = index * 4;
                            decoded[index] = new TribesRgba32(
                                source[offset + 2], source[offset + 1],
                                source[offset], source[offset + 3]);
                        }
                        break;
                    default:
                        return Fail(logicalPath, "pixelFormat",
                            "indexed8, BGR24, or BGRA32",
                            bitmap.PixelFormat.ToString(), out diagnostic,
                            TribesDiagnosticCode.UnsupportedPixelFormat);
                }

                pixels = decoded;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (OverflowException)
            {
                return Fail(logicalPath, "bitmapRgba", "bounded pixel count",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool TryResolvePalette(
            TribesBitmap bitmap,
            string logicalPath,
            int materialPaletteIndex,
            IReadOnlyList<TribesPalette> palettes,
            out IReadOnlyList<TribesColor32> colors,
            out TribesDiagnostic diagnostic)
        {
            colors = null;
            if (bitmap.EmbeddedPalette.Count != 0)
            {
                colors = bitmap.EmbeddedPalette;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }

            uint wanted;
            if (bitmap.PaletteIndex.HasValue)
                wanted = bitmap.PaletteIndex.Value;
            else if (materialPaletteIndex >= 0)
                wanted = checked((uint)materialPaletteIndex);
            else
                return Fail(logicalPath, "paletteIndex",
                    "embedded palette, PiDX, or nonnegative material palette",
                    "unavailable", out diagnostic,
                    TribesDiagnosticCode.ResourceMissing);

            TribesPalette selected = null;
            for (int index = 0; index < palettes.Count; index++)
            {
                TribesPalette candidate = palettes[index];
                if (candidate == null || candidate.Index != wanted)
                    continue;
                if (selected != null)
                    return Fail(logicalPath, "paletteIndex",
                        "one palette with identifier " + Number(wanted),
                        "duplicate", out diagnostic,
                        TribesDiagnosticCode.DuplicateIdentifier);
                selected = candidate;
            }
            if (selected == null)
                return Fail(logicalPath, "paletteIndex",
                    "palette identifier " + Number(wanted), "missing",
                    out diagnostic, TribesDiagnosticCode.ResourceMissing);
            if (selected.Colors.Count == 0 || selected.Colors.Count > 256)
                return Fail(logicalPath, "paletteColors", "1..256",
                    Number(selected.Colors.Count), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);

            colors = selected.Colors;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool LengthFailure(
            string path, int expected, int actual,
            out TribesDiagnostic diagnostic) =>
            Fail(path, "pixelBytes", Number(expected), Number(actual),
                out diagnostic, TribesDiagnosticCode.LengthOutOfRange);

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
}
