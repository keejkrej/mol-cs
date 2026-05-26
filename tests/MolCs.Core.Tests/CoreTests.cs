using MolCs.Core;
using Xunit;

namespace MolCs.Core.Tests;

public class BoundingBoxTests
{
    [Fact]
    public void FromPoints_computes_center_and_extent()
    {
        var bounds = BoundingBox.FromPoints([
            new System.Numerics.Vector3(0, 0, 0),
            new System.Numerics.Vector3(10, 4, 2)
        ]);

        Assert.Equal(new System.Numerics.Vector3(5, 2, 1), bounds.Center);
        Assert.Equal(10f, bounds.Extent);
    }
}

public class ElementColorsTests
{
    [Fact]
    public void ForAtom_uses_cpk_for_carbon()
    {
        var atom = new Atom(1, "CA", "ALA", 1, 'A', "C", new System.Numerics.Vector3(0, 0, 0));
        var color = ElementColors.ForAtom(atom);
        Assert.Equal(0.56f, color.X, precision: 2);
    }
}
