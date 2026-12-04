using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public struct TribesColor32 : IEquatable<TribesColor32>
    {
        public TribesColor32(byte red, byte green, byte blue, byte flags)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Flags = flags;
        }

        public byte Red { get; }
        public byte Green { get; }
        public byte Blue { get; }
        public byte Flags { get; }

        public bool Equals(TribesColor32 other) =>
            Red == other.Red && Green == other.Green &&
            Blue == other.Blue && Flags == other.Flags;

        public override bool Equals(object obj) =>
            obj is TribesColor32 other && Equals(other);

        public override int GetHashCode() =>
            Red | Green << 8 | Blue << 16 | Flags << 24;
    }

    public sealed class TribesPalette
    {
        internal TribesPalette(
            uint index, uint type, TribesColor32[] colors)
        {
            Index = index;
            Type = type;
            Colors = new ReadOnlyCollection<TribesColor32>(
                (TribesColor32[])colors.Clone());
        }

        public uint Index { get; }
        public uint Type { get; }
        public IReadOnlyList<TribesColor32> Colors { get; }
    }

    public sealed class TribesPaletteSet
    {
        private readonly byte[] _allowedMatches;
        private readonly byte[] _auxiliaryData;

        internal TribesPaletteSet(
            int shadeShift,
            int hazeLevel,
            TribesColor32 hazeColor,
            byte[] allowedMatches,
            TribesPalette[] palettes,
            byte[] auxiliaryData)
        {
            ShadeShift = shadeShift;
            HazeLevel = hazeLevel;
            HazeColor = hazeColor;
            _allowedMatches = (byte[])allowedMatches.Clone();
            _auxiliaryData = (byte[])auxiliaryData.Clone();
            Palettes = new ReadOnlyCollection<TribesPalette>(
                (TribesPalette[])palettes.Clone());
        }

        public int ShadeShift { get; }
        public int HazeLevel { get; }
        public TribesColor32 HazeColor { get; }
        // PL98 stores an Int32 palette index here; retain HazeColor's raw-byte
        // compatibility while exposing the native meaning.
        public int HazeIndex => HazeColor.Red | HazeColor.Green << 8 |
            HazeColor.Blue << 16 | HazeColor.Flags << 24;
        public IReadOnlyList<TribesPalette> Palettes { get; }
        public byte[] CopyAllowedMatches() => (byte[])_allowedMatches.Clone();
        public byte[] CopyAuxiliaryData() => (byte[])_auxiliaryData.Clone();
    }

    public enum TribesPixelFormat
    {
        Indexed8 = 0,
        Bgr24 = 1,
        Bgra32 = 2,
    }

    public sealed class TribesBitmapMipLevel
    {
        private readonly byte[] _pixels;

        internal TribesBitmapMipLevel(int width, int height, byte[] pixels)
        {
            Width = width;
            Height = height;
            _pixels = (byte[])pixels.Clone();
        }

        public int Width { get; }
        public int Height { get; }
        public byte[] CopyPixels() => (byte[])_pixels.Clone();
    }

    public sealed class TribesBitmap
    {
        private readonly byte[] _auxiliaryData;

        internal TribesBitmap(
            int version,
            int width,
            int height,
            TribesPixelFormat pixelFormat,
            uint flags,
            uint? paletteIndex,
            TribesColor32[] embeddedPalette,
            TribesBitmapMipLevel[] mipLevels,
            byte[] auxiliaryData)
        {
            Version = version;
            Width = width;
            Height = height;
            PixelFormat = pixelFormat;
            Flags = flags;
            PaletteIndex = paletteIndex;
            EmbeddedPalette = new ReadOnlyCollection<TribesColor32>(
                embeddedPalette ?? Array.Empty<TribesColor32>());
            MipLevels = new ReadOnlyCollection<TribesBitmapMipLevel>(
                (TribesBitmapMipLevel[])mipLevels.Clone());
            _auxiliaryData = (byte[])auxiliaryData.Clone();
        }

        public int Version { get; }
        public int Width { get; }
        public int Height { get; }
        public TribesPixelFormat PixelFormat { get; }
        public uint Flags { get; }
        public int DetailLevels => MipLevels.Count;
        public uint? PaletteIndex { get; }
        public IReadOnlyList<TribesColor32> EmbeddedPalette { get; }
        public IReadOnlyList<TribesBitmapMipLevel> MipLevels { get; }
        public byte[] CopyPixels() => MipLevels[0].CopyPixels();
        public byte[] CopyAuxiliaryData() => (byte[])_auxiliaryData.Clone();
    }

    public sealed class TribesPngImage
    {
        private readonly byte[] _bytes;

        internal TribesPngImage(
            int width, int height, uint rawAttributes, byte[] bytes)
        {
            Width = width;
            Height = height;
            RawAttributes = rawAttributes;
            DrawFlags = rawAttributes & 0x37u;
            _bytes = (byte[])bytes.Clone();
        }

        public int Width { get; }
        public int Height { get; }
        public uint RawAttributes { get; }
        public uint DrawFlags { get; }
        public int ByteLength => _bytes.Length;
        public byte[] ToArray() => (byte[])_bytes.Clone();
    }

    public sealed class TribesBitmapArray
    {
        private readonly byte[] _headerData;

        internal TribesBitmapArray(byte[] headerData, TribesBitmap[] bitmaps)
        {
            _headerData = (byte[])headerData.Clone();
            Bitmaps = new ReadOnlyCollection<TribesBitmap>(
                (TribesBitmap[])bitmaps.Clone());
        }

        public IReadOnlyList<TribesBitmap> Bitmaps { get; }
        public byte[] CopyHeaderData() => (byte[])_headerData.Clone();
    }

    public sealed class TribesMaterial
    {
        internal TribesMaterial(
            int detailIndex,
            int materialIndex,
            int flags,
            float alpha,
            int paletteIndex,
            TribesColor32 color,
            string texturePath,
            int? type,
            float? elasticity,
            float? friction,
            bool? useDefaultProperties)
        {
            DetailIndex = detailIndex;
            MaterialIndex = materialIndex;
            Flags = flags;
            Alpha = alpha;
            PaletteIndex = paletteIndex;
            Color = color;
            TexturePath = texturePath;
            Type = type;
            Elasticity = elasticity;
            Friction = friction;
            UseDefaultProperties = useDefaultProperties;
        }

        public int DetailIndex { get; }
        public int MaterialIndex { get; }
        public int Flags { get; }
        public float Alpha { get; }
        public int PaletteIndex { get; }
        public TribesColor32 Color { get; }
        public string TexturePath { get; }
        public int? Type { get; }
        public float? Elasticity { get; }
        public float? Friction { get; }
        public bool? UseDefaultProperties { get; }
    }

    public sealed class TribesMaterialList
    {
        internal TribesMaterialList(
            int version,
            int detailCount,
            int materialCount,
            TribesMaterial[] materials)
        {
            Version = version;
            DetailCount = detailCount;
            MaterialCount = materialCount;
            Materials = new ReadOnlyCollection<TribesMaterial>(
                (TribesMaterial[])materials.Clone());
        }

        public int Version { get; }
        public int DetailCount { get; }
        public int MaterialCount { get; }
        public IReadOnlyList<TribesMaterial> Materials { get; }
    }

    public sealed class TribesIflFrame
    {
        internal TribesIflFrame(string texturePath, int holdCount)
        {
            TexturePath = texturePath;
            HoldCount = holdCount;
        }

        public string TexturePath { get; }
        public int HoldCount { get; }
    }

    public sealed class TribesIflAnimation
    {
        internal TribesIflAnimation(TribesIflFrame[] frames)
        {
            Frames = new ReadOnlyCollection<TribesIflFrame>(
                (TribesIflFrame[])frames.Clone());
        }

        public IReadOnlyList<TribesIflFrame> Frames { get; }
    }

    public static class TribesResourceDecoders
    {
        public static bool TryReadPl98(
            Stream stream,
            string logicalPath,
            out TribesPaletteSet paletteSet,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            paletteSet = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (reader.ReadAscii(0, 4, "magic") != "PL98")
                    return Fail(snapshot, 0, "magic", "PL98", "mismatch",
                        out diagnostic);
                int paletteCount = reader.ReadInt32LittleEndian(4, "paletteCount");
                int shadeShift = reader.ReadInt32LittleEndian(8, "shadeShift");
                int hazeLevel = reader.ReadInt32LittleEndian(12, "hazeLevel");
                if (paletteCount <= 0 ||
                    paletteCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, 4, "paletteCount", "positive bounded count",
                        Number(paletteCount), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);

                var haze = new TribesColor32(
                    reader.ReadByte(16, "haze.red"),
                    reader.ReadByte(17, "haze.green"),
                    reader.ReadByte(18, "haze.blue"),
                    reader.ReadByte(19, "haze.flags"));
                byte[] allowed = reader.ReadBytes(20, 32, "allowedMatches");
                int recordBytes = checked(256 * 4 + 8);
                int paletteBytes = reader.CheckedByteCount(
                    paletteCount, recordBytes, "palettes");
                reader.ReadBytes(52, paletteBytes, "palettes");

                var palettes = new TribesPalette[paletteCount];
                for (int paletteIndex = 0; paletteIndex < paletteCount;
                    paletteIndex++)
                {
                    int offset = checked(52 + paletteIndex * recordBytes);
                    var colors = new TribesColor32[256];
                    for (int colorIndex = 0; colorIndex < colors.Length; colorIndex++)
                    {
                        int colorOffset = checked(offset + colorIndex * 4);
                        colors[colorIndex] = new TribesColor32(
                            reader.ReadByte(colorOffset, "color.red"),
                            reader.ReadByte(colorOffset + 1, "color.green"),
                            reader.ReadByte(colorOffset + 2, "color.blue"),
                            reader.ReadByte(colorOffset + 3, "color.flags"));
                    }
                    palettes[paletteIndex] = new TribesPalette(
                        reader.ReadUInt32LittleEndian(offset + 1024, "palette.index"),
                        reader.ReadUInt32LittleEndian(offset + 1028, "palette.type"),
                        colors);
                }

                int end = checked(52 + paletteBytes);
                paletteSet = new TribesPaletteSet(
                    shadeShift, hazeLevel, haze, allowed, palettes,
                    reader.ReadBytes(end, reader.Length - end, "auxiliaryData"));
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
                return Fail(snapshot, 0, "paletteLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        public static bool TryReadBitmap(
            Stream stream,
            string logicalPath,
            out TribesBitmap bitmap,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            bitmap = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                byte[] first = reader.ReadBytes(0, 4, "magic");
                if (first[0] == 'P' && first[1] == 'B' &&
                    first[2] == 'M' && first[3] == 'P')
                    return TryReadPbmp(snapshot, reader, out bitmap, out diagnostic);
                if (reader.ReadUInt32LittleEndian(0, "dib.headerSize") == 40)
                    return TryReadDib(snapshot, reader, out bitmap, out diagnostic);
                return Fail(snapshot, 0, "magic", "PBMP or 40-byte DIB",
                    "mismatch", out diagnostic);
            }
            catch (TribesFormatException exception)
            {
                diagnostic = exception.Diagnostic;
                return false;
            }
            catch (OverflowException)
            {
                return Fail(snapshot, 0, "bitmapLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        public static bool TryReadPng(
            Stream stream,
            string logicalPath,
            out TribesPngImage image,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            image = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                byte[] signature = reader.ReadBytes(0, 8, "png.signature");
                byte[] expected = { 137, 80, 78, 71, 13, 10, 26, 10 };
                if (!signature.SequenceEqual(expected))
                    return Fail(snapshot, 0, "png.signature", "PNG", "mismatch",
                        out diagnostic);

                int offset = 8;
                int chunkCount = 0;
                int width = 0;
                int height = 0;
                uint rawAttributes = 0;
                byte headerColorType = 0;
                bool hasHeader = false;
                bool hasPalette = false;
                bool hasImageData = false;
                bool imageDataEnded = false;
                bool hasEnd = false;
                while (offset < reader.Length)
                {
                    if (++chunkCount > 1024 ||
                        chunkCount > snapshot.Limits.MaximumCollectionCount)
                        return Fail(snapshot, offset, "png.chunks",
                            "bounded chunk count", Number(chunkCount),
                            out diagnostic, TribesDiagnosticCode.CountOutOfRange);
                    uint rawLength = ReadUInt32BigEndian(
                        reader, offset, "png.chunkLength");
                    if (rawLength > int.MaxValue)
                        return Fail(snapshot, offset, "png.chunkLength",
                            "bounded length", rawLength.ToString(
                                CultureInfo.InvariantCulture), out diagnostic,
                            TribesDiagnosticCode.LengthOutOfRange);
                    int length = (int)rawLength;
                    string type = reader.ReadAscii(offset + 4, 4, "png.chunkType");
                    if (type.Any(value =>
                            value < 'A' || (value > 'Z' && value < 'a') ||
                            value > 'z'))
                        return Fail(snapshot, offset + 4, "png.chunkType",
                            "four ASCII letters", type, out diagnostic,
                            TribesDiagnosticCode.InvalidEncoding);
                    int dataOffset = checked(offset + 8);
                    TribesBoundedReader chunk = reader.Slice(
                        dataOffset, length, "png." + type);
                    uint expectedCrc = ReadUInt32BigEndian(
                        reader, checked(dataOffset + length),
                        "png." + type + ".crc");
                    uint actualCrc = PngChunkCrc(type, chunk);
                    if (actualCrc != expectedCrc)
                        return Fail(snapshot, checked(dataOffset + length),
                            "png." + type + ".crc",
                            expectedCrc.ToString("x8", CultureInfo.InvariantCulture),
                            actualCrc.ToString("x8", CultureInfo.InvariantCulture),
                            out diagnostic, TribesDiagnosticCode.ArchiveInvalid);

                    if (!hasHeader)
                    {
                        if (type != "IHDR" || length != 13)
                            return Fail(snapshot, offset + 4, "png.firstChunk",
                                "13-byte IHDR", type + "/" + Number(length),
                                out diagnostic, TribesDiagnosticCode.MalformedHeader);
                        uint rawWidth = ReadUInt32BigEndian(
                            reader, dataOffset, "png.width");
                        uint rawHeight = ReadUInt32BigEndian(
                            reader, dataOffset + 4, "png.height");
                        if (rawWidth == 0 || rawHeight == 0 ||
                            rawWidth > snapshot.Limits.MaximumCollectionCount ||
                            rawHeight > snapshot.Limits.MaximumCollectionCount)
                            return Fail(snapshot, dataOffset, "png.dimensions",
                                "positive bounded dimensions",
                                rawWidth + "x" + rawHeight, out diagnostic,
                                TribesDiagnosticCode.CountOutOfRange);
                        width = (int)rawWidth;
                        height = (int)rawHeight;
                        long rgbaBytes = checked((long)width * height * 4);
                        if (rgbaBytes > snapshot.Limits.MaximumInputBytes)
                            return Fail(snapshot, dataOffset, "png.rgbaBytes",
                                "within configured input limit", Number(rgbaBytes),
                                out diagnostic,
                                TribesDiagnosticCode.AggregateByteLimitExceeded);
                        byte bitDepth = reader.ReadByte(
                            dataOffset + 8, "png.bitDepth");
                        byte colorType = reader.ReadByte(
                            dataOffset + 9, "png.colorType");
                        headerColorType = colorType;
                        if (!ValidPngBitDepth(bitDepth, colorType) ||
                            reader.ReadByte(dataOffset + 10,
                                "png.compression") != 0 ||
                            reader.ReadByte(dataOffset + 11, "png.filter") != 0 ||
                            reader.ReadByte(dataOffset + 12,
                                "png.interlace") > 1)
                            return Fail(snapshot, dataOffset + 8, "png.header",
                                "supported PNG IHDR", "unsupported",
                                out diagnostic,
                                TribesDiagnosticCode.UnsupportedPixelFormat);
                        hasHeader = true;
                    }
                    else if (type == "IHDR")
                    {
                        return Fail(snapshot, offset + 4, "png.IHDR", "unique",
                            "duplicate", out diagnostic,
                            TribesDiagnosticCode.DuplicateChunk);
                    }
                    else if (type == "PLTE")
                    {
                        if (hasPalette || hasImageData || length == 0 ||
                            length > 768 ||
                            length % 3 != 0)
                            return Fail(snapshot, offset, "png.PLTE",
                                "1..256 RGB entries before IDAT", Number(length),
                                out diagnostic, TribesDiagnosticCode.MalformedHeader);
                        hasPalette = true;
                    }
                    else if (type == "IDAT")
                    {
                        if (imageDataEnded)
                            return Fail(snapshot, offset, "png.IDAT",
                                "contiguous image data", "non-contiguous",
                                out diagnostic, TribesDiagnosticCode.MalformedHeader);
                        hasImageData = true;
                    }
                    else if (type == "IEND")
                    {
                        if (length != 0 || !hasImageData)
                            return Fail(snapshot, offset, "png.IEND",
                                "empty IEND after IDAT", Number(length),
                                out diagnostic, TribesDiagnosticCode.MalformedHeader);
                        hasEnd = true;
                    }
                    else if (type == "tEXt")
                    {
                        // Starsiege: Tribes stores bitmap draw behavior in a
                        // small, decimal PNG text field. Malformed or unrelated
                        // ancillary text remains inert, matching the native
                        // loader.
                        if (length < 64)
                        {
                            byte[] text = chunk.ReadBytes(
                                0, length, "png.tEXt");
                            int separator = Array.IndexOf(text, (byte)0);
                            if (separator == 11 &&
                                Encoding.ASCII.GetString(
                                    text, 0, separator) == "tribes_attr" &&
                                uint.TryParse(
                                    Encoding.ASCII.GetString(
                                        text, separator + 1,
                                        text.Length - separator - 1),
                                    NumberStyles.None,
                                    CultureInfo.InvariantCulture,
                                    out uint parsedAttributes))
                                rawAttributes = parsedAttributes & 0x3fu;
                        }
                        if (hasImageData)
                            imageDataEnded = true;
                    }
                    else
                    {
                        if (hasImageData)
                            imageDataEnded = true;
                        if ((type[0] & 0x20) == 0)
                            return Fail(snapshot, offset + 4, "png.criticalChunk",
                                "IHDR, PLTE, IDAT, or IEND", type,
                                out diagnostic,
                                TribesDiagnosticCode.ArchiveUnsupported);
                    }

                    offset = checked(dataOffset + length + 4);
                    if (hasEnd)
                        break;
                }
                if (!hasEnd || offset != reader.Length)
                    return Fail(snapshot, offset, "png.length",
                        "exact IEND termination", Number(reader.Length - offset),
                        out diagnostic, TribesDiagnosticCode.MalformedHeader);
                if (headerColorType == 3 && !hasPalette)
                    return Fail(snapshot, 8, "png.PLTE",
                        "palette for indexed PNG", "missing", out diagnostic,
                        TribesDiagnosticCode.ResourceMissing);

                image = new TribesPngImage(
                    width, height, rawAttributes, snapshot.ToArray());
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
                return Fail(snapshot, 0, "pngLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        public static bool TryReadBitmapArray(
            Stream stream,
            string logicalPath,
            out TribesBitmapArray array,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            array = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (reader.ReadAscii(0, 4, "magic") != "PBMA")
                    return Fail(snapshot, 0, "magic", "PBMA", "mismatch",
                        out diagnostic);
                byte[] headerData = reader.ReadBytes(4, 16, "headerData");
                int count = reader.ReadInt32LittleEndian(20, "bitmapCount");
                if (count <= 0 ||
                    count > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, 20, "bitmapCount",
                        "positive bounded count", Number(count), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                int minimumBytes = reader.CheckedByteCount(
                    count, 8, "bitmapCount");
                if (minimumBytes > reader.Length - 24)
                    return Fail(snapshot, 24, "bitmapCount",
                        "at least one PBMP header per declared item",
                        Number(reader.Length - 24), out diagnostic,
                        TribesDiagnosticCode.UnexpectedEnd);

                var bitmaps = new TribesBitmap[count];
                int offset = 24;
                for (int index = 0; index < count; index++)
                {
                    if (reader.ReadAscii(offset, 4, "bitmapMagic") != "PBMP")
                        return Fail(snapshot, offset, "bitmapMagic", "PBMP",
                            "mismatch", out diagnostic);
                    if (!TryFindPbmpEnd(snapshot, reader, offset,
                            out int end, out diagnostic))
                        return false;
                    byte[] bytes = reader.ReadBytes(
                        offset, checked(end - offset), "bitmap");
                    using (var bitmapStream = new MemoryStream(bytes, false))
                    {
                        if (!TryReadBitmap(
                                bitmapStream, logicalPath, out bitmaps[index],
                                out TribesDiagnostic nested, snapshot.Limits))
                        {
                            diagnostic = RebaseBitmapDiagnostic(
                                snapshot, offset, index, nested);
                            return false;
                        }
                    }
                    offset = end;
                }
                if (offset != reader.Length)
                    return Fail(snapshot, offset, "bitmapCount",
                        "exact array item count", "trailing PBMP data",
                        out diagnostic, TribesDiagnosticCode.MalformedHeader);

                array = new TribesBitmapArray(headerData, bitmaps);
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
                return Fail(snapshot, 0, "bitmapArrayLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        public static bool TryReadMaterialList(
            Stream stream,
            string logicalPath,
            out TribesMaterialList materialList,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            materialList = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                if (!TryReadPersistentHeader(snapshot, reader,
                    out string className, out int version, out int bodyOffset,
                    out diagnostic))
                    return false;
                if (className != "TS::MaterialList")
                    return Fail(snapshot, 10, "className", "TS::MaterialList",
                        className, out diagnostic);
                int recordBytes;
                switch (version)
                {
                    case 2: recordBytes = 48; break;
                    case 3: recordBytes = 60; break;
                    case 4: recordBytes = 64; break;
                    default:
                        return Fail(snapshot, bodyOffset - 4, "version", "2..4",
                            Number(version), out diagnostic,
                            TribesDiagnosticCode.UnsupportedVersion);
                }

                int detailCount = reader.ReadInt32LittleEndian(
                    bodyOffset, "detailCount");
                int materialCount = reader.ReadInt32LittleEndian(
                    bodyOffset + 4, "materialCount");
                if (detailCount <= 0 || materialCount < 0 ||
                    detailCount > snapshot.Limits.MaximumCollectionCount ||
                    materialCount > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, bodyOffset, "materialCounts",
                        "positive details and nonnegative materials",
                        detailCount + "/" + materialCount, out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                long flatCount = checked((long)detailCount * materialCount);
                int recordsLength = reader.CheckedByteCount(
                    flatCount, recordBytes, "materials");
                int recordsOffset = checked(bodyOffset + 8);
                if (checked(recordsOffset + recordsLength) != reader.Length)
                    return Fail(snapshot, recordsOffset, "materialBytes",
                        Number(recordsLength), Number(reader.Length - recordsOffset),
                        out diagnostic);

                var materials = new TribesMaterial[(int)flatCount];
                for (int index = 0; index < materials.Length; index++)
                {
                    int offset = checked(recordsOffset + index * recordBytes);
                    float alpha = reader.ReadSingleLittleEndian(offset + 4, "alpha");
                    float? elasticity = null;
                    float? friction = null;
                    int? type = null;
                    bool? useDefault = null;
                    if (!Finite(alpha))
                        return InvalidFloat(snapshot, offset + 4, "alpha",
                            out diagnostic);
                    if (version >= 3)
                    {
                        type = reader.ReadInt32LittleEndian(offset + 48, "type");
                        elasticity = reader.ReadSingleLittleEndian(
                            offset + 52, "elasticity");
                        friction = reader.ReadSingleLittleEndian(
                            offset + 56, "friction");
                        if (!Finite(elasticity.Value) || !Finite(friction.Value))
                            return InvalidFloat(snapshot, offset + 52,
                                "materialPhysics", out diagnostic);
                    }
                    if (version == 4)
                    {
                        uint rawDefault = reader.ReadUInt32LittleEndian(
                            offset + 60, "useDefaultProperties");
                        if (rawDefault > 1)
                            return Fail(snapshot, offset + 60,
                                "useDefaultProperties", "0 or 1",
                                Number(rawDefault), out diagnostic);
                        useDefault = rawDefault != 0;
                    }

                    if (!TryReadFixedPath(snapshot, reader, offset + 16, 32,
                            out string texturePath, out diagnostic))
                        return false;
                    materials[index] = new TribesMaterial(
                        index / materialCount,
                        materialCount == 0 ? 0 : index % materialCount,
                        reader.ReadInt32LittleEndian(offset, "flags"),
                        alpha,
                        reader.ReadInt32LittleEndian(offset + 8, "paletteIndex"),
                        new TribesColor32(
                            reader.ReadByte(offset + 12, "color.red"),
                            reader.ReadByte(offset + 13, "color.green"),
                            reader.ReadByte(offset + 14, "color.blue"),
                            reader.ReadByte(offset + 15, "color.flags")),
                        texturePath,
                        type,
                        elasticity,
                        friction,
                        useDefault);
                }

                materialList = new TribesMaterialList(
                    version, detailCount, materialCount, materials);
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
                return Fail(snapshot, 0, "materialLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        public static bool TryReadIfl(
            Stream stream,
            string logicalPath,
            out TribesIflAnimation animation,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            animation = null;
            if (!TrySnapshot(stream, logicalPath, limits,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            byte[] bytes = snapshot.ToArray();
            for (int index = 0; index < bytes.Length; index++)
            {
                byte value = bytes[index];
                if (value != 9 && value != 10 && value != 13 &&
                    (value < 0x20 || value > 0x7e))
                    return Fail(snapshot, index, "iflEncoding",
                        "printable ASCII text", value.ToString("x2"),
                        out diagnostic, TribesDiagnosticCode.InvalidEncoding);
            }

            string[] lines = Encoding.ASCII.GetString(bytes)
                .Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var frames = new List<TribesIflFrame>();
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex].Trim();
                if (line.Length == 0)
                    continue;
                string[] tokens = line.Split(
                    (char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 1 || tokens.Length > 2)
                    return Fail(snapshot, lineIndex, "iflLine",
                        "texturePath [holdCount]", line, out diagnostic);
                if (!TribesResourcePath.TryCanonicalize(
                    tokens[0], out string texturePath, out diagnostic))
                    return false;
                int holdCount = 1;
                if (tokens.Length == 2 &&
                    (!int.TryParse(tokens[1], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out holdCount) ||
                     holdCount > snapshot.Limits.MaximumCollectionCount))
                    return Fail(snapshot, lineIndex, "holdCount",
                        "bounded integer", tokens[1], out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                if (holdCount < 1)
                    holdCount = 1;
                frames.Add(new TribesIflFrame(texturePath, holdCount));
                if (frames.Count > 100 ||
                    frames.Count > snapshot.Limits.MaximumCollectionCount)
                    return Fail(snapshot, lineIndex, "iflFrames", "1..100",
                        Number(frames.Count), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
            }
            if (frames.Count == 0)
                return Fail(snapshot, 0, "iflFrames", "1..100", "0",
                    out diagnostic, TribesDiagnosticCode.CountOutOfRange);
            animation = new TribesIflAnimation(frames.ToArray());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static uint ReadUInt32BigEndian(
            TribesBoundedReader reader, int offset, string field) =>
            unchecked((uint)(
                reader.ReadByte(offset, field) << 24 |
                reader.ReadByte(offset + 1, field) << 16 |
                reader.ReadByte(offset + 2, field) << 8 |
                reader.ReadByte(offset + 3, field)));

        private static bool ValidPngBitDepth(byte bitDepth, byte colorType)
        {
            switch (colorType)
            {
                case 0:
                    return bitDepth == 1 || bitDepth == 2 || bitDepth == 4 ||
                        bitDepth == 8 || bitDepth == 16;
                case 2:
                case 4:
                case 6:
                    return bitDepth == 8 || bitDepth == 16;
                case 3:
                    return bitDepth == 1 || bitDepth == 2 || bitDepth == 4 ||
                        bitDepth == 8;
                default:
                    return false;
            }
        }

        private static uint PngChunkCrc(
            string type, TribesBoundedReader data)
        {
            uint crc = uint.MaxValue;
            for (int index = 0; index < type.Length; index++)
                crc = UpdatePngCrc(crc, (byte)type[index]);
            for (int index = 0; index < data.Length; index++)
                crc = UpdatePngCrc(
                    crc, data.ReadByte(index, "png.chunkData"));
            return crc ^ uint.MaxValue;
        }

        private static uint UpdatePngCrc(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) == 0
                    ? crc >> 1
                    : 0xedb88320U ^ (crc >> 1);
            return crc;
        }

        private static bool TryReadPbmp(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            out TribesBitmap bitmap,
            out TribesDiagnostic diagnostic)
        {
            bitmap = null;
            reader.ReadUInt32LittleEndian(4, "declaredSize");
            int offset = 8;
            int? version = null;
            int width = 0;
            int height = 0;
            uint bitDepth = 0;
            uint flags = 0;
            int details = 1;
            uint? paletteIndex = null;
            byte[] data = null;
            bool hasDetails = false;
            bool hasPaletteIndex = false;
            while (offset < reader.Length)
            {
                string tag = reader.ReadAscii(offset, 4, "chunkTag");
                int size = reader.ReadInt32LittleEndian(offset + 4, "chunkSize");
                if (size < 0)
                    return Fail(snapshot, offset + 4, "chunkSize",
                        "nonnegative", Number(size), out diagnostic);
                int payload = checked(offset + 8);
                reader.ReadBytes(payload, size, tag);
                switch (tag)
                {
                    case "head":
                        if (version.HasValue)
                            return Duplicate(snapshot, offset, tag, out diagnostic);
                        if (size < 20)
                            return Fail(snapshot, offset + 4, "headSize", ">=20",
                                Number(size), out diagnostic);
                        version = reader.ReadInt32LittleEndian(payload, "version");
                        width = reader.ReadInt32LittleEndian(payload + 4, "width");
                        height = reader.ReadInt32LittleEndian(payload + 8, "height");
                        bitDepth = reader.ReadUInt32LittleEndian(
                            payload + 12, "bitDepth");
                        flags = reader.ReadUInt32LittleEndian(payload + 16, "flags");
                        break;
                    case "data":
                        if (data != null)
                            return Duplicate(snapshot, offset, tag, out diagnostic);
                        data = reader.ReadBytes(payload, size, "pixelData");
                        break;
                    case "DETL":
                        if (hasDetails)
                            return Duplicate(snapshot, offset, tag, out diagnostic);
                        if (size != 4)
                            return Fail(snapshot, offset + 4, "detailSize", "4",
                                Number(size), out diagnostic);
                        details = reader.ReadInt32LittleEndian(payload, "detailLevels");
                        hasDetails = true;
                        break;
                    case "PiDX":
                        if (hasPaletteIndex)
                            return Duplicate(snapshot, offset, tag, out diagnostic);
                        if (size != 4)
                            return Fail(snapshot, offset + 4, "paletteIndexSize", "4",
                                Number(size), out diagnostic);
                        paletteIndex = reader.ReadUInt32LittleEndian(
                            payload, "paletteIndex");
                        hasPaletteIndex = true;
                        break;
                }
                offset = checked(payload + size);
            }
            if (!version.HasValue || data == null || width <= 0 || height <= 0 ||
                width > snapshot.Limits.MaximumCollectionCount ||
                height > snapshot.Limits.MaximumCollectionCount ||
                details <= 0 || details > snapshot.Limits.MaximumCollectionCount)
                return Fail(snapshot, 0, "pbmp", "valid head/data/details",
                    "missing or invalid", out diagnostic);
            if (!TryPixelFormat(bitDepth, out TribesPixelFormat format,
                    out int bytesPerPixel))
                return Fail(snapshot, 20, "bitDepth", "8, 24, or 32",
                    Number(bitDepth), out diagnostic,
                    TribesDiagnosticCode.UnsupportedPixelFormat);
            if (details > 1 && format != TribesPixelFormat.Indexed8)
                return Fail(snapshot, 0, "detailLevels",
                    "one level for direct-color PBMP", Number(details),
                    out diagnostic, TribesDiagnosticCode.UnsupportedPixelFormat);
            if (details > 9)
                return Fail(snapshot, 0, "detailLevels", "1..9",
                    Number(details), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);

            var mipLevels = new TribesBitmapMipLevel[details];
            int dataOffset = 0;
            int levelWidth = width;
            int levelHeight = height;
            for (int level = 0; level < details; level++)
            {
                int storedBytes;
                byte[] pixels;
                if (details == 1)
                {
                    int packedRow = checked(levelWidth * bytesPerPixel);
                    int stride = checked((packedRow + 3) & ~3);
                    storedBytes = checked(stride * levelHeight);
                    if (data.Length != storedBytes)
                        return Fail(snapshot, 0, "pixelData",
                            Number(storedBytes), Number(data.Length),
                            out diagnostic, TribesDiagnosticCode.MalformedHeader);
                    pixels = CopyTightRows(
                        data, levelWidth, levelHeight, bytesPerPixel, false);
                }
                else
                {
                    storedBytes = checked(levelWidth * levelHeight);
                    if (storedBytes <= 0 || storedBytes > data.Length - dataOffset)
                        return Fail(snapshot, 0, "pixelData",
                            "complete tight mip chain", Number(data.Length),
                            out diagnostic, TribesDiagnosticCode.UnexpectedEnd);
                    pixels = new byte[storedBytes];
                    Buffer.BlockCopy(data, dataOffset, pixels, 0, storedBytes);
                }
                mipLevels[level] = new TribesBitmapMipLevel(
                    levelWidth, levelHeight, pixels);
                dataOffset = checked(dataOffset + storedBytes);
                if (level + 1 == details)
                    continue;
                // Non-square chains clamp the short side at 1 (stock 1.11 metal_16b.bmp: 16x64, 7 levels
                // down to 1x1), as Unity mips do; a level past 1x1 or an odd side above 1 is invalid.
                if ((levelWidth <= 1 && levelHeight <= 1) ||
                    (levelWidth > 1 && (levelWidth & 1) != 0) ||
                    (levelHeight > 1 && (levelHeight & 1) != 0))
                    return Fail(snapshot, 0, "detailLevels",
                        "successive half-sized levels, short side clamped at 1",
                        Number(details), out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);
                levelWidth = Math.Max(1, levelWidth / 2);
                levelHeight = Math.Max(1, levelHeight / 2);
            }
            int paddedDataOffset = checked((dataOffset + 3) & ~3);
            if (data.Length != dataOffset && data.Length != paddedDataOffset)
                return Fail(snapshot, 0, "pixelData", Number(dataOffset),
                    Number(data.Length), out diagnostic,
                    TribesDiagnosticCode.MalformedHeader);
            bitmap = new TribesBitmap(
                version.Value, width, height, format, flags, paletteIndex,
                Array.Empty<TribesColor32>(), mipLevels, Array.Empty<byte>());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryFindPbmpEnd(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int start,
            out int end,
            out TribesDiagnostic diagnostic)
        {
            int offset = checked(start + 8);
            while (offset < reader.Length)
            {
                string tag = reader.ReadAscii(offset, 4, "chunkTag");
                if (tag == "PBMP")
                {
                    end = offset;
                    diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                    return true;
                }
                int size = reader.ReadInt32LittleEndian(offset + 4, "chunkSize");
                if (size < 0)
                {
                    end = 0;
                    return Fail(snapshot, offset + 4, "chunkSize",
                        "nonnegative", Number(size), out diagnostic);
                }
                int payload = checked(offset + 8);
                reader.ReadBytes(payload, size, tag);
                offset = checked(payload + size);
            }
            end = offset;
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static TribesDiagnostic RebaseBitmapDiagnostic(
            TribesInputSnapshot snapshot,
            int offset,
            int index,
            TribesDiagnostic nested) =>
            new TribesDiagnostic(
                nested.Code,
                snapshot.LogicalPath,
                checked(offset + nested.Offset),
                "bitmaps[" + Number(index) + "]." + nested.Field,
                nested.Expected,
                nested.Actual);

        private static bool TryReadDib(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            out TribesBitmap bitmap,
            out TribesDiagnostic diagnostic)
        {
            bitmap = null;
            int width = reader.ReadInt32LittleEndian(4, "width");
            int signedHeight = reader.ReadInt32LittleEndian(8, "height");
            ushort planes = reader.ReadUInt16LittleEndian(12, "planes");
            ushort bitDepth = reader.ReadUInt16LittleEndian(14, "bitDepth");
            uint compression = reader.ReadUInt32LittleEndian(16, "compression");
            uint imageSize = reader.ReadUInt32LittleEndian(20, "imageSize");
            uint colorsUsed = reader.ReadUInt32LittleEndian(32, "colorsUsed");
            if (width <= 0 || signedHeight == 0 || signedHeight == int.MinValue ||
                width > snapshot.Limits.MaximumCollectionCount ||
                Math.Abs((long)signedHeight) >
                    snapshot.Limits.MaximumCollectionCount ||
                planes != 1 || compression != 0)
                return Fail(snapshot, 4, "dibHeader",
                    "positive width, nonzero height, one plane, BI_RGB",
                    "invalid", out diagnostic);
            if (!TryPixelFormat(bitDepth, out TribesPixelFormat format,
                    out int bytesPerPixel))
                return Fail(snapshot, 14, "bitDepth", "8, 24, or 32",
                    Number(bitDepth), out diagnostic,
                    TribesDiagnosticCode.UnsupportedPixelFormat);
            int height = Math.Abs(signedHeight);
            int colorCount = bitDepth == 8
                ? checked((int)(colorsUsed == 0 ? 256u : colorsUsed))
                : checked((int)colorsUsed);
            if (colorCount < 0 || colorCount > 256 ||
                (bitDepth != 8 && colorCount != 0))
                return Fail(snapshot, 32, "colorsUsed", "valid color table",
                    Number(colorCount), out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            int paletteBytes = checked(colorCount * 4);
            int pixelOffset = checked(40 + paletteBytes);
            reader.ReadBytes(40, paletteBytes, "colorTable");
            int packedRow = checked(width * bytesPerPixel);
            int stride = checked((packedRow + 3) & ~3);
            int required = checked(stride * height);
            reader.ReadBytes(pixelOffset, required, "pixels");
            if (imageSize != 0 && imageSize != required)
                return Fail(snapshot, 20, "imageSize", Number(required),
                    Number(imageSize), out diagnostic);
            if (checked(pixelOffset + required) != reader.Length)
                return Fail(snapshot, pixelOffset + required, "dibLength",
                    Number(pixelOffset + required), Number(reader.Length),
                    out diagnostic);

            var palette = new TribesColor32[colorCount];
            for (int index = 0; index < colorCount; index++)
            {
                int offset = checked(40 + index * 4);
                palette[index] = new TribesColor32(
                    reader.ReadByte(offset + 2, "palette.red"),
                    reader.ReadByte(offset + 1, "palette.green"),
                    reader.ReadByte(offset, "palette.blue"),
                    reader.ReadByte(offset + 3, "palette.flags"));
            }
            byte[] raw = reader.ReadBytes(pixelOffset, required, "pixels");
            bitmap = new TribesBitmap(
                40, width, height, format, 0, null, palette,
                new[]
                {
                    new TribesBitmapMipLevel(width, height,
                        CopyTightRows(raw, width, height, bytesPerPixel,
                            signedHeight > 0)),
                },
                Array.Empty<byte>());
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static byte[] CopyTightRows(
            byte[] source,
            int width,
            int height,
            int bytesPerPixel,
            bool flipVertical)
        {
            int packedRow = checked(width * bytesPerPixel);
            int stride = checked((packedRow + 3) & ~3);
            var pixels = new byte[checked(packedRow * height)];
            for (int row = 0; row < height; row++)
            {
                int sourceRow = flipVertical ? height - 1 - row : row;
                Buffer.BlockCopy(source, sourceRow * stride,
                    pixels, row * packedRow, packedRow);
            }
            return pixels;
        }

        private static bool TryPixelFormat(
            uint bitDepth,
            out TribesPixelFormat format,
            out int bytesPerPixel)
        {
            switch (bitDepth)
            {
                case 8:
                    format = TribesPixelFormat.Indexed8;
                    bytesPerPixel = 1;
                    return true;
                case 24:
                    format = TribesPixelFormat.Bgr24;
                    bytesPerPixel = 3;
                    return true;
                case 32:
                    format = TribesPixelFormat.Bgra32;
                    bytesPerPixel = 4;
                    return true;
                default:
                    format = default(TribesPixelFormat);
                    bytesPerPixel = 0;
                    return false;
            }
        }

        private static bool TryReadPersistentHeader(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            out string className,
            out int version,
            out int bodyOffset,
            out TribesDiagnostic diagnostic)
        {
            className = string.Empty;
            version = 0;
            bodyOffset = 0;
            if (reader.ReadAscii(0, 4, "magic") != "PERS")
                return Fail(snapshot, 0, "magic", "PERS", "mismatch",
                    out diagnostic);
            int declared = reader.ReadInt32LittleEndian(4, "persistentLength");
            if (declared != reader.Length - 8)
                return Fail(snapshot, 4, "persistentLength",
                    Number(reader.Length - 8), Number(declared), out diagnostic);
            int nameLength = reader.ReadInt16LittleEndian(8, "classNameLength");
            if (nameLength <= 0 || nameLength > reader.MaximumStringBytes)
                return Fail(snapshot, 8, "classNameLength", "bounded positive",
                    Number(nameLength), out diagnostic,
                    TribesDiagnosticCode.LengthOutOfRange);
            className = reader.ReadAscii(10, nameLength, "className");
            int terminatorBytes = nameLength < 16 ? 1 : 0;
            if (terminatorBytes != 0 &&
                reader.ReadByte(10 + nameLength, "classNameTerminator") != 0)
                return Fail(snapshot, 10 + nameLength, "classNameTerminator",
                    "zero", "nonzero", out diagnostic);
            int versionOffset = checked(10 + nameLength + terminatorBytes);
            version = reader.ReadInt32LittleEndian(versionOffset, "version");
            bodyOffset = checked(versionOffset + 4);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryReadFixedPath(
            TribesInputSnapshot snapshot,
            TribesBoundedReader reader,
            int offset,
            int length,
            out string canonical,
            out TribesDiagnostic diagnostic)
        {
            canonical = string.Empty;
            byte[] bytes = reader.ReadBytes(offset, length, "texturePath");
            int terminator = Array.IndexOf(bytes, (byte)0);
            int count = terminator < 0 ? bytes.Length : terminator;
            for (int index = 0; index < count; index++)
            {
                if (bytes[index] < 0x20 || bytes[index] > 0x7e)
                    return Fail(snapshot, offset + index, "texturePath",
                        "printable ASCII", bytes[index].ToString("x2"),
                        out diagnostic, TribesDiagnosticCode.InvalidEncoding);
            }
            if (count == 0)
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            return TribesResourcePath.TryCanonicalize(
                Encoding.ASCII.GetString(bytes, 0, count),
                out canonical, out diagnostic);
        }

        private static bool TrySnapshot(
            Stream stream,
            string logicalPath,
            TribesReadLimits limits,
            out TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic) =>
            TribesInputSnapshot.TryCreate(
                stream, logicalPath, limits, out snapshot, out diagnostic);

        private static bool Duplicate(
            TribesInputSnapshot snapshot,
            int offset,
            string tag,
            out TribesDiagnostic diagnostic) =>
            Fail(snapshot, offset, "chunk", "unique " + tag, "duplicate",
                out diagnostic, TribesDiagnosticCode.DuplicateChunk);

        private static bool InvalidFloat(
            TribesInputSnapshot snapshot,
            int offset,
            string field,
            out TribesDiagnostic diagnostic) =>
            Fail(snapshot, offset, field, "finite single", "non-finite",
                out diagnostic);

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
