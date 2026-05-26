namespace MolCs.Core;

public sealed class SceneObject
{
    public SceneObject(Molecule molecule)
    {
        Molecule = molecule;
        Name = molecule.Name;
    }

    public string Name { get; set; }
    public Molecule Molecule { get; }
    public bool IsVisible { get; set; } = true;
    public RepresentationFlags EnabledRepresentations { get; set; } = RepresentationFlags.Spheres;
}
