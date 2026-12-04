using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesReadLimits
    {
        public const long DefaultMaximumInputBytes = 512L * 1024L * 1024L;
        public const int DefaultMaximumStringBytes = 4096;
        public const int DefaultMaximumCollectionCount = 1_000_000;
        public const int DefaultMaximumDepth = 128;

        public TribesReadLimits(
            long maximumInputBytes = DefaultMaximumInputBytes,
            int maximumStringBytes = DefaultMaximumStringBytes,
            int maximumCollectionCount = DefaultMaximumCollectionCount,
            int maximumDepth = DefaultMaximumDepth)
        {
            if (maximumInputBytes <= 0)
                throw new ArgumentOutOfRangeException(nameof(maximumInputBytes));
            if (maximumStringBytes <= 0)
                throw new ArgumentOutOfRangeException(nameof(maximumStringBytes));
            if (maximumCollectionCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(maximumCollectionCount));
            if (maximumDepth <= 0)
                throw new ArgumentOutOfRangeException(nameof(maximumDepth));

            MaximumInputBytes = maximumInputBytes;
            MaximumStringBytes = maximumStringBytes;
            MaximumCollectionCount = maximumCollectionCount;
            MaximumDepth = maximumDepth;
        }

        public long MaximumInputBytes { get; }
        public int MaximumStringBytes { get; }
        public int MaximumCollectionCount { get; }
        public int MaximumDepth { get; }

        public static TribesReadLimits Default { get; } = new TribesReadLimits();
    }

    public enum TribesDiagnosticCode
    {
        None = 0,
        InvalidArgument,
        InvalidLogicalPath,
        StreamNotReadable,
        InputTooLarge,
        UnexpectedEnd,
        OffsetOutOfRange,
        LengthOutOfRange,
        CountOutOfRange,
        DepthLimitExceeded,
        MalformedHeader,
        InvalidMount,
        DuplicateMount,
        MountUnavailable,
        UnsafeFileSystemEntry,
        IndexedFileLimitExceeded,
        AggregateByteLimitExceeded,
        CanonicalPathCollision,
        ArchiveInvalid,
        ArchiveUnsupported,
        UnsupportedCompression,
        ResourceMissing,
        ResourceReadFailed,
        ObjectDisposed,
        UnsupportedVersion,
        UnsupportedPixelFormat,
        DuplicateChunk,
        InvalidEncoding,
        DependencyCountLimitExceeded,
        DuplicateIdentifier,
        SourceIdentityMismatch,
        UnsupportedTransform,
    }

    public sealed class TribesDiagnostic
    {
        private const int FieldBytes = 128;

        public TribesDiagnostic(
            TribesDiagnosticCode code,
            string logicalPath = "",
            long offset = 0,
            string field = "",
            string expected = "",
            string actual = "")
        {
            Code = code;
            LogicalPath = Bound(logicalPath);
            Offset = offset < 0 ? 0 : offset;
            Field = Bound(field);
            Expected = Bound(expected);
            Actual = Bound(actual);
        }

        public TribesDiagnosticCode Code { get; }
        public string LogicalPath { get; }
        public long Offset { get; }
        public string Field { get; }
        public string Expected { get; }
        public string Actual { get; }
        public bool IsFailure => Code != TribesDiagnosticCode.None;

        public override string ToString()
        {
            return Code + " path=" + LogicalPath + " offset=" +
                Offset.ToString(CultureInfo.InvariantCulture) +
                " field=" + Field + " expected=" + Expected +
                " actual=" + Actual;
        }

        private static string Bound(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var builder = new StringBuilder(Math.Min(value.Length, FieldBytes));
            for (int index = 0; index < value.Length && builder.Length < FieldBytes;
                index++)
            {
                char character = value[index];
                builder.Append(character >= 0x20 && character <= 0x7e
                    ? character
                    : '?');
            }
            return builder.ToString();
        }
    }

    public sealed class TribesFormatException : IOException
    {
        public TribesFormatException(TribesDiagnostic diagnostic)
            : base((diagnostic ?? throw new ArgumentNullException(
                nameof(diagnostic))).ToString())
        {
            Diagnostic = diagnostic;
        }

        public TribesDiagnostic Diagnostic { get; }
    }

    public enum TribesFormatKind
    {
        Unknown = 0,
        Volume,
        ZipArchive,
        TerrainIndex,
        TerrainBlock,
        Bitmap,
        Palette,
        MaterialList,
        Shape,
        PersistentObject,
        MissionGraph,
        InteriorManifest,
        InteriorGeometry,
        InteriorLighting,
    }

    public sealed class TribesProbeReport : IEquatable<TribesProbeReport>
    {
        internal TribesProbeReport(
            string logicalPath,
            long byteLength,
            string sha256,
            string magic,
            TribesFormatKind kind,
            string className,
            int? version)
        {
            LogicalPath = logicalPath;
            ByteLength = byteLength;
            Sha256 = sha256;
            Magic = magic;
            Kind = kind;
            ClassName = className ?? string.Empty;
            Version = version;
        }

        public string LogicalPath { get; }
        public long ByteLength { get; }
        public string Sha256 { get; }
        public string Magic { get; }
        public TribesFormatKind Kind { get; }
        public string ClassName { get; }
        public int? Version { get; }

        public bool Equals(TribesProbeReport other)
        {
            return other != null &&
                string.Equals(LogicalPath, other.LogicalPath,
                    StringComparison.Ordinal) &&
                ByteLength == other.ByteLength &&
                string.Equals(Sha256, other.Sha256, StringComparison.Ordinal) &&
                string.Equals(Magic, other.Magic, StringComparison.Ordinal) &&
                Kind == other.Kind &&
                string.Equals(ClassName, other.ClassName,
                    StringComparison.Ordinal) &&
                Version == other.Version;
        }

        public override bool Equals(object obj) => Equals(obj as TribesProbeReport);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + LogicalPath.GetHashCode();
                hash = hash * 31 + ByteLength.GetHashCode();
                hash = hash * 31 + Sha256.GetHashCode();
                hash = hash * 31 + Magic.GetHashCode();
                hash = hash * 31 + Kind.GetHashCode();
                hash = hash * 31 + ClassName.GetHashCode();
                hash = hash * 31 + Version.GetHashCode();
                return hash;
            }
        }

        public string ToCanonicalJson()
        {
            return "{" +
                "\"logicalPath\":\"" + Escape(LogicalPath) + "\"," +
                "\"byteLength\":" +
                    ByteLength.ToString(CultureInfo.InvariantCulture) + "," +
                "\"sha256\":\"" + Sha256 + "\"," +
                "\"magic\":\"" + Escape(Magic) + "\"," +
                "\"kind\":\"" + Kind + "\"," +
                "\"className\":\"" + Escape(ClassName) + "\"," +
                "\"version\":" + (Version.HasValue
                    ? Version.Value.ToString(CultureInfo.InvariantCulture)
                    : "null") + "}";
        }

        private static string Escape(string value)
        {
            var builder = new StringBuilder(value.Length);
            foreach (char character in value)
            {
                switch (character)
                {
                    case '\\': builder.Append("\\\\"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (character < 0x20)
                            builder.Append("\\u").Append(((int)character)
                                .ToString("x4"));
                        else
                            builder.Append(character);
                        break;
                }
            }
            return builder.ToString();
        }
    }

    public sealed class TribesInputSnapshot
    {
        private readonly byte[] _bytes;

        private TribesInputSnapshot(
            string logicalPath,
            byte[] bytes,
            string sha256,
            TribesReadLimits limits)
        {
            LogicalPath = logicalPath;
            _bytes = bytes;
            Sha256 = sha256;
            Limits = limits;
        }

        public string LogicalPath { get; }
        public long ByteLength => _bytes.LongLength;
        public string Sha256 { get; }
        public TribesReadLimits Limits { get; }

        public TribesBoundedReader OpenReader()
        {
            return new TribesBoundedReader(
                _bytes, 0, _bytes.Length, 0, LogicalPath, Limits);
        }

        public byte[] ToArray() => (byte[])_bytes.Clone();

        public static bool TryCreate(
            Stream stream,
            string logicalPath,
            TribesReadLimits limits,
            out TribesInputSnapshot snapshot,
            out TribesDiagnostic diagnostic)
        {
            snapshot = null;
            limits = limits ?? TribesReadLimits.Default;
            if (!TribesResourcePath.TryCanonicalize(
                    logicalPath, out string canonicalPath, out diagnostic))
                return false;
            if (stream == null || !stream.CanRead)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.StreamNotReadable, canonicalPath,
                    0, "stream", "readable", stream == null ? "null" : "closed");
                return false;
            }

            long originalPosition = 0;
            try
            {
                if (stream.CanSeek)
                {
                    originalPosition = stream.Position;
                    if (stream.Length < 0 || stream.Length > limits.MaximumInputBytes)
                    {
                        diagnostic = new TribesDiagnostic(
                            TribesDiagnosticCode.InputTooLarge, canonicalPath,
                            0, "inputBytes", "0.." + limits.MaximumInputBytes,
                            stream.Length.ToString(CultureInfo.InvariantCulture));
                        return false;
                    }
                    stream.Position = 0;
                }

                using (var output = new MemoryStream())
                {
                    var buffer = new byte[64 * 1024];
                    long total = 0;
                    while (true)
                    {
                        int read = stream.Read(buffer, 0, buffer.Length);
                        if (read == 0)
                            break;
                        total = checked(total + read);
                        if (total > limits.MaximumInputBytes)
                        {
                            diagnostic = new TribesDiagnostic(
                                TribesDiagnosticCode.InputTooLarge,
                                canonicalPath, total, "inputBytes",
                                "0.." + limits.MaximumInputBytes,
                                total.ToString(CultureInfo.InvariantCulture));
                            return false;
                        }
                        output.Write(buffer, 0, read);
                    }

                    byte[] bytes = output.ToArray();
                    using (SHA256 sha = SHA256.Create())
                    {
                        string hash = ToLowerHex(sha.ComputeHash(bytes));
                        snapshot = new TribesInputSnapshot(
                            canonicalPath, bytes, hash, limits);
                    }
                }
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is NotSupportedException ||
                exception is ObjectDisposedException ||
                exception is OverflowException)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.StreamNotReadable, canonicalPath,
                    0, "stream", "bounded readable input", "read failed");
                return false;
            }
            finally
            {
                if (stream.CanSeek)
                {
                    try { stream.Position = originalPosition; }
                    catch (Exception) { }
                }
            }

            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static string ToLowerHex(byte[] bytes)
        {
            const string hex = "0123456789abcdef";
            var characters = new char[bytes.Length * 2];
            for (int index = 0; index < bytes.Length; index++)
            {
                characters[index * 2] = hex[bytes[index] >> 4];
                characters[index * 2 + 1] = hex[bytes[index] & 0x0f];
            }
            return new string(characters);
        }
    }
}
