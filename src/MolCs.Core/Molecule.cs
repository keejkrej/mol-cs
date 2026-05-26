using System.Numerics;

namespace MolCs.Core;

public sealed class Molecule
{
    public Molecule(string name, IReadOnlyList<Atom> atoms, IReadOnlyList<Bond> bonds)
    {
        Name = name;
        Atoms = atoms;
        Bonds = bonds;
    }

    public string Name { get; }
    public IReadOnlyList<Atom> Atoms { get; }
    public IReadOnlyList<Bond> Bonds { get; }

    public BoundingBox Bounds => BoundingBox.FromPoints(Atoms.Select(a => a.Position).ToArray());
}
