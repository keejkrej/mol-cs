namespace MolCs.Core;

[Flags]
public enum RepresentationFlags
{
    None = 0,
    Spheres = 1 << 0,
    Sticks = 1 << 1,
    Lines = 1 << 2,
    All = Spheres | Sticks | Lines
}
