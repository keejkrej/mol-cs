using MolCs.Core;
using MolCs.Representations;

namespace MolCs.Scene;

public sealed class MoleculeVisual
{
    public MoleculeVisual(SceneObject sceneObject)
    {
        SceneObject = sceneObject;
        Rebuild();
    }

    public SceneObject SceneObject { get; }
    public LineBatch? Lines { get; private set; }
    public MeshBatch? Sticks { get; private set; }
    public MeshBatch? Spheres { get; private set; }

    public void Rebuild()
    {
        var molecule = SceneObject.Molecule;
        var reps = SceneObject.EnabledRepresentations;
        Spheres = reps.HasFlag(RepresentationFlags.Spheres)
            ? SphereMeshBuilder.BuildMesh(molecule)
            : null;
        Sticks = reps.HasFlag(RepresentationFlags.Sticks)
            ? StickMeshBuilder.BuildMesh(molecule)
            : null;
        Lines = reps.HasFlag(RepresentationFlags.Lines)
            ? LineMeshBuilder.Build(molecule)
            : null;
    }
}

public sealed class SceneService
{
    private readonly List<MoleculeVisual> _objects = [];

    public IReadOnlyList<MoleculeVisual> Objects => _objects;
    public OrbitCamera Camera { get; } = new();

    public event Action? Changed;

    public void Clear()
    {
        _objects.Clear();
        Changed?.Invoke();
    }

    public SceneObject Add(Molecule molecule, float aspectRatio = 1.333f)
    {
        var sceneObject = new SceneObject(molecule);
        _objects.Add(new MoleculeVisual(sceneObject));
        FitToAll(aspectRatio);
        Changed?.Invoke();
        return sceneObject;
    }

    public void Remove(MoleculeVisual visual)
    {
        _objects.Remove(visual);
        Changed?.Invoke();
    }

    public void FitToAll(float aspectRatio = 1.333f)
    {
        if (_objects.Count == 0)
        {
            Camera.Reset();
            return;
        }

        var min = new System.Numerics.Vector3(float.MaxValue);
        var max = new System.Numerics.Vector3(float.MinValue);
        foreach (var visual in _objects.Where(v => v.SceneObject.IsVisible))
        {
            var bounds = visual.SceneObject.Molecule.Bounds;
            min = System.Numerics.Vector3.Min(min, bounds.Min);
            max = System.Numerics.Vector3.Max(max, bounds.Max);
        }

        if (min.X <= max.X)
        {
            Camera.FitToBounds(min, max, aspectRatio);
        }
    }

    public void NotifyChanged() => Changed?.Invoke();
}
