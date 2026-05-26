using System.Globalization;
using System.Numerics;
using System.Text;
using MolCs.Core;

namespace MolCs.Formats;

public static class PdbReader
{
    private const float DefaultBondDistance = 1.9f;

    public static Molecule Read(string path)
    {
        var lines = File.ReadAllLines(path);
        return Parse(lines, Path.GetFileNameWithoutExtension(path));
    }

    public static Molecule Read(Stream stream, string name)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return Parse(lines, name);
    }

    public static Molecule Parse(IReadOnlyList<string> lines, string name)
    {
        var atoms = new List<Atom>();
        var conectRecords = new List<(int Serial, IReadOnlyList<int> Partners)>();

        foreach (var line in lines)
        {
            if (line.Length < 4)
            {
                continue;
            }

            var record = line[..6].TrimEnd();
            switch (record)
            {
                case "ATOM":
                case "HETATM":
                    if (TryParseAtom(line, out var atom))
                    {
                        atoms.Add(atom);
                    }

                    break;
                case "CONECT":
                    if (TryParseConect(line, out var conect))
                    {
                        conectRecords.Add(conect);
                    }

                    break;
            }
        }

        var bonds = BuildBonds(atoms, conectRecords);
        return new Molecule(name, atoms, bonds);
    }

    private static bool TryParseAtom(string line, out Atom atom)
    {
        atom = default;
        if (line.Length < 54)
        {
            return false;
        }

        if (!int.TryParse(Slice(line, 6, 5), NumberStyles.Integer, CultureInfo.InvariantCulture, out var serial))
        {
            return false;
        }

        var name = Slice(line, 12, 4).Trim();
        var resn = Slice(line, 17, 3).Trim();
        var chain = line.Length > 21 ? line[21] : ' ';
        if (!int.TryParse(Slice(line, 22, 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var resi))
        {
            resi = 0;
        }

        if (!TryReadFloat(Slice(line, 30, 8), out var x) ||
            !TryReadFloat(Slice(line, 38, 8), out var y) ||
            !TryReadFloat(Slice(line, 46, 8), out var z))
        {
            return false;
        }

        var occ = line.Length >= 60 && TryReadFloat(Slice(line, 54, 6), out var o) ? o : 1f;
        var b = line.Length >= 66 && TryReadFloat(Slice(line, 60, 6), out var bf) ? bf : 0f;
        var element = line.Length >= 78
            ? Slice(line, 76, 2).Trim()
            : InferElementFromName(name);

        if (string.IsNullOrWhiteSpace(element))
        {
            element = InferElementFromName(name);
        }

        atom = new Atom(serial, name, resn, resi, chain, element.ToUpperInvariant(), new Vector3(x, y, z), occ, b);
        return true;
    }

    private static bool TryParseConect(string line, out (int Serial, IReadOnlyList<int> Partners) conect)
    {
        conect = default;
        if (line.Length < 11)
        {
            return false;
        }

        if (!int.TryParse(Slice(line, 6, 5), NumberStyles.Integer, CultureInfo.InvariantCulture, out var serial))
        {
            return false;
        }

        var partners = new List<int>();
        for (var col = 11; col + 5 <= line.Length; col += 5)
        {
            var part = Slice(line, col, 5).Trim();
            if (part.Length == 0)
            {
                continue;
            }

            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var partner))
            {
                partners.Add(partner);
            }
        }

        conect = (serial, partners);
        return partners.Count > 0;
    }

    private static List<Bond> BuildBonds(
        IReadOnlyList<Atom> atoms,
        IReadOnlyList<(int Serial, IReadOnlyList<int> Partners)> conectRecords)
    {
        var serialToIndex = new Dictionary<int, int>(atoms.Count);
        for (var i = 0; i < atoms.Count; i++)
        {
            serialToIndex[atoms[i].Serial] = i;
        }

        var bonds = new List<Bond>();
        var seen = new HashSet<(int, int)>();

        void AddBond(int a, int b)
        {
            if (a == b)
            {
                return;
            }

            var key = a < b ? (a, b) : (b, a);
            if (seen.Add(key))
            {
                bonds.Add(new Bond(key.Item1, key.Item2));
            }
        }

        foreach (var (serial, partners) in conectRecords)
        {
            if (!serialToIndex.TryGetValue(serial, out var indexA))
            {
                continue;
            }

            foreach (var partnerSerial in partners)
            {
                if (serialToIndex.TryGetValue(partnerSerial, out var indexB))
                {
                    AddBond(indexA, indexB);
                }
            }
        }

        if (bonds.Count == 0)
        {
            bonds.AddRange(InferBondsByDistance(atoms));
        }

        return bonds;
    }

    internal static IEnumerable<Bond> InferBondsByDistance(IReadOnlyList<Atom> atoms, float maxDistance = DefaultBondDistance)
    {
        var seen = new HashSet<(int, int)>();

        for (var i = 0; i < atoms.Count; i++)
        {
            for (var j = i + 1; j < atoms.Count; j++)
            {
                var pairDistance = CovalentRadii.MaxBondDistance(atoms[i].Element, atoms[j].Element);
                if (pairDistance <= 0f)
                {
                    continue;
                }

                var maxDistSq = pairDistance * pairDistance;
                if (Vector3.DistanceSquared(atoms[i].Position, atoms[j].Position) <= maxDistSq)
                {
                    var key = (i, j);
                    if (seen.Add(key))
                    {
                        yield return new Bond(i, j);
                    }
                }
            }
        }
    }

    private static string Slice(string line, int start, int length)
    {
        if (start >= line.Length)
        {
            return string.Empty;
        }

        var available = Math.Min(length, line.Length - start);
        return line.Substring(start, available);
    }

    private static bool TryReadFloat(string text, out float value) =>
        float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string InferElementFromName(string atomName)
    {
        var trimmed = atomName.Trim();
        if (trimmed.Length == 0)
        {
            return "C";
        }

        if (trimmed.Length >= 2 && char.IsLetter(trimmed[0]) && char.IsLetter(trimmed[1]))
        {
            return trimmed[..2].ToUpperInvariant();
        }

        return char.ToUpperInvariant(trimmed[0]).ToString();
    }
}
