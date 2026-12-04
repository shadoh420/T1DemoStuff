using System;
using System.Collections.Generic;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public readonly struct TribesShapeCollisionTriangle
    {
        internal TribesShapeCollisionTriangle(TribesFloat3 a, TribesFloat3 b, TribesFloat3 c,
            int objectIndex, int faceIndex, int materialIndex)
        { A = a; B = b; C = c; ObjectIndex = objectIndex; FaceIndex = faceIndex; MaterialIndex = materialIndex; }
        public TribesFloat3 A { get; }
        public TribesFloat3 B { get; }
        public TribesFloat3 C { get; }
        public int ObjectIndex { get; }
        public int FaceIndex { get; }
        public int MaterialIndex { get; }
    }
    public sealed partial class TribesShapeSphereCollision
    {
        // Export the same already-posed native faces used by Query/QueryLine.
        // No render tracks, normal-table interpolation, UVs or new pose sampling.
        // Faces retain source order and native winding; invisible objects emit none.
        public void CopyCollisionTriangles(int detailIndex,
            IReadOnlyList<TribesShapeCollisionNodePose> nodes,
            IReadOnlyList<TribesShapeCollisionObjectState> objects,
            List<TribesShapeCollisionTriangle> output, int maximumTriangles)
        {
            if (detailIndex < 0 || detailIndex >= detailObjects.Length || nodes == null || nodes.Count != shape.Nodes.Count ||
                objects == null || objects.Count != shape.Objects.Count || output == null || maximumTriangles <= 0)
                throw new ArgumentException("Invalid exact collision face export.");
            output.Clear();
            foreach (int index in detailObjects[detailIndex])
            {
                var obj = shape.Objects[index]; var node = nodes[obj.NodeIndex]; var state = objects[index];
                if (!node.Visible || !state.Visible) continue;
                var mesh = shape.Meshes[obj.MeshIndex];
                if (state.FrameIndex < 0 || state.FrameIndex >= mesh.Frames.Count)
                    throw new InvalidOperationException("Native collision frame is outside its decoded mesh.");
                if (mesh.Faces.Count > maximumTriangles - output.Count)
                    throw new InvalidOperationException("Explicit collision mesh exceeds its owned face bound.");
                var frame = mesh.Frames[state.FrameIndex];
                var origin = Add(node.Position, Rotate(node, obj.Offset));
                for (int faceIndex = 0; faceIndex < mesh.Faces.Count; faceIndex++)
                {
                    var face = mesh.Faces[faceIndex];
                    var a = Add(origin, Rotate(node, Vertex(mesh, frame, face.Vertex0)));
                    var b = Add(origin, Rotate(node, Vertex(mesh, frame, face.Vertex1)));
                    var c = Add(origin, Rotate(node, Vertex(mesh, frame, face.Vertex2)));
                    if (!Finite(a) || !Finite(b) || !Finite(c)) throw new InvalidOperationException("Non-finite native posed collision face.");
                    // Native line and sphere routines cannot collide a zero-area
                    // face. Do not ask PhysX to cook such collapsed deploy frames.
                    if (Length(Cross(Subtract(b, c), Subtract(a, c))) == 0) continue;
                    output.Add(new TribesShapeCollisionTriangle(a, b, c, index, faceIndex, face.MaterialIndex));
                }
            }
        }
    }
}
