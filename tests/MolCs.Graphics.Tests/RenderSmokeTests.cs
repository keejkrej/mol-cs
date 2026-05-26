using MolCs.Graphics.Tests;
using Xunit;
using Xunit.Abstractions;

namespace MolCs.Graphics.Tests;

public class RenderSmokeTests(ITestOutputHelper output)
{
    private static string WaterPath() =>
        Path.Combine(AppContext.BaseDirectory, "assets", "water.pdb");

    [Fact]
    public void Water_pdb_renders_non_clear_pixels_offscreen()
    {
        var result = OffscreenRenderSmoke.Run(WaterPath());
        output.WriteLine(result.Message);
        output.WriteLine($"atoms={result.Atoms} bonds={result.Bonds} indices={result.SphereIndices}");
        output.WriteLine($"viewport={result.ViewportWidth}x{result.ViewportHeight} cameraDist={result.CameraDistance:F2}");
        output.WriteLine($"center pixel RGB=({result.CenterR},{result.CenterG},{result.CenterB})");

        Assert.True(result.Atoms > 0);
        Assert.True(result.SphereIndices > 0);
        Assert.True(result.Success, result.Message);
    }
}
