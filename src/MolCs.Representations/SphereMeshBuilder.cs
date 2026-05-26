using System.Numerics;
using MolCs.Core;

namespace MolCs.Representations;

public static class SphereMeshBuilder
{
    public const float DefaultVdwRadius = 0.25f;

    public static SphereImpostorBatch BuildImpostors(Molecule molecule, float radius = DefaultVdwRadius, bool colorByChain = false)
    {
        var count = molecule.Atoms.Count;
        var centers = new float[count * 3];
        var colors = new float[count * 3];
        var radii = new float[count];

        for (var i = 0; i < count; i++)
        {
            var atom = molecule.Atoms[i];
            var color = ElementColors.ForAtom(atom, colorByChain);
            centers[i * 3] = atom.Position.X;
            centers[i * 3 + 1] = atom.Position.Y;
            centers[i * 3 + 2] = atom.Position.Z;
            colors[i * 3] = color.X;
            colors[i * 3 + 1] = color.Y;
            colors[i * 3 + 2] = color.Z;
            radii[i] = VdwRadiusFor(atom, radius);
        }

        return new SphereImpostorBatch
        {
            Centers = centers,
            Colors = colors,
            Radii = radii,
            InstanceCount = count
        };
    }

    public static MeshBatch BuildMesh(Molecule molecule, float radius = DefaultVdwRadius, bool colorByChain = false)
    {
        var vertices = new List<float>();
        var indices = new List<uint>();
        uint baseIndex = 0;

        foreach (var atom in molecule.Atoms)
        {
            var color = ElementColors.ForAtom(atom, colorByChain);
            AppendIcosphere(vertices, indices, ref baseIndex, atom.Position, VdwRadiusFor(atom, radius), color);
        }

        return new MeshBatch
        {
            Vertices = vertices.ToArray(),
            Indices = indices.ToArray()
        };
    }

    private static float VdwRadiusFor(Atom atom, float fallback)
    {
        return atom.ElementSymbol switch
        {
            'H' => 0.12f,
            'C' => 0.17f,
            'N' => 0.16f,
            'O' => 0.15f,
            'S' => 0.18f,
            'P' => 0.19f,
            _ => fallback
        };
    }

    private static void AppendIcosphere(
        List<float> vertices,
        List<uint> indices,
        ref uint baseIndex,
        Vector3 center,
        float radius,
        Vector3 color)
    {
        ReadOnlySpan<Vector3> unit =
        [
            Vector3.Normalize(new(0, 1, 0)),
            Vector3.Normalize(new(0.894f, 0.447f, 0)),
            Vector3.Normalize(new(0.276f, 0.851f, 0.447f)),
            Vector3.Normalize(new(-0.724f, 0.526f, 0.447f)),
            Vector3.Normalize(new(-0.724f, -0.526f, 0.447f)),
            Vector3.Normalize(new(0.276f, -0.851f, 0.447f)),
            Vector3.Normalize(new(0.724f, 0.526f, -0.447f)),
            Vector3.Normalize(new(-0.276f, 0.851f, -0.447f)),
            Vector3.Normalize(new(-0.894f, -0.447f, 0)),
            Vector3.Normalize(new(-0.276f, -0.851f, -0.447f)),
            Vector3.Normalize(new(0.724f, -0.526f, -0.447f)),
            Vector3.Normalize(new(0.276f, 0.851f, 0.447f))
        ];

        ReadOnlySpan<int> faces =
        [
            0, 1, 2,
            0, 2, 3,
            0, 3, 4,
            0, 4, 5,
            0, 5, 1,
            1, 6, 2,
            2, 7, 3,
            3, 8, 4,
            4, 9, 5,
            5, 10, 1,
            6, 7, 2,
            7, 8, 3,
            8, 9, 4,
            9, 10, 5,
            10, 6, 1,
            6, 11, 7,
            7, 11, 8,
            8, 11, 9,
            9, 11, 10,
            10, 11, 6
        ];

        for (var i = 0; i < unit.Length; i++)
        {
            var normal = unit[i];
            var position = center + normal * radius;
            MeshVertexWriter.Write(vertices, position, normal, color);
        }

        for (var i = 0; i < faces.Length; i += 3)
        {
            indices.Add(baseIndex + (uint)faces[i]);
            indices.Add(baseIndex + (uint)faces[i + 1]);
            indices.Add(baseIndex + (uint)faces[i + 2]);
        }

        baseIndex += (uint)unit.Length;
    }
}
