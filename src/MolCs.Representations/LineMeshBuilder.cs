using System.Numerics;
using MolCs.Core;

namespace MolCs.Representations;

public static class LineMeshBuilder
{
    public static LineBatch Build(Molecule molecule, bool colorByChain = false)
    {
        var vertices = new List<float>(molecule.Bonds.Count * 18);
        foreach (var bond in molecule.Bonds)
        {
            var a = molecule.Atoms[bond.AtomIndexA];
            var b = molecule.Atoms[bond.AtomIndexB];
            var color = (ElementColors.ForAtom(a, colorByChain) + ElementColors.ForAtom(b, colorByChain)) * 0.5f;
            var axis = Vector3.Normalize(b.Position - a.Position);
            var normal = MathF.Abs(axis.Y) < 0.99f
                ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY))
                : Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitX));
            MeshVertexWriter.Write(vertices, a.Position, normal, color);
            MeshVertexWriter.Write(vertices, b.Position, normal, color);
        }

        return new LineBatch
        {
            Vertices = vertices.ToArray(),
            VertexCount = molecule.Bonds.Count * 2
        };
    }
}
