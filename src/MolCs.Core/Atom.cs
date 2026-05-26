using System.Numerics;

namespace MolCs.Core;

public readonly record struct Atom(
    int Serial,
    string Name,
    string ResidueName,
    int ResidueSequence,
    char ChainId,
    string Element,
    Vector3 Position,
    float Occupancy = 1f,
    float TemperatureFactor = 0f)
{
    public char ElementSymbol => string.IsNullOrEmpty(Element)
        ? '?'
        : char.ToUpperInvariant(Element[0]);
}
