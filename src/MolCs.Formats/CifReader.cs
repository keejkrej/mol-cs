using System.Globalization;
using System.Numerics;
using System.Text;
using MolCs.Core;

namespace MolCs.Formats;

public static class CifReader
{
    public static Molecule Read(string path)
    {
        var text = File.ReadAllText(path);
        return Parse(text, Path.GetFileNameWithoutExtension(path));
    }

    public static Molecule Parse(string text, string name)
    {
        var blocks = CifTokenizer.Parse(text);
        var atoms = ReadAtomSite(blocks);
        var bonds = ReadStructConn(blocks, atoms);
        if (bonds.Count == 0)
        {
            bonds = PdbReader.InferBondsByDistance(atoms).ToList();
        }

        return new Molecule(name, atoms, bonds);
    }

    private static List<Atom> ReadAtomSite(IReadOnlyList<CifBlock> blocks)
    {
        foreach (var block in blocks)
        {
            foreach (var loop in block.Loops)
            {
                if (!loop.Headers.Any(h => h.EndsWith("atom_site.id", StringComparison.OrdinalIgnoreCase) ||
                                           h.Equals("_atom_site.id", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var map = BuildColumnMap(loop.Headers);
                var atoms = new List<Atom>(loop.Rows.Count);
                foreach (var row in loop.Rows)
                {
                    var serial = ReadInt(row, map, "_atom_site.id");
                    var element = ReadString(row, map, "_atom_site.type_symbol");
                    var atomName = ReadString(row, map, "_atom_site.label_atom_id", "_atom_site.auth_atom_id");
                    var resn = ReadString(row, map, "_atom_site.label_comp_id", "_atom_site.auth_comp_id");
                    var chain = ReadString(row, map, "_atom_site.auth_asym_id", "_atom_site.label_asym_id").Trim();
                    var chainId = chain.Length > 0 ? chain[0] : ' ';
                    var resi = ReadInt(row, map, "_atom_site.label_seq_id", "_atom_site.auth_seq_id");
                    var x = ReadFloat(row, map, "_atom_site.Cartn_x");
                    var y = ReadFloat(row, map, "_atom_site.Cartn_y");
                    var z = ReadFloat(row, map, "_atom_site.Cartn_z");
                    var occ = ReadFloat(row, map, "_atom_site.occupancy", defaultValue: 1f);
                    var b = ReadFloat(row, map, "_atom_site.B_iso_or_equiv", defaultValue: 0f);

                    if (string.IsNullOrWhiteSpace(element))
                    {
                        element = atomName.Trim().TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                        element = element.Length > 0 ? element[..1] : "C";
                    }

                    atoms.Add(new Atom(
                        serial > 0 ? serial : atoms.Count + 1,
                        atomName,
                        resn,
                        resi,
                        chainId,
                        element.ToUpperInvariant(),
                        new Vector3(x, y, z),
                        occ,
                        b));
                }

                return atoms;
            }
        }

        return [];
    }

    private static List<Bond> ReadStructConn(IReadOnlyList<CifBlock> blocks, IReadOnlyList<Atom> atoms)
    {
        var labelToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < atoms.Count; i++)
        {
            labelToIndex[$"{atoms[i].ChainId}:{atoms[i].ResidueSequence}:{atoms[i].Name}"] = i;
        }

        var bonds = new List<Bond>();
        var seen = new HashSet<(int, int)>();

        foreach (var block in blocks)
        {
            foreach (var loop in block.Loops)
            {
                if (!loop.Headers.Any(h => h.Contains("struct_conn", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var map = BuildColumnMap(loop.Headers);
                foreach (var row in loop.Rows)
                {
                    var aChain = ReadString(row, map, "_struct_conn.ptnr1_auth_asym_id", "_struct_conn.ptnr1_label_asym_id");
                    var aResi = ReadInt(row, map, "_struct_conn.ptnr1_auth_seq_id", "_struct_conn.ptnr1_label_seq_id");
                    var aName = ReadString(row, map, "_struct_conn.ptnr1_auth_atom_id", "_struct_conn.ptnr1_label_atom_id");
                    var bChain = ReadString(row, map, "_struct_conn.ptnr2_auth_asym_id", "_struct_conn.ptnr2_label_asym_id");
                    var bResi = ReadInt(row, map, "_struct_conn.ptnr2_auth_seq_id", "_struct_conn.ptnr2_label_seq_id");
                    var bName = ReadString(row, map, "_struct_conn.ptnr2_auth_atom_id", "_struct_conn.ptnr2_label_atom_id");

                    var keyA = $"{(aChain.Length > 0 ? aChain[0] : ' ')}:{aResi}:{aName}";
                    var keyB = $"{(bChain.Length > 0 ? bChain[0] : ' ')}:{bResi}:{bName}";
                    if (!labelToIndex.TryGetValue(keyA, out var indexA) ||
                        !labelToIndex.TryGetValue(keyB, out var indexB))
                    {
                        continue;
                    }

                    var pair = indexA < indexB ? (indexA, indexB) : (indexB, indexA);
                    if (seen.Add(pair))
                    {
                        bonds.Add(new Bond(pair.Item1, pair.Item2));
                    }
                }
            }
        }

        return bonds;
    }

    private static Dictionary<string, int> BuildColumnMap(IReadOnlyList<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Count; i++)
        {
            map[headers[i]] = i;
        }

        return map;
    }

    private static string ReadString(IReadOnlyList<string> row, Dictionary<string, int> map, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (map.TryGetValue(key, out var index) && index < row.Count)
            {
                return row[index].Trim().Trim('\'', '"');
            }
        }

        return string.Empty;
    }

    private static int ReadInt(IReadOnlyList<string> row, Dictionary<string, int> map, params string[] keys)
    {
        var text = ReadString(row, map, keys);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    private static float ReadFloat(IReadOnlyList<string> row, Dictionary<string, int> map, string key, float defaultValue = 0f)
    {
        if (!map.TryGetValue(key, out var index) || index >= row.Count)
        {
            return defaultValue;
        }

        var text = row[index].Trim().Trim('\'', '"');
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
    }
}

internal sealed class CifBlock
{
    public string Name { get; init; } = string.Empty;
    public List<CifLoop> Loops { get; } = [];
}

internal sealed class CifLoop
{
    public List<string> Headers { get; } = [];
    public List<List<string>> Rows { get; } = [];
}

internal static class CifTokenizer
{
    public static List<CifBlock> Parse(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var blocks = new List<CifBlock>();
        CifBlock? current = null;
        CifLoop? currentLoop = null;
        var inLoop = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("data_", StringComparison.OrdinalIgnoreCase))
            {
                current = new CifBlock { Name = line[5..] };
                blocks.Add(current);
                currentLoop = null;
                inLoop = false;
                continue;
            }

            if (current is null)
            {
                current = new CifBlock { Name = "default" };
                blocks.Add(current);
            }

            if (line.Equals("loop_", StringComparison.OrdinalIgnoreCase))
            {
                currentLoop = new CifLoop();
                current.Loops.Add(currentLoop);
                inLoop = true;
                continue;
            }

            if (inLoop && line.StartsWith('_'))
            {
                currentLoop!.Headers.Add(line.Split([' '], StringSplitOptions.RemoveEmptyEntries)[0]);
                continue;
            }

            if (inLoop && currentLoop is not null && currentLoop.Headers.Count > 0)
            {
                var values = SplitCifLine(line);
                if (values.Count > 0)
                {
                    currentLoop.Rows.Add(values);
                }

                continue;
            }

            inLoop = false;
        }

        return blocks;
    }

    private static List<string> SplitCifLine(string line)
    {
        var values = new List<string>();
        var current = new StringBuilder();
        var inQuote = false;
        var quoteChar = '\0';

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (!inQuote && (ch == '\'' || ch == '"'))
            {
                inQuote = true;
                quoteChar = ch;
                continue;
            }

            if (inQuote)
            {
                if (ch == quoteChar)
                {
                    inQuote = false;
                }
                else
                {
                    current.Append(ch);
                }

                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    values.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            values.Add(current.ToString());
        }

        return values;
    }
}
