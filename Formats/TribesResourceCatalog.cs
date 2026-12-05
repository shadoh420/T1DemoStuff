using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public interface ITribesResourceSource
    {
        bool TryRead(
            string logicalPath,
            out TribesSelectedResource resource,
            out TribesDiagnostic diagnostic);
    }

    public enum TribesMountKind
    {
        LooseDirectory = 0,
        Pvol = 1,
        Zip = 2,
    }

    public sealed class TribesMountDefinition
    {
        public TribesMountDefinition(
            string mountId,
            int ordinal,
            TribesMountKind kind,
            string physicalPath)
        {
            MountId = mountId;
            Ordinal = ordinal;
            Kind = kind;
            PhysicalPath = physicalPath;
        }

        public TribesMountDefinition(
            string mountId,
            int ordinal,
            TribesMountKind kind,
            byte[] sourceBytes)
        {
            MountId = mountId;
            Ordinal = ordinal;
            Kind = kind;
            PhysicalPath = null;
            SourceBytes = sourceBytes;
        }

        public string MountId { get; }
        public int Ordinal { get; }
        public TribesMountKind Kind { get; }
        public string PhysicalPath { get; }
        public byte[] SourceBytes { get; }
    }

    public sealed class TribesMountIdentity
    {
        private readonly byte[] _sourceBytes;
        private string _sourceSha256;

        internal TribesMountIdentity(
            string mountId,
            int ordinal,
            TribesMountKind kind,
            int resourceCount,
            long sourceByteLength,
            string sourceSha256)
        {
            MountId = mountId;
            Ordinal = ordinal;
            Kind = kind;
            ResourceCount = resourceCount;
            SourceByteLength = sourceByteLength;
            _sourceSha256 = sourceSha256;
        }

        internal TribesMountIdentity(
            string mountId,
            int ordinal,
            TribesMountKind kind,
            int resourceCount,
            byte[] sourceBytes)
        {
            MountId = mountId;
            Ordinal = ordinal;
            Kind = kind;
            ResourceCount = resourceCount;
            SourceByteLength = sourceBytes.LongLength;
            _sourceBytes = sourceBytes;
        }

        public string MountId { get; }
        public int Ordinal { get; }
        public TribesMountKind Kind { get; }
        public int ResourceCount { get; }
        public long SourceByteLength { get; }
        public string SourceSha256 =>
            _sourceSha256 ??= TribesHash.Compute(_sourceBytes);
    }

    public sealed class TribesSelectedResource
    {
        private readonly byte[] _bytes;
        private string _sha256;

        public TribesSelectedResource(
            string mountId,
            int mountOrdinal,
            string logicalPath,
            byte[] bytes)
        {
            if (string.IsNullOrWhiteSpace(mountId))
                throw new ArgumentException(
                    "A mount identifier is required.", nameof(mountId));
            if (mountOrdinal < 0)
                throw new ArgumentOutOfRangeException(nameof(mountOrdinal));
            if (!TribesResourcePath.TryCanonicalize(
                    logicalPath, out string canonical, out _) ||
                !string.Equals(logicalPath, canonical, StringComparison.Ordinal))
                throw new ArgumentException(
                    "The resource path must already be canonical.",
                    nameof(logicalPath));
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));
            MountId = mountId;
            MountOrdinal = mountOrdinal;
            LogicalPath = canonical;
            _bytes = (byte[])bytes.Clone();
        }

        public string MountId { get; }
        public int MountOrdinal { get; }
        public string LogicalPath { get; }
        public long ByteLength => _bytes.LongLength;
        public string Sha256 => _sha256 ??= TribesHash.Compute(_bytes);
        public byte[] ToArray() => (byte[])_bytes.Clone();
    }

    public sealed class TribesResourceCatalog :
        ITribesResourceSource,
        IDisposable
    {
        public const int MaximumMounts = 32;
        public const int MaximumIndexedFiles = 16384;
        public const int MaximumArchiveEntries = 32768;
        public const long MaximumAggregateSourceBytes =
            TribesReadLimits.DefaultMaximumInputBytes;

        private List<FrozenMount> _mounts;
        private const long MaximumCachedResourceBytes = 64L * 1024 * 1024;
        private readonly Dictionary<string, TribesSelectedResource> _readCache =
            new Dictionary<string, TribesSelectedResource>(StringComparer.Ordinal);
        private long _cachedResourceBytes;

        private string _catalogSha256;

        private TribesResourceCatalog(List<FrozenMount> mounts)
        {
            _mounts = mounts;
            Mounts = new ReadOnlyCollection<TribesMountIdentity>(
                mounts.Select(mount => mount.Identity).ToArray());
        }

        public IReadOnlyList<TribesMountIdentity> Mounts { get; }
        public string CatalogSha256 =>
            _catalogSha256 ??= ComputeCatalogHash(Mounts);
        public bool IsDisposed => _mounts == null;

        public static bool TryBuild(
            IEnumerable<TribesMountDefinition> definitions,
            out TribesResourceCatalog catalog,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            catalog = null;
            limits = limits ?? TribesReadLimits.Default;
            TribesMountDefinition[] supplied = definitions?.ToArray();
            if (supplied == null || supplied.Length == 0 ||
                supplied.Length > MaximumMounts || supplied.Any(item => item == null))
                return Fail(TribesDiagnosticCode.InvalidMount, "mounts",
                    "1.." + Number(MaximumMounts) + " explicit mounts", supplied == null ? "null" :
                    Number(supplied.Length), out diagnostic);

            TribesMountDefinition[] ordered = supplied
                .OrderBy(item => item.Ordinal).ToArray();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < ordered.Length; index++)
            {
                TribesMountDefinition definition = ordered[index];
                if (!ValidMountId(definition.MountId) ||
                    definition.Ordinal != index)
                {
                    return Fail(TribesDiagnosticCode.InvalidMount, "mount",
                        "printable ID and contiguous ordinal from zero",
                        definition.MountId ?? "null", out diagnostic);
                }
                if (!ids.Add(definition.MountId))
                    return Fail(TribesDiagnosticCode.DuplicateMount, "mountId",
                        "unique mount ID", definition.MountId, out diagnostic);
            }

            var mounts = new List<FrozenMount>(ordered.Length);
            int files = 0;
            long aggregate = 0;
            long aggregateLimit = Math.Min(
                MaximumAggregateSourceBytes, limits.MaximumInputBytes);
            foreach (TribesMountDefinition definition in ordered)
            {
                if (!FrozenMount.TryCreate(definition, limits,
                        out FrozenMount mount, out diagnostic))
                    return false;
                try
                {
                    files = checked(files + mount.Identity.ResourceCount);
                    aggregate = checked(aggregate + mount.Identity.SourceByteLength);
                }
                catch (OverflowException)
                {
                    return Fail(TribesDiagnosticCode.AggregateByteLimitExceeded,
                        "mountSources", "bounded aggregate", "overflow",
                        out diagnostic);
                }
                if (files > MaximumIndexedFiles ||
                    aggregate > aggregateLimit)
                {
                    return Fail(files > MaximumIndexedFiles
                            ? TribesDiagnosticCode.IndexedFileLimitExceeded
                            : TribesDiagnosticCode.AggregateByteLimitExceeded,
                        "mountSources", "bounded catalog",
                        files > MaximumIndexedFiles ? Number(files) :
                        Number(aggregate), out diagnostic);
                }
                mounts.Add(mount);
            }

            catalog = new TribesResourceCatalog(mounts);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public bool TryRead(
            string logicalPath,
            out TribesSelectedResource resource,
            out TribesDiagnostic diagnostic)
        {
            // Readers may share a frozen catalog; serialize publication and
            // disposal so a parallel first read cannot duplicate or lose it.
            lock (_readCache)
            {
                resource = null;
                if (_mounts == null)
                    return Fail(TribesDiagnosticCode.ObjectDisposed, "catalog",
                        "active catalog", "disposed", out diagnostic);
                if (!TribesResourcePath.TryCanonicalize(
                        logicalPath, out string canonical, out diagnostic))
                    return false;
                if (_readCache.TryGetValue(canonical, out resource))
                {
                    diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                    return true;
                }

                foreach (FrozenMount mount in _mounts)
                {
                    if (!mount.Contains(canonical))
                        continue;
                    if (!mount.TryRead(canonical, out byte[] bytes, out diagnostic))
                        return false;
                    resource = new TribesSelectedResource(
                        mount.Identity.MountId, mount.Identity.Ordinal,
                        canonical, bytes);
                    // Mounts already own frozen bytes; the selected resource is
                    // immutable and ToArray returns a copy. Keep repeated closure
                    // reads from reindexing/decompressing/hashing the same ZIP entry.
                    if (resource.ByteLength <= MaximumCachedResourceBytes - _cachedResourceBytes)
                    {
                        _readCache.Add(canonical, resource);
                        _cachedResourceBytes += resource.ByteLength;
                    }
                    diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                    return true;
                }
                return Fail(TribesDiagnosticCode.ResourceMissing, "logicalPath",
                    "resource in an explicit mount", canonical, out diagnostic,
                    canonical);
            }
        }

        // Every canonical path any mount holds, sorted; TryRead picks the owner.
        public IReadOnlyList<string> ListPaths()
        {
            lock (_readCache)
            {
                if (_mounts == null)
                    throw new ObjectDisposedException(nameof(TribesResourceCatalog));
                return _mounts.SelectMany(mount => mount.Paths)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(path => path, StringComparer.Ordinal).ToArray();
            }
        }

        public bool TryRequirePvolMount(
            string logicalPath,
            out TribesDiagnostic diagnostic)
        {
            if (!TryRead(logicalPath,
                    out TribesSelectedResource resource, out diagnostic))
                return false;

            foreach (TribesMountIdentity mount in Mounts)
            {
                if (mount.Kind == TribesMountKind.Pvol &&
                    mount.SourceByteLength == resource.ByteLength &&
                    string.Equals(mount.SourceSha256, resource.Sha256,
                        StringComparison.Ordinal))
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.None);
                    return true;
                }
            }

            return Fail(
                TribesDiagnosticCode.MountUnavailable,
                "mission.volumeMount",
                "explicit PVOL mount with matching frozen bytes",
                "sha256=" + resource.Sha256 + " bytes=" +
                    Number(resource.ByteLength),
                out diagnostic,
                resource.LogicalPath);
        }

        public bool TryRequireExportedArchiveMount(
            string logicalPath,
            out TribesSelectedResource resource,
            out TribesDiagnostic diagnostic)
        {
            if (!TryRead(logicalPath, out resource, out diagnostic))
            {
                if (diagnostic.Code != TribesDiagnosticCode.ResourceMissing ||
                    !logicalPath.EndsWith(
                        ".vol", StringComparison.OrdinalIgnoreCase))
                    return false;
                string zipPath = logicalPath.Substring(
                    0, logicalPath.Length - 4) + ".zip";
                if (!TryRead(zipPath, out resource, out diagnostic))
                    return false;
            }

            foreach (TribesMountIdentity mount in Mounts)
            {
                if ((mount.Kind == TribesMountKind.Pvol ||
                        mount.Kind == TribesMountKind.Zip) &&
                    mount.SourceByteLength == resource.ByteLength &&
                    string.Equals(mount.SourceSha256, resource.Sha256,
                        StringComparison.Ordinal))
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.None);
                    return true;
                }
            }

            return Fail(
                TribesDiagnosticCode.MountUnavailable,
                "mission.volumeMount",
                "explicit PVOL/ZIP mount with matching frozen bytes",
                "sha256=" + resource.Sha256 + " bytes=" +
                    Number(resource.ByteLength),
                out diagnostic,
                resource.LogicalPath);
        }

        public void Dispose()
        {
            lock (_readCache)
            {
                _readCache.Clear();
                _cachedResourceBytes = 0;
                if (_mounts != null)
                {
                    foreach (FrozenMount mount in _mounts)
                        mount.Dispose();
                    _mounts = null;
                }
            }
        }

        private static string ComputeCatalogHash(
            IReadOnlyList<TribesMountIdentity> mounts)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(1);
                writer.Write(mounts.Count);
                foreach (TribesMountIdentity mount in mounts)
                {
                    writer.Write(mount.MountId);
                    writer.Write(mount.Ordinal);
                    writer.Write((int)mount.Kind);
                    writer.Write(mount.ResourceCount);
                    writer.Write(mount.SourceByteLength);
                    writer.Write(mount.SourceSha256);
                }
                writer.Flush();
                return TribesHash.Compute(stream.ToArray());
            }
        }

        private static bool ValidMountId(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length <= 64 &&
                value.All(character => character >= 0x21 && character <= 0x7e);
        }

        internal static bool Fail(
            TribesDiagnosticCode code,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            string logicalPath = "")
        {
            diagnostic = new TribesDiagnostic(
                code, logicalPath, 0, field, expected, actual);
            return false;
        }

        private static string Number(long value) =>
            value.ToString(CultureInfo.InvariantCulture);
    }

    internal abstract class FrozenMount
    {
        protected FrozenMount(TribesMountIdentity identity)
        {
            Identity = identity;
        }

        internal TribesMountIdentity Identity { get; }
        internal abstract bool Contains(string canonicalPath);
        internal abstract IEnumerable<string> Paths { get; }
        internal abstract bool TryRead(
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic);
        internal virtual void Dispose() { }

        internal static bool TryCreate(
            TribesMountDefinition definition,
            TribesReadLimits limits,
            out FrozenMount mount,
            out TribesDiagnostic diagnostic)
        {
            mount = null;
            switch (definition.Kind)
            {
                case TribesMountKind.LooseDirectory:
                    return FrozenLooseMount.TryBuild(
                        definition, limits, out mount, out diagnostic);
                case TribesMountKind.Pvol:
                    return FrozenPvolMount.TryBuild(
                        definition, limits, out mount, out diagnostic);
                case TribesMountKind.Zip:
                    return FrozenZipMount.TryBuild(
                        definition, limits, out mount, out diagnostic);
                default:
                    return TribesResourceCatalog.Fail(
                        TribesDiagnosticCode.InvalidMount, "mountKind",
                        "LooseDirectory, Pvol, or Zip",
                        ((int)definition.Kind).ToString(
                            CultureInfo.InvariantCulture), out diagnostic);
            }
        }

        protected static bool TrySnapshotSource(
            TribesMountDefinition definition,
            TribesReadLimits limits,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            if (definition.SourceBytes != null)
            {
                long maximumBytes = Math.Min(limits.MaximumInputBytes,
                    TribesResourceCatalog.MaximumAggregateSourceBytes);
                if (definition.SourceBytes.LongLength > maximumBytes)
                {
                    bytes = null;
                    return TribesResourceCatalog.Fail(
                        TribesDiagnosticCode.InputTooLarge, "sourceBytes",
                        "bounded source", definition.SourceBytes.LongLength.ToString(
                            CultureInfo.InvariantCulture), out diagnostic);
                }
                bytes = definition.SourceBytes;
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            return TrySnapshotFile(definition.PhysicalPath, definition.MountId,
                limits, out _, out bytes, out diagnostic);
        }

        protected static bool TrySnapshotFile(
            string physicalPath,
            string mountId,
            TribesReadLimits limits,
            out string fullPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            fullPath = string.Empty;
            bytes = null;
            try
            {
                if (string.IsNullOrWhiteSpace(physicalPath) ||
                    !Path.IsPathRooted(physicalPath))
                    return Unavailable(mountId, out diagnostic);
                fullPath = Path.GetFullPath(physicalPath);
                if (!string.Equals(fullPath.TrimEnd(Path.DirectorySeparatorChar),
                    physicalPath.TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
                    return Unsafe(mountId, out diagnostic);
                var info = new FileInfo(fullPath);
                info.Refresh();
                if (!info.Exists || IsUnsafe(info.Attributes) ||
                    (info.Attributes & FileAttributes.Directory) != 0 ||
                    HasUnsafeParent(info.Directory))
                    return Unavailable(mountId, out diagnostic);
                long maximumBytes = Math.Min(limits.MaximumInputBytes,
                    TribesResourceCatalog.MaximumAggregateSourceBytes);
                if (info.Length > maximumBytes || info.Length > int.MaxValue)
                    return TribesResourceCatalog.Fail(
                        TribesDiagnosticCode.InputTooLarge, "sourceBytes",
                        "bounded source", info.Length.ToString(
                            CultureInfo.InvariantCulture), out diagnostic);
                bytes = File.ReadAllBytes(fullPath);
                info.Refresh();
                if (!info.Exists || IsUnsafe(info.Attributes) ||
                    info.Length != bytes.LongLength)
                    return Unsafe(mountId, out diagnostic);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (Exception exception) when (
                exception is ArgumentException || exception is NotSupportedException ||
                exception is PathTooLongException || exception is IOException ||
                exception is UnauthorizedAccessException)
            {
                return Unavailable(mountId, out diagnostic);
            }
        }

        protected static bool IsUnsafe(FileAttributes attributes) =>
            (attributes & (FileAttributes.ReparsePoint |
                FileAttributes.Device | FileAttributes.Offline)) != 0;

        protected static bool HasUnsafeParent(DirectoryInfo directory)
        {
            while (directory != null)
            {
                directory.Refresh();
                if (!directory.Exists || IsUnsafe(directory.Attributes))
                    return true;
                directory = directory.Parent;
            }
            return false;
        }

        protected static bool Unavailable(
            string mountId, out TribesDiagnostic diagnostic) =>
            TribesResourceCatalog.Fail(
                TribesDiagnosticCode.MountUnavailable, "physicalPath",
                "explicit available path", mountId ?? "null", out diagnostic);

        protected static bool Unsafe(
            string mountId, out TribesDiagnostic diagnostic) =>
            TribesResourceCatalog.Fail(
                TribesDiagnosticCode.UnsafeFileSystemEntry, "physicalPath",
                "regular non-aliased entry", mountId ?? "null", out diagnostic);
    }

    internal sealed class FrozenLooseMount : FrozenMount
    {
        private readonly Dictionary<string, byte[]> _files;

        private FrozenLooseMount(
            TribesMountIdentity identity,
            Dictionary<string, byte[]> files) : base(identity)
        {
            _files = files;
        }

        internal override bool Contains(string canonicalPath) =>
            _files.ContainsKey(canonicalPath);
        internal override IEnumerable<string> Paths => _files.Keys;

        internal override bool TryRead(
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            if (!_files.TryGetValue(canonicalPath, out byte[] stored))
            {
                bytes = null;
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ResourceMissing, "logicalPath",
                    "indexed resource", canonicalPath, out diagnostic,
                    canonicalPath);
            }
            bytes = (byte[])stored.Clone();
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        internal static bool TryBuild(
            TribesMountDefinition definition,
            TribesReadLimits limits,
            out FrozenMount mount,
            out TribesDiagnostic diagnostic)
        {
            mount = null;
            try
            {
                string supplied = definition.PhysicalPath;
                if (string.IsNullOrWhiteSpace(supplied) ||
                    !Path.IsPathRooted(supplied))
                    return Unavailable(definition.MountId, out diagnostic);
                string root = Path.GetFullPath(supplied)
                    .TrimEnd(Path.DirectorySeparatorChar);
                if (!string.Equals(root, supplied.TrimEnd(
                    Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                    return Unsafe(definition.MountId, out diagnostic);
                var rootInfo = new DirectoryInfo(root);
                rootInfo.Refresh();
                if (!rootInfo.Exists || IsUnsafe(rootInfo.Attributes) ||
                    HasUnsafeParent(rootInfo.Parent))
                    return Unavailable(definition.MountId, out diagnostic);

                var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                long total = 0;
                var pending = new Stack<DirectoryInfo>();
                pending.Push(rootInfo);
                while (pending.Count > 0)
                {
                    DirectoryInfo directory = pending.Pop();
                    foreach (DirectoryInfo child in directory.EnumerateDirectories())
                    {
                        if (IsUnsafe(child.Attributes))
                            return Unsafe(definition.MountId, out diagnostic);
                        pending.Push(child);
                    }
                    foreach (FileInfo info in directory.EnumerateFiles())
                    {
                        if (IsUnsafe(info.Attributes))
                            return Unsafe(definition.MountId, out diagnostic);
                        string relative = info.FullName.Substring(root.Length)
                            .TrimStart(Path.DirectorySeparatorChar,
                                Path.AltDirectorySeparatorChar);
                        if (!TribesResourcePath.TryCanonicalize(
                            relative, out string canonical, out diagnostic))
                            return false;
                        if (files.ContainsKey(canonical))
                            return TribesResourceCatalog.Fail(
                                TribesDiagnosticCode.CanonicalPathCollision,
                                "logicalPath", "case-insensitive unique path",
                                canonical, out diagnostic, canonical);
                        long maximumBytes = Math.Min(limits.MaximumInputBytes,
                            TribesResourceCatalog.MaximumAggregateSourceBytes);
                        if (info.Length > maximumBytes ||
                            info.Length > int.MaxValue)
                            return TribesResourceCatalog.Fail(
                                TribesDiagnosticCode.InputTooLarge, "resourceBytes",
                                "bounded resource", info.Length.ToString(
                                    CultureInfo.InvariantCulture), out diagnostic,
                                canonical);
                        byte[] bytes = File.ReadAllBytes(info.FullName);
                        info.Refresh();
                        if (!info.Exists || IsUnsafe(info.Attributes) ||
                            info.Length != bytes.LongLength)
                            return Unsafe(definition.MountId, out diagnostic);
                        total = checked(total + bytes.LongLength);
                        if (files.Count >= TribesResourceCatalog.MaximumIndexedFiles ||
                            total > maximumBytes)
                            return TribesResourceCatalog.Fail(
                                TribesDiagnosticCode.AggregateByteLimitExceeded,
                                "looseMount", "bounded frozen mount",
                                total.ToString(CultureInfo.InvariantCulture),
                                out diagnostic);
                        files.Add(canonical, bytes);
                    }
                }

                byte[] table = CanonicalLooseTable(files);
                mount = new FrozenLooseMount(new TribesMountIdentity(
                    definition.MountId, definition.Ordinal, definition.Kind,
                    files.Count, total, TribesHash.Compute(table)), files);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (Exception exception) when (
                exception is ArgumentException || exception is NotSupportedException ||
                exception is PathTooLongException || exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is OverflowException)
            {
                return Unavailable(definition.MountId, out diagnostic);
            }
        }

        private static byte[] CanonicalLooseTable(
            Dictionary<string, byte[]> files)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(files.Count);
                foreach (KeyValuePair<string, byte[]> file in files
                    .OrderBy(item => item.Key, StringComparer.Ordinal))
                {
                    writer.Write(file.Key);
                    writer.Write(file.Value.LongLength);
                    writer.Write(TribesHash.Compute(file.Value));
                }
                writer.Flush();
                return stream.ToArray();
            }
        }
    }

    internal sealed class FrozenZipMount : FrozenMount
    {
        private sealed class Entry
        {
            internal int Index;
            internal long Length;
        }

        private readonly object _zipGate = new object();
        private readonly MemoryStream _stream;
        private readonly ZipArchive _archive;
        private readonly Dictionary<string, Entry> _entries;

        private FrozenZipMount(
            TribesMountIdentity identity,
            MemoryStream stream,
            ZipArchive archive,
            Dictionary<string, Entry> entries) : base(identity)
        {
            _stream = stream;
            _archive = archive;
            _entries = entries;
        }

        internal override bool Contains(string canonicalPath) =>
            _entries.ContainsKey(canonicalPath);
        internal override IEnumerable<string> Paths => _entries.Keys;

        internal override void Dispose()
        {
            lock (_zipGate)
            {
                _archive.Dispose();
                _stream.Dispose();
            }
        }

        internal override bool TryRead(
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            bytes = null;
            if (!_entries.TryGetValue(canonicalPath, out Entry indexed))
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ResourceMissing, "logicalPath",
                    "indexed resource", canonicalPath, out diagnostic,
                    canonicalPath);
            try
            {
                lock (_zipGate)
                {
                    using (Stream entry = _archive.Entries[indexed.Index].Open())
                    using (var output = new MemoryStream(
                        indexed.Length > 0 && indexed.Length <= int.MaxValue ? (int)indexed.Length : 0))
                    {
                        CopyBounded(entry, output,
                            TribesReadLimits.DefaultMaximumInputBytes);
                        bytes = output.ToArray();
                    }
                }
                if (bytes.LongLength != indexed.Length)
                    throw new InvalidDataException("entry identity mismatch");
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (Exception exception) when (
                exception is InvalidDataException || exception is IOException ||
                exception is NotSupportedException || exception is OverflowException ||
                exception is ObjectDisposedException)
            {
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ResourceReadFailed, "zipEntry",
                    "bounded readable entry", canonicalPath, out diagnostic,
                    canonicalPath);
            }
        }

        internal static bool TryBuild(
            TribesMountDefinition definition,
            TribesReadLimits limits,
            out FrozenMount mount,
            out TribesDiagnostic diagnostic)
        {
            mount = null;
            if (!TrySnapshotSource(definition, limits, out byte[] bytes, out diagnostic))
                return false;
            if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4b ||
                !((bytes[2] == 0x03 && bytes[3] == 0x04) ||
                  (bytes[2] == 0x05 && bytes[3] == 0x06) ||
                  (bytes[2] == 0x07 && bytes[3] == 0x08)))
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ArchiveInvalid, "magic",
                    "ZIP magic independent of extension", "mismatch",
                    out diagnostic);
            MemoryStream stream = null;
            ZipArchive archive = null;
            try
            {
                var index = new Dictionary<string, Entry>(StringComparer.Ordinal);
                long declared = 0;
                long maximumBytes = Math.Min(limits.MaximumInputBytes,
                    TribesResourceCatalog.MaximumAggregateSourceBytes);
                stream = new MemoryStream(bytes, false);
                archive = new ZipArchive(stream, ZipArchiveMode.Read, false);
                if (archive.Entries.Count > TribesResourceCatalog.MaximumArchiveEntries)
                {
                    archive.Dispose();
                    stream.Dispose();
                    return TribesResourceCatalog.Fail(
                        TribesDiagnosticCode.IndexedFileLimitExceeded,
                        "zipEntries", "bounded entry count",
                        archive.Entries.Count.ToString(
                            CultureInfo.InvariantCulture), out diagnostic);
                }
                for (int entryIndex = 0;
                    entryIndex < archive.Entries.Count; entryIndex++)
                {
                    ZipArchiveEntry entry = archive.Entries[entryIndex];
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        string directoryName = entry.FullName.TrimEnd('/', '\\');
                        if (directoryName.Length == 0 ||
                            !TribesResourcePath.TryCanonicalize(
                                directoryName, out _, out diagnostic))
                        {
                            archive.Dispose();
                            stream.Dispose();
                            return false;
                        }
                        continue;
                    }
                    if (!TribesResourcePath.TryCanonicalize(
                        entry.FullName, out string canonical, out diagnostic))
                    {
                        archive.Dispose();
                        stream.Dispose();
                        return false;
                    }
                    if (index.ContainsKey(canonical))
                    {
                        archive.Dispose();
                        stream.Dispose();
                        return TribesResourceCatalog.Fail(
                            TribesDiagnosticCode.CanonicalPathCollision,
                            "zipEntry", "case-insensitive unique path",
                            canonical, out diagnostic, canonical);
                    }
                    declared = checked(declared + entry.Length);
                    if (entry.Length > maximumBytes ||
                        declared > maximumBytes)
                    {
                        archive.Dispose();
                        stream.Dispose();
                        return TribesResourceCatalog.Fail(
                            TribesDiagnosticCode.AggregateByteLimitExceeded,
                            "zipDeclaredBytes", "bounded declared bytes",
                            declared.ToString(CultureInfo.InvariantCulture),
                            out diagnostic, canonical);
                    }
                    index.Add(canonical, new Entry
                    {
                        Index = entryIndex,
                        Length = entry.Length,
                    });
                }
                mount = new FrozenZipMount(new TribesMountIdentity(
                    definition.MountId, definition.Ordinal, definition.Kind,
                    index.Count, bytes),
                    stream, archive, index);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (Exception exception) when (
                exception is InvalidDataException || exception is IOException ||
                exception is NotSupportedException || exception is OverflowException)
            {
                archive?.Dispose();
                stream?.Dispose();
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ArchiveInvalid, "zipArchive",
                    "bounded valid ZIP", "invalid", out diagnostic);
            }
        }

        private static void CopyBounded(
            Stream input, Stream output, long maximumBytes)
        {
            var buffer = new byte[64 * 1024];
            long total = 0;
            while (true)
            {
                int read = input.Read(buffer, 0, buffer.Length);
                if (read == 0)
                    return;
                total = checked(total + read);
                if (total > maximumBytes)
                    throw new InvalidDataException("entry exceeds limit");
                output.Write(buffer, 0, read);
            }
        }
    }

    internal sealed class FrozenPvolMount : FrozenMount
    {
        private sealed class Entry
        {
            internal int Offset;
            internal int Size;
            internal int StoredSize;
            internal byte Compression;
        }

        private readonly byte[] _archiveBytes;
        private readonly Dictionary<string, Entry> _entries;
        private readonly TribesReadLimits _limits;

        private FrozenPvolMount(
            TribesMountIdentity identity,
            byte[] archiveBytes,
            Dictionary<string, Entry> entries,
            TribesReadLimits limits) : base(identity)
        {
            _archiveBytes = archiveBytes;
            _entries = entries;
            _limits = limits;
        }

        internal override bool Contains(string canonicalPath) =>
            _entries.ContainsKey(canonicalPath);
        internal override IEnumerable<string> Paths => _entries.Keys;

        internal override bool TryRead(
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            bytes = null;
            if (!_entries.TryGetValue(canonicalPath, out Entry entry))
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ResourceMissing, "logicalPath",
                    "indexed resource", canonicalPath, out diagnostic,
                    canonicalPath);
            if (entry.Compression == 0)
            {
                bytes = new byte[entry.Size];
                Buffer.BlockCopy(_archiveBytes, entry.Offset + 8,
                    bytes, 0, entry.Size);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            if (entry.Compression == 1)
                return TryDecodeRle(entry, canonicalPath, out bytes, out diagnostic);
            if (entry.Compression == 3)
                return TryDecodeLzh(entry, canonicalPath, out bytes, out diagnostic);
            return TribesResourceCatalog.Fail(
                TribesDiagnosticCode.UnsupportedCompression, "compression",
                "proven decoder", entry.Compression.ToString(
                    CultureInfo.InvariantCulture), out diagnostic,
                canonicalPath);
        }

        internal static bool TryBuild(
            TribesMountDefinition definition,
            TribesReadLimits limits,
            out FrozenMount mount,
            out TribesDiagnostic diagnostic)
        {
            mount = null;
            if (!TrySnapshotSource(definition, limits, out byte[] bytes, out diagnostic))
                return false;
            try
            {
                if (bytes.Length < 16 ||
                    (!Tag(bytes, 0, "PVOL") &&
                     !Tag(bytes, 0, " VOL") &&
                     !Tag(bytes, 0, "VOL ")))
                    return TribesResourceCatalog.Fail(
                        TribesDiagnosticCode.ArchiveUnsupported, "pvolMagic",
                        "PVOL, ' VOL', or 'VOL '", bytes.Length < 4 ? "truncated" :
                        Encoding.ASCII.GetString(bytes, 0, 4), out diagnostic);

                int namesOffset;
                int namesSize;
                int indexOffset;
                int indexRecordSize;
                if (Tag(bytes, 0, "VOL "))
                {
                    int headerSize = ReadUInt24(bytes, 12);
                    int metadataOffset = checked(16 + headerSize);
                    RequireRange(bytes, metadataOffset, 12);
                    if (!Tag(bytes, metadataOffset, "vols"))
                        throw new InvalidDataException();
                    int bufferSize = ReadUInt24(bytes, metadataOffset + 4);
                    namesSize = ReadUInt24(bytes, metadataOffset + 8);
                    if (bufferSize < checked(4 + namesSize))
                        throw new InvalidDataException();
                    namesOffset = checked(metadataOffset + 12);
                    RequireRange(bytes, namesOffset, namesSize);
                    indexOffset = checked(namesOffset + bufferSize - 4);
                    indexRecordSize = 14;
                }
                else
                {
                    int footerOffset = ReadInt32(bytes, 4);
                    int footerSize = Tag(bytes, 0, "PVOL") ? 8 : 24;
                    RequireRange(bytes, footerOffset, footerSize);
                    if (!Tag(bytes, footerOffset, "vols"))
                        throw new InvalidDataException();
                    namesSize = ReadInt32(
                        bytes, footerOffset + (footerSize == 8 ? 4 : 20));
                    namesOffset = checked(footerOffset + footerSize);
                    RequireRange(bytes, namesOffset, namesSize);
                    indexOffset = checked(namesOffset + namesSize +
                        (namesSize & 1));
                    indexRecordSize = 17;
                }

                List<string> names = ReadNames(
                    bytes, namesOffset, namesSize, limits);
                RequireRange(bytes, indexOffset, 8);
                if (!Tag(bytes, indexOffset, "voli"))
                    throw new InvalidDataException();
                int indexSize = indexRecordSize == 17
                    ? ReadInt32(bytes, indexOffset + 4)
                    : ReadUInt24(bytes, indexOffset + 4);
                if (indexSize < 0 || indexSize % indexRecordSize != 0 ||
                    indexSize / indexRecordSize != names.Count)
                    throw new InvalidDataException();
                RequireRange(bytes, indexOffset + 8, indexSize);

                var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
                for (int index = 0; index < names.Count; index++)
                {
                    int record = checked(
                        indexOffset + 8 + index * indexRecordSize);
                    int blockOffset = ReadInt32(
                        bytes, record + (indexRecordSize == 17 ? 8 : 4));
                    int size = ReadInt32(
                        bytes, record + (indexRecordSize == 17 ? 12 : 8));
                    byte compression = bytes[
                        record + (indexRecordSize == 17 ? 16 : 12)];
                    if (size < 0 || size > limits.MaximumInputBytes ||
                        compression > 3)
                        throw new InvalidDataException();
                    RequireRange(bytes, blockOffset, 8);
                    if (!Tag(bytes, blockOffset, "VBLK"))
                        throw new InvalidDataException();
                    int storedSize = ReadUInt24(bytes, blockOffset + 4);
                    RequireRange(bytes, blockOffset + 8, storedSize);
                    if (compression == 0 && storedSize != size)
                        throw new InvalidDataException();
                    if (!TribesResourcePath.TryCanonicalize(
                        names[index], out string canonical, out diagnostic))
                        return false;
                    if (entries.ContainsKey(canonical))
                        return TribesResourceCatalog.Fail(
                            TribesDiagnosticCode.CanonicalPathCollision,
                            "pvolEntry", "case-insensitive unique path",
                            canonical, out diagnostic, canonical);
                    entries.Add(canonical, new Entry
                    {
                        Offset = blockOffset,
                        Size = size,
                        StoredSize = storedSize,
                        Compression = compression,
                    });
                }

                mount = new FrozenPvolMount(new TribesMountIdentity(
                    definition.MountId, definition.Ordinal, definition.Kind,
                    entries.Count, bytes),
                    bytes, entries, limits);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (Exception exception) when (
                exception is ArgumentException || exception is InvalidDataException ||
                exception is OverflowException)
            {
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ArchiveInvalid, "pvolArchive",
                    "bounded PVOL index and VBLK ranges", "invalid",
                    out diagnostic);
            }
        }

        private static List<string> ReadNames(
            byte[] bytes, int offset, int length, TribesReadLimits limits)
        {
            var names = new List<string>();
            int end = checked(offset + length);
            int start = offset;
            while (start < end)
            {
                int terminator = Array.IndexOf(bytes, (byte)0, start, end - start);
                if (terminator < 0 || terminator == start ||
                    terminator - start > limits.MaximumStringBytes)
                    throw new InvalidDataException();
                for (int index = start; index < terminator; index++)
                {
                    if (bytes[index] < 0x20 || bytes[index] > 0x7e)
                        throw new InvalidDataException();
                }
                names.Add(Encoding.ASCII.GetString(
                    bytes, start, terminator - start));
                if (names.Count > limits.MaximumCollectionCount ||
                    names.Count > TribesResourceCatalog.MaximumIndexedFiles)
                    throw new InvalidDataException();
                start = terminator + 1;
            }
            return names;
        }

        private bool TryDecodeRle(
            Entry entry,
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            bytes = new byte[entry.Size];
            int source = checked(entry.Offset + 8);
            int sourceEnd = checked(source + entry.StoredSize);
            int destination = 0;
            while (source < sourceEnd && destination < bytes.Length)
            {
                byte control = _archiveBytes[source++];
                int count = control & 0x7f;
                if ((control & 0x80) != 0)
                {
                    if (source >= sourceEnd || count > bytes.Length - destination)
                        return InvalidRle(canonicalPath, out bytes, out diagnostic);
                    byte value = _archiveBytes[source++];
                    for (int index = 0; index < count; index++)
                        bytes[destination++] = value;
                }
                else
                {
                    if (count > sourceEnd - source ||
                        count > bytes.Length - destination)
                        return InvalidRle(canonicalPath, out bytes, out diagnostic);
                    Buffer.BlockCopy(
                        _archiveBytes, source, bytes, destination, count);
                    source += count;
                    destination += count;
                }
            }
            if (source != sourceEnd || destination != bytes.Length)
                return InvalidRle(canonicalPath, out bytes, out diagnostic);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool InvalidRle(
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            bytes = null;
            return TribesResourceCatalog.Fail(
                TribesDiagnosticCode.ArchiveInvalid,
                "rlePayload",
                "exact bounded expansion",
                "malformed",
                out diagnostic,
                canonicalPath);
        }

        private bool TryDecodeLzh(
            Entry entry,
            string canonicalPath,
            out byte[] bytes,
            out TribesDiagnostic diagnostic)
        {
            var source = new TribesBoundedReader(
                _archiveBytes, checked(entry.Offset + 8), entry.StoredSize,
                0, canonicalPath, _limits);
            if (!TribesLzh.TryExpand(
                    source, 0, entry.Size, out bytes, out int consumed,
                    out diagnostic, canonicalPath, _limits,
                    _limits.MaximumInputBytes))
            {
                bytes = null;
                return false;
            }
            if (consumed != entry.StoredSize)
            {
                bytes = null;
                return TribesResourceCatalog.Fail(
                    TribesDiagnosticCode.ArchiveInvalid,
                    "lzhPayload", "exact stored-byte consumption",
                    consumed.ToString(CultureInfo.InvariantCulture) + "/" +
                    entry.StoredSize.ToString(CultureInfo.InvariantCulture),
                    out diagnostic, canonicalPath);
            }
            return true;
        }

        private static bool Tag(byte[] bytes, int offset, string value)
        {
            return bytes[offset] == value[0] && bytes[offset + 1] == value[1] &&
                bytes[offset + 2] == value[2] && bytes[offset + 3] == value[3];
        }

        private static int ReadInt32(byte[] bytes, int offset)
        {
            RequireRange(bytes, offset, 4);
            return unchecked(bytes[offset] | bytes[offset + 1] << 8 |
                bytes[offset + 2] << 16 | bytes[offset + 3] << 24);
        }

        private static int ReadUInt24(byte[] bytes, int offset)
        {
            RequireRange(bytes, offset, 3);
            return bytes[offset] | bytes[offset + 1] << 8 |
                bytes[offset + 2] << 16;
        }

        private static void RequireRange(byte[] bytes, int offset, int length)
        {
            if (offset < 0 || length < 0 ||
                checked((long)offset + length) > bytes.LongLength)
                throw new InvalidDataException();
        }
    }

    internal static class TribesHash
    {
        internal static string Compute(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash)
                    builder.Append(value.ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
