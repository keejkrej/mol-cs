using MolCs.Graphics.Tests;
using Xunit;
using Xunit.Abstractions;

namespace MolCs.Graphics.Tests;

public class StickRenderSmokeTests(ITestOutputHelper output)
{
    [Fact]
    public void Water_sticks_render_solid_offscreen()
    {
        var result = OffscreenRenderSmoke.RunSticks(WaterPath());
        output.WriteLine(result.Message);
        output.WriteLine($"indices={result.SphereIndices} viewport={result.ViewportWidth}x{result.ViewportHeight}");
        output.WriteLine($"center pixel RGB=({result.CenterR},{result.CenterG},{result.CenterB})");
        Assert.True(result.Success, result.Message);
    }

    private static string WaterPath() =>
        Path.Combine(AppContext.BaseDirectory, "assets", "water.pdb");
}
