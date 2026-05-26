using MolCs.Core;
using MolCs.Formats;
using Xunit;

namespace MolCs.Formats.Tests;

public class PdbReaderTests
{
    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void Read_1ehz5_parses_atoms()
    {
        var molecule = PdbReader.Read(FixturePath("1ehz-5.pdb"));

        Assert.Equal("1ehz-5", molecule.Name);
        Assert.True(molecule.Atoms.Count >= 100);
        Assert.Contains(molecule.Atoms, atom => atom.Element == "P");
    }

    [Fact]
    public void Read_1ehz5_infers_or_reads_bonds()
    {
        var molecule = PdbReader.Read(FixturePath("1ehz-5.pdb"));
        Assert.True(molecule.Bonds.Count > 0);
    }

    [Fact]
    public void Parse_extracts_coordinates()
    {
        var lines = File.ReadAllLines(FixturePath("1ehz-5.pdb"));
        var molecule = PdbReader.Parse(lines, "test");

        var first = molecule.Atoms[0];
        Assert.Equal(50.626f, first.Position.X, precision: 3);
        Assert.Equal(49.730f, first.Position.Y, precision: 3);
        Assert.Equal(50.573f, first.Position.Z, precision: 3);
    }

    [Fact]
    public void Water_infers_only_oxygen_hydrogen_bonds_for_first_molecule()
    {
        var molecule = PdbReader.Read(WaterFixturePath());
        var localBonds = molecule.Bonds
            .Where(b => b.AtomIndexA < 3 && b.AtomIndexB < 3)
            .ToList();

        Assert.Equal(2, localBonds.Count);
        Assert.All(localBonds, bond =>
        {
            var a = molecule.Atoms[bond.AtomIndexA];
            var b = molecule.Atoms[bond.AtomIndexB];
            Assert.True(
                (a.Element == "O" && b.Element == "H") || (a.Element == "H" && b.Element == "O"));
        });
        Assert.DoesNotContain(molecule.Bonds, bond =>
        {
            var a = molecule.Atoms[bond.AtomIndexA];
            var b = molecule.Atoms[bond.AtomIndexB];
            return a.Element == "H" && b.Element == "H";
        });
    }

    private static string WaterFixturePath() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "water.pdb");
}

public class CifReaderTests
{
    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void Read_1bna_parses_atoms()
    {
        var molecule = CifReader.Read(FixturePath("1bna.cif"));

        Assert.Equal("1bna", molecule.Name);
        Assert.True(molecule.Atoms.Count > 100);
        Assert.Contains(molecule.Atoms, atom => atom.ResidueName == "DC" || atom.ResidueName == "DG");
    }

    [Fact]
    public void Read_1bna_has_bonds()
    {
        var molecule = CifReader.Read(FixturePath("1bna.cif"));
        Assert.True(molecule.Bonds.Count > 0);
    }
}

public class RepresentationTests
{
    [Fact]
    public void Builders_create_geometry_for_small_molecule()
    {
        var molecule = PdbReader.Parse(File.ReadAllLines(FixturePath("1ehz-5.pdb")), "1ehz-5");
        var lines = MolCs.Representations.LineMeshBuilder.Build(molecule);
        var sticks = MolCs.Representations.StickMeshBuilder.BuildMesh(molecule);
        var spheres = MolCs.Representations.SphereMeshBuilder.BuildMesh(molecule);

        Assert.True(lines.VertexCount > 0);
        Assert.True(sticks.Indices.Length > 0);
        Assert.True(spheres.Indices.Length > 0);
    }

    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
}
