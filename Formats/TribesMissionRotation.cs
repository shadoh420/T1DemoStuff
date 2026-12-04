using System;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public sealed class TribesMissionRotationBasisV1
    {
        private TribesMissionRotationBasisV1(
            TribesFloat3 right,
            TribesFloat3 up,
            TribesFloat3 forward)
        {
            UnityRight = right;
            UnityUp = up;
            UnityForward = forward;
        }

        public TribesFloat3 UnityRight { get; }
        public TribesFloat3 UnityUp { get; }
        public TribesFloat3 UnityForward { get; }

        public static bool TryCreate(
            TribesFloat3 fileEulerRadians,
            out TribesMissionRotationBasisV1 basis,
            out TribesDiagnostic diagnostic)
        {
            basis = null;
            if (!Finite(fileEulerRadians.X) ||
                !Finite(fileEulerRadians.Y) ||
                !Finite(fileEulerRadians.Z))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    field: "mission.rotation",
                    expected: "finite Euler radians",
                    actual: fileEulerRadians.X + "," +
                        fileEulerRadians.Y + "," + fileEulerRadians.Z);
                return false;
            }

            double sx = Math.Sin(fileEulerRadians.X);
            double cx = Math.Cos(fileEulerRadians.X);
            double sy = Math.Sin(fileEulerRadians.Y);
            double cy = Math.Cos(fileEulerRadians.Y);
            double sz = Math.Sin(fileEulerRadians.Z);
            double cz = Math.Cos(fileEulerRadians.Z);
            double r1 = cy * cz;
            double r2 = cy * sz;
            double r3 = sy * cz;
            double r4 = sy * sz;

            float m00 = (float)(r1 - r4 * sx);
            float m01 = (float)(r2 + r3 * sx);
            float m02 = (float)(-cx * sy);
            float m10 = (float)(-cx * sz);
            float m11 = (float)(cx * cz);
            float m12 = (float)sx;
            float m20 = (float)(r3 + r2 * sx);
            float m21 = (float)(r4 - r1 * sx);
            float m22 = (float)(cx * cy);

            // DarkStar multiplies row vectors by this matrix. Transpose to a
            // column-vector transform, then conjugate by the established
            // file (x,y,z) -> Unity (x,z,y) basis swap.
            basis = new TribesMissionRotationBasisV1(
                new TribesFloat3(m00, m02, m01),
                new TribesFloat3(m20, m22, m21),
                new TribesFloat3(m10, m12, m11));
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool Finite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
