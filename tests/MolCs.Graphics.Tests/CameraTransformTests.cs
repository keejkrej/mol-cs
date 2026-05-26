using System.Numerics;
using MolCs.Formats;
using MolCs.Scene;
using Xunit;

namespace MolCs.Graphics.Tests;

public class CameraTransformTests
{
    [Fact]
    public void Water_first_atom_projects_inside_clip_space()
    {
        var molecule = PdbReader.Read(Path.Combine(AppContext.BaseDirectory, "assets", "water.pdb"));
        var scene = new SceneService();
        scene.Add(molecule, 960f / 720f);

        var pos = molecule.Atoms[0].Position;
        var aspect = 960f / 720f;
        var view = scene.Camera.ViewMatrix;
        var proj = scene.Camera.GetProjectionMatrix(aspect);
        var viewProj = view * proj;

        var rowClip = Vector4.Transform(new Vector4(pos, 1f), viewProj);
        Assert.True(rowClip.W > 0, $"Behind camera: w={rowClip.W}");

        var ndc = rowClip / rowClip.W;
        Assert.InRange(ndc.X, -1.5f, 1.5f);
        Assert.InRange(ndc.Y, -1.5f, 1.5f);
        Assert.InRange(ndc.Z, 0f, 1.05f);
    }
}
