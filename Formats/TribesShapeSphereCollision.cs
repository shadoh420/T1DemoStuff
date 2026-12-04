using System;
using System.Collections.Generic;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    // Current cumulative node transform in native shape coordinates. The axes
    // are the rigid rotation used by TS; rootDelta/world conversion belongs to
    // the caller. Node visibility hides its objects, not its descendants.
    public readonly struct TribesShapeCollisionNodePose
    {
        public TribesShapeCollisionNodePose(TribesFloat3 position, TribesFloat3 axisX,
            TribesFloat3 axisY, TribesFloat3 axisZ, bool visible = true)
        {
            Position = position; AxisX = axisX; AxisY = axisY; AxisZ = axisZ;
            Visible = visible;
        }

        public TribesFloat3 Position { get; }
        public TribesFloat3 AxisX { get; }
        public TribesFloat3 AxisY { get; }
        public TribesFloat3 AxisZ { get; }
        public bool Visible { get; }
    }

    public readonly struct TribesShapeCollisionObjectState
    {
        public TribesShapeCollisionObjectState(int frameIndex, bool visible = true)
        { FrameIndex = frameIndex; Visible = visible; }
        public int FrameIndex { get; }
        public bool Visible { get; }
    }

    public readonly struct TribesShapeSphereContact
    {
        internal TribesShapeSphereContact(TribesFloat3 position, TribesFloat3 normal,
            float distance, int objectIndex, int meshIndex, int faceIndex, int materialIndex)
        {
            Position = position; Normal = normal; Distance = distance;
            ObjectIndex = objectIndex; MeshIndex = meshIndex;
            FaceIndex = faceIndex; MaterialIndex = materialIndex;
        }
        public TribesFloat3 Position { get; }
        public TribesFloat3 Normal { get; }
        public float Distance { get; }
        public int ObjectIndex { get; }
        public int MeshIndex { get; }
        public int FaceIndex { get; }
        public int MaterialIndex { get; }
    }

    // Source 1105fd0: ts_shapeInst.cpp collideSphereParts/collideSphere (faceData),
    // ts_CelAnimMesh.cpp:665-810, m_coll.cpp m_pointInTriangle/m_sphereAABox.
    // Source contract only; this does not certify the installed binary path.
    // One reusable workspace per shape/query owner; results expire on Query.
    public sealed partial class TribesShapeSphereCollision
    {
        private readonly TribesShape shape;
        private readonly int[][] detailObjects;
        private readonly List<TribesShapeSphereContact> contacts = new List<TribesShapeSphereContact>();

        public TribesShapeSphereCollision(TribesShape shape)
        {
            this.shape = shape ?? throw new ArgumentNullException(nameof(shape));
            Contacts = contacts.AsReadOnly();
            detailObjects = new int[shape.Details.Count][];
            var order = new List<int>();
            for (int i = 0; i < detailObjects.Length; i++)
            {
                order.Clear();
                AddNodeObjects(shape.Details[i].RootNodeIndex, order);
                detailObjects[i] = order.ToArray();
            }
        }

        public IReadOnlyList<TribesShapeSphereContact> Contacts { get; }

        // Center, node poses and returned face contacts use native shape coordinates.
        // boxesOnly requests the native CollideBBox yes/no result for Item images.
        public bool Query(int detailIndex, TribesFloat3 center, float radius,
            IReadOnlyList<TribesShapeCollisionNodePose> nodes,
            IReadOnlyList<TribesShapeCollisionObjectState> objects, bool boxesOnly = false)
        {
            contacts.Clear();
            if (detailIndex < 0 || detailIndex >= detailObjects.Length)
                throw new ArgumentOutOfRangeException(nameof(detailIndex));
            if (nodes == null || nodes.Count != shape.Nodes.Count)
                throw new ArgumentException("Supply every current node pose.", nameof(nodes));
            if (objects == null || objects.Count != shape.Objects.Count)
                throw new ArgumentException("Supply every current object state.", nameof(objects));
            if (!(radius > 0f) || float.IsInfinity(radius) || !Finite(center))
                throw new ArgumentOutOfRangeException(nameof(radius));

            int[] order = detailObjects[detailIndex];
            for (int i = 0; i < order.Length; i++)
            {
                int objectIndex = order[i];
                TribesShapeObject obj = shape.Objects[objectIndex];
                TribesShapeCollisionNodePose node = nodes[obj.NodeIndex];
                TribesShapeCollisionObjectState state = objects[objectIndex];
                if (!node.Visible || !state.Visible) continue;
                TribesShapeMeshBlock mesh = shape.Meshes[obj.MeshIndex];
                TribesFloat3 origin = Add(node.Position, Rotate(node, obj.Offset));
                // TMat3F::inverse transposes rotation, then rotates the negated
                // translation. Keep those two dot products separate from center.
                TribesFloat3 inverseOrigin = Multiply(origin, -1f);
                var localCenter = new TribesFloat3(
                    Dot(center, node.AxisX) + Dot(inverseOrigin, node.AxisX),
                    Dot(center, node.AxisY) + Dot(inverseOrigin, node.AxisY),
                    Dot(center, node.AxisZ) + Dot(inverseOrigin, node.AxisZ));
                if (!mesh.TryGetFrameBounds(state.FrameIndex, out var bounds) ||
                    !SphereBox(localCenter, radius, bounds)) continue;
                if (boxesOnly)
                {
                    // collideSphere(false) adds a surface for each axis on which the
                    // sphere reaches an object-box face. A fully contained sphere adds none.
                    if (localCenter.X - radius <= bounds.Minimum.X || localCenter.X + radius >= bounds.Maximum.X ||
                        localCenter.Y - radius <= bounds.Minimum.Y || localCenter.Y + radius >= bounds.Maximum.Y ||
                        localCenter.Z - radius <= bounds.Minimum.Z || localCenter.Z + radius >= bounds.Maximum.Z) return true;
                    continue;
                }
                TribesShapeFrame frame = mesh.Frames[state.FrameIndex];
                for (int faceIndex = 0; faceIndex < mesh.Faces.Count; faceIndex++)
                {
                    TribesShapeFace face = mesh.Faces[faceIndex];
                    TribesFloat3 a = Vertex(mesh, frame, face.Vertex0);
                    TribesFloat3 b = Vertex(mesh, frame, face.Vertex1);
                    TribesFloat3 c = Vertex(mesh, frame, face.Vertex2);
                    if (!CollideFace(a, b, c, localCenter, radius,
                        out var point, out var normal, out float distance)) continue;
                    contacts.Add(new TribesShapeSphereContact(Add(origin, Rotate(node, point)),
                        Rotate(node, normal), distance, objectIndex, obj.MeshIndex,
                        faceIndex, face.MaterialIndex));
                }
            }
            return contacts.Count != 0;
        }

        private void AddNodeObjects(int node, List<int> order)
        {
            for (int i = 0; i < shape.Objects.Count; i++)
                if (shape.Objects[i].NodeIndex == node) order.Add(i);
            // AddChild prepends each ascending source node; selected root has no siblings.
            for (int i = shape.Nodes.Count - 1; i >= 0; i--)
                if (shape.Nodes[i].ParentNodeIndex == node) AddNodeObjects(i, order);
        }

        // CelAnimMesh::collideLine: source winding, front faces only and the
        // nearest strictly positive intersection. Coarse object boxes are only
        // an acceleration structure; being inside one does not suppress faces.
        public bool QueryLine(int detailIndex, TribesFloat3 start, TribesFloat3 end,
            IReadOnlyList<TribesShapeCollisionNodePose> nodes, IReadOnlyList<TribesShapeCollisionObjectState> objects,
            out TribesFloat3 position) => QueryLine(detailIndex, start, end, nodes, objects, out position, out _);

        public bool QueryLine(int detailIndex, TribesFloat3 start, TribesFloat3 end,
            IReadOnlyList<TribesShapeCollisionNodePose> nodes, IReadOnlyList<TribesShapeCollisionObjectState> objects,
            out TribesFloat3 position, out TribesFloat3 surfaceNormal)
        {
            position = surfaceNormal = default;
            if (detailIndex < 0 || detailIndex >= detailObjects.Length ||
                nodes == null || nodes.Count != shape.Nodes.Count ||
                objects == null || objects.Count != shape.Objects.Count || !Finite(start) || !Finite(end)) return false;
            float nearest = 1.1f;
            foreach (int index in detailObjects[detailIndex])
            {
                var obj = shape.Objects[index];
                var node = nodes[obj.NodeIndex];
                var state = objects[index];
                if (!node.Visible || !state.Visible) continue;
                var mesh = shape.Meshes[obj.MeshIndex];
                if (!mesh.TryGetFrameBounds(state.FrameIndex, out _)) continue;
                var frame = mesh.Frames[state.FrameIndex];
                var origin = Add(node.Position, Rotate(node, obj.Offset));
                var relativeStart = Subtract(start, origin);
                var relativeEnd = Subtract(end, origin);
                var a = new TribesFloat3(Dot(relativeStart, node.AxisX), Dot(relativeStart, node.AxisY), Dot(relativeStart, node.AxisZ));
                var b = new TribesFloat3(Dot(relativeEnd, node.AxisX), Dot(relativeEnd, node.AxisY), Dot(relativeEnd, node.AxisZ));
                var vector = Subtract(b, a);
                foreach (var face in mesh.Faces)
                {
                    var v1 = Vertex(mesh, frame, face.Vertex0);
                    var v2 = Vertex(mesh, frame, face.Vertex1);
                    var v3 = Vertex(mesh, frame, face.Vertex2);
                    var normal = Cross(Subtract(v2, v3), Subtract(v1, v3));
                    float denominator = Dot(normal, vector);
                    if (denominator >= 0f) continue;
                    float time = (Dot(normal, v3) - Dot(normal, a)) / denominator;
                    if (time <= 0f || time > 1f || time >= nearest) continue;
                    var point = Add(a, Multiply(vector, time));
                    if (!PointInTriangle(point, normal, v1, v2, v3)) continue;
                    nearest = time;
                    position = Add(origin, Rotate(node, point));
                    surfaceNormal = Rotate(node, Multiply(normal, 1f / Length(normal)));
                }
            }
            return nearest <= 1f;
        }

        internal static bool CollideFace(TribesFloat3 a, TribesFloat3 b, TribesFloat3 c,
            TribesFloat3 center, float radius, out TribesFloat3 point,
            out TribesFloat3 normal, out float distance)
        {
            point = default; distance = 0f;
            // Native m_normal is cross(v2-v3, v1-v3), preserving source winding.
            normal = Cross(Subtract(b, c), Subtract(a, c));
            float length = Length(normal);
            if (length == 0f) return false;
            normal = Multiply(normal, 1f / length);
            distance = Dot(normal, center) - Dot(normal, a);
            if (distance < 0f || distance >= radius) return false;
            TribesFloat3 projected = Subtract(center, Multiply(normal, distance));
            float circleRadius2 = radius * radius - distance * distance;
            if (PointInTriangle(projected, normal, a, b, c))
            { point = projected; return true; }
            for (int j = 0; j < 3; j++)
            {
                TribesFloat3 pivot = j == 0 ? a : j == 1 ? b : c;
                TribesFloat3 end = j == 0 ? b : j == 1 ? c : a;
                TribesFloat3 edge = Subtract(end, pivot);
                float edgeLength = Length(edge);
                if (edgeLength == 0f) continue;
                edge = Multiply(edge, 1f / edgeLength);
                float projection = Dot(Subtract(projected, pivot), edge);
                TribesFloat3 intersection = Add(pivot, Multiply(edge, projection));
                TribesFloat3 delta = Subtract(projected, intersection);
                float distance2 = Dot(delta, delta);
                if (distance2 > circleRadius2) continue;
                float halfChord2 = circleRadius2 - distance2;
                if (projection < 0f)
                {
                    if (projection * projection > halfChord2) continue;
                }
                else if (projection > edgeLength)
                {
                    float excess = projection - edgeLength;
                    if (excess * excess > halfChord2) continue;
                }
                if (projection < 0f) projection = 0f;
                else if (projection > edgeLength) projection = edgeLength;
                point = Add(pivot, Multiply(edge, projection));
                return true;
            }
            return false;
        }

        private static bool PointInTriangle(TribesFloat3 p, TribesFloat3 normal,
            TribesFloat3 a, TribesFloat3 b, TribesFloat3 c)
        {
            float nx = Math.Abs(normal.X), ny = Math.Abs(normal.Y), nz = Math.Abs(normal.Z);
            if (ny > nx && ny > nz)
                return Dots(a.X, a.Z, b.X, b.Z, c.X, c.Z, p.X, p.Z);
            if (nx > ny && nx > nz)
                return Dots(a.Y, a.Z, b.Y, b.Z, c.Y, c.Z, p.Y, p.Z);
            return Dots(a.X, a.Y, b.X, b.Y, c.X, c.Y, p.X, p.Y);
        }

        private static bool Dots(float ax, float ay, float bx, float by,
            float cx, float cy, float px, float py)
        {
            float d1 = (ax - px) * (ay - by) + (ay - py) * (bx - ax);
            float d2 = (bx - px) * (by - cy) + (by - py) * (cx - bx);
            float d3 = (cx - px) * (cy - ay) + (cy - py) * (ax - cx);
            return d1 * d2 >= 0f && d2 * d3 >= 0f;
        }

        private static bool SphereBox(TribesFloat3 center, float radius, TribesShapeFrameBounds box)
        {
            float distance2 = 0f;
            Accumulate(center.X, box.Minimum.X, box.Maximum.X, ref distance2);
            Accumulate(center.Y, box.Minimum.Y, box.Maximum.Y, ref distance2);
            Accumulate(center.Z, box.Minimum.Z, box.Maximum.Z, ref distance2);
            return distance2 < radius * radius;
        }

        private static void Accumulate(float p, float min, float max, ref float distance2)
        {
            if (p < min) distance2 += (p - min) * (p - min);
            else if (p > max) distance2 += (p - max) * (p - max);
        }

        private static TribesFloat3 Vertex(TribesShapeMeshBlock mesh, TribesShapeFrame frame, int index) =>
            TribesShapeMeshBlock.ExpandPosition(mesh.Vertices[frame.FirstVertex + index], frame.Scale, frame.Origin);
        private static bool Finite(TribesFloat3 p) =>
            !float.IsNaN(p.X) && !float.IsInfinity(p.X) &&
            !float.IsNaN(p.Y) && !float.IsInfinity(p.Y) &&
            !float.IsNaN(p.Z) && !float.IsInfinity(p.Z);
        private static TribesFloat3 Rotate(TribesShapeCollisionNodePose n, TribesFloat3 p) =>
            new TribesFloat3(p.X * n.AxisX.X + p.Y * n.AxisY.X + p.Z * n.AxisZ.X,
                p.X * n.AxisX.Y + p.Y * n.AxisY.Y + p.Z * n.AxisZ.Y,
                p.X * n.AxisX.Z + p.Y * n.AxisY.Z + p.Z * n.AxisZ.Z);
        private static TribesFloat3 Add(TribesFloat3 a, TribesFloat3 b) => new TribesFloat3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        private static TribesFloat3 Subtract(TribesFloat3 a, TribesFloat3 b) => new TribesFloat3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        private static TribesFloat3 Multiply(TribesFloat3 p, float f) => new TribesFloat3(p.X * f, p.Y * f, p.Z * f);
        private static float Dot(TribesFloat3 a, TribesFloat3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        private static float Length(TribesFloat3 p) => (float)Math.Sqrt(Dot(p, p));
        private static TribesFloat3 Cross(TribesFloat3 a, TribesFloat3 b) =>
            new TribesFloat3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    }
}
