namespace MolCs.Formats;

internal static class CovalentRadii
{
    private const float BondSlack = 1.25f;

    public static float MaxBondDistance(string elementA, string elementB)
    {
        if (IsHydrogen(elementA) && IsHydrogen(elementB))
        {
            return 0f;
        }

        return (RadiusFor(elementA) + RadiusFor(elementB)) * BondSlack;
    }

    private static bool IsHydrogen(string element) =>
        element.Equals("H", StringComparison.OrdinalIgnoreCase) ||
        element.Equals("D", StringComparison.OrdinalIgnoreCase);

    private static float RadiusFor(string element) =>
        element.ToUpperInvariant() switch
        {
            "H" or "D" => 0.31f,
            "C" => 0.76f,
            "N" => 0.71f,
            "O" => 0.66f,
            "S" => 1.05f,
            "P" => 1.07f,
            "F" => 0.57f,
            "CL" => 1.02f,
            "BR" => 1.20f,
            "I" => 1.39f,
            _ => 0.77f
        };
}
