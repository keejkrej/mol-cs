using System.Numerics;

namespace MolCs.Core;

public static class ElementColors
{
    private static readonly Dictionary<string, Vector3> Cpk = new(StringComparer.OrdinalIgnoreCase)
    {
        ["H"] = new(1.00f, 1.00f, 1.00f),
        ["C"] = new(0.56f, 0.56f, 0.56f),
        ["N"] = new(0.19f, 0.31f, 0.97f),
        ["O"] = new(1.00f, 0.05f, 0.05f),
        ["S"] = new(1.00f, 1.00f, 0.19f),
        ["P"] = new(1.00f, 0.50f, 0.00f),
        ["F"] = new(0.56f, 0.88f, 0.31f),
        ["CL"] = new(0.12f, 0.94f, 0.12f),
        ["BR"] = new(0.65f, 0.16f, 0.16f),
        ["I"] = new(0.58f, 0.00f, 0.58f),
        ["FE"] = new(0.88f, 0.40f, 0.20f),
        ["ZN"] = new(0.49f, 0.50f, 0.69f),
        ["MG"] = new(0.42f, 0.85f, 0.42f),
        ["CA"] = new(0.24f, 0.69f, 0.69f),
        ["NA"] = new(0.00f, 0.00f, 0.88f),
        ["K"] = new(0.56f, 0.25f, 0.83f),
    };

    private static readonly Vector3[] ChainPalette =
    [
        new(0.20f, 0.60f, 0.86f),
        new(0.95f, 0.40f, 0.27f),
        new(0.18f, 0.80f, 0.44f),
        new(0.95f, 0.77f, 0.06f),
        new(0.61f, 0.35f, 0.71f),
        new(0.90f, 0.49f, 0.13f),
        new(0.75f, 0.22f, 0.17f),
        new(0.00f, 0.66f, 0.42f),
    ];

    public static Vector3 ForAtom(Atom atom, bool colorByChain = false)
    {
        if (colorByChain && atom.ChainId != '\0')
        {
            var index = char.ToUpperInvariant(atom.ChainId) - 'A';
            if (index >= 0 && index < ChainPalette.Length)
            {
                return ChainPalette[index];
            }
        }

        var element = atom.Element.Trim().ToUpperInvariant();
        if (Cpk.TryGetValue(element, out var color))
        {
            return color;
        }

        if (element.Length >= 1 && Cpk.TryGetValue(element[..1], out color))
        {
            return color;
        }

        return new Vector3(0.80f, 0.80f, 0.80f);
    }
}
