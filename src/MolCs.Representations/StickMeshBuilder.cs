using System.Numerics;
using MolCs.Core;

namespace MolCs.Representations;

public static class StickMeshBuilder
{
    public const float DefaultRadius = 0.15f;

    public static CylinderInstanceBatch Build(Molecule molecule, float radius = DefaultRadius, bool colorByChain = false)
    {
        var count = molecule.Bonds.Count;
        var starts = new float[count * 3];
        var ends = new float[count * 3];
        var colors = new float[count * 3];

        for (var i = 0; i < count; i++)
        {
            var bond = molecule.Bonds[i];
            var a = molecule.Atoms[bond.AtomIndexA];
            var b = molecule.Atoms[bond.AtomIndexB];
            var color = (ElementColors.ForAtom(a, colorByChain) + ElementColors.ForAtom(b, colorByChain)) * 0.5f;

            WriteVector(starts, i * 3, a.Position);
            WriteVector(ends, i * 3, b.Position);
            WriteVector(colors, i * 3, color);
        }

        return new CylinderInstanceBatch
        {
            Starts = starts,
            Ends = ends,
            Colors = colors,
            Radius = radius,
            InstanceCount = count
        };
    }

    public static MeshBatch BuildMesh(Molecule molecule, float radius = DefaultRadius, bool colorByChain = false)
    {
        var vertices = new List<float>();
        var indices = new List<uint>();
        uint baseIndex = 0;

        foreach (var bond in molecule.Bonds)
        {
            var a = molecule.Atoms[bond.AtomIndexA];
            var b = molecule.Atoms[bond.AtomIndexB];
            var color = (ElementColors.ForAtom(a, colorByChain) + ElementColors.ForAtom(b, colorByChain)) * 0.5f;
            AppendCylinder(vertices, indices, ref baseIndex, a.Position, b.Position, radius, color);
        }

        return new MeshBatch
        {
            Vertices = vertices.ToArray(),
            Indices = indices.ToArray()
        };
    }

    private static void AppendCylinder(
        List<float> vertices,
        List<uint> indices,
        ref uint baseIndex,
        Vector3 start,
        Vector3 end,
        float radius,
        Vector3 color)
    {
        var axis = end - start;
        var length = axis.Length();
        if (length < 1e-4f)
        {
            return;
        }

        axis /= length;
        var side = MathF.Abs(axis.Y) < 0.99f
            ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY))
            : Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitX));
        var up = Vector3.Normalize(Vector3.Cross(side, axis));

        const int segments = 8;
        var startCenter = baseIndex;
        MeshVertexWriter.Write(vertices, start, -axis, color);

        for (var i = 0; i < segments; i++)
        {
            var angle = i * MathF.Tau / segments;
            var offset = MathF.Cos(angle) * side + MathF.Sin(angle) * up;
            MeshVertexWriter.Write(vertices, start + offset * radius, offset, color);
        }

        for (var i = 0; i < segments; i++)
        {
            var angle = i * MathF.Tau / segments;
            var offset = MathF.Cos(angle) * side + MathF.Sin(angle) * up;
            MeshVertexWriter.Write(vertices, end + offset * radius, offset, color);
        }

        var endCenter = baseIndex + 1 + (uint)(segments * 2);
        MeshVertexWriter.Write(vertices, end, axis, color);

        var startRing = startCenter + 1;
        var endRing = startRing + (uint)segments;

        for (var i = 0; i < segments; i++)
        {
            var next = (i + 1) % segments;
            var a = startRing + (uint)i;
            var b = startRing + (uint)next;
            var c = endRing + (uint)i;
            var d = endRing + (uint)next;
            indices.AddRange([a, b, c, b, d, c]);
        }

        for (var i = 0; i < segments; i++)
        {
            var next = (i + 1) % segments;
            indices.AddRange([startCenter, startRing + (uint)i, startRing + (uint)next]);
            indices.AddRange([endCenter, endRing + (uint)next, endRing + (uint)i]);
        }

        baseIndex += (uint)(segments * 2 + 2);
    }

    private static void WriteVector(float[] target, int offset, Vector3 value)
    {
        target[offset] = value.X;
        target[offset + 1] = value.Y;
        target[offset + 2] = value.Z;
    }
}
