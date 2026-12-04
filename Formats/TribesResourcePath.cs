using System;
using System.Linq;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public static class TribesResourcePath
    {
        public const int MaximumPathBytes = 512;
        public const int MaximumSegmentBytes = 128;

        public static bool TryCanonicalize(
            string value,
            out string canonical,
            out TribesDiagnostic diagnostic)
        {
            canonical = string.Empty;
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(value, value.Trim(), StringComparison.Ordinal))
                return Fail(value, "nonempty relative path", out diagnostic);

            string normalized = value.Replace('\\', '/');
            if (normalized[0] == '/' || normalized[normalized.Length - 1] == '/' ||
                normalized.Contains("//") || normalized.Contains(":"))
                return Fail(value, "relative path without aliases", out diagnostic);

            string[] segments = normalized.Split('/');
            if (segments.Any(segment => segment.Length == 0 ||
                    !string.Equals(segment, segment.Trim(),
                        StringComparison.Ordinal) || segment == "." ||
                    segment == ".." || !IsAsciiPathSegment(segment) ||
                    Encoding.UTF8.GetByteCount(segment) > MaximumSegmentBytes))
                return Fail(value, "bounded printable ASCII segments", out diagnostic);

            canonical = string.Join("/", segments).ToLowerInvariant();
            if (Encoding.UTF8.GetByteCount(canonical) > MaximumPathBytes)
                return Fail(value, "at most 512 UTF-8 bytes", out diagnostic);

            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool IsAsciiPathSegment(string value)
        {
            return value.All(character => character >= 0x20 &&
                character <= 0x7e && character != ':');
        }

        private static bool Fail(
            string value,
            string expected,
            out TribesDiagnostic diagnostic)
        {
            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.InvalidLogicalPath,
                string.Empty, 0, "logicalPath", expected, value ?? "null");
            return false;
        }
    }
}
