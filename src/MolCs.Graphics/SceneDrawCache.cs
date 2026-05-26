using MolCs.Scene;
using Vortice.Direct3D11;

namespace MolCs.Graphics;

internal sealed class GpuMesh : IDisposable
{
    public required ID3D11Buffer VertexBuffer { get; init; }
    public ID3D11Buffer? IndexBuffer { get; init; }
    public int IndexCount { get; init; }
    public int VertexCount { get; init; }
    public bool IsIndexed { get; init; }

    public void Dispose()
    {
        VertexBuffer.Dispose();
        IndexBuffer?.Dispose();
    }
}

internal enum DrawKind
{
    Sphere,
    Stick,
    Line
}

internal sealed class SceneDrawCache
{
    private readonly Dictionary<(MoleculeVisual Visual, DrawKind Kind), GpuMesh> _meshes = new();

    public void Upload(ID3D11Device device, MoleculeVisual visual)
    {
        if (visual.Spheres is not null)
        {
            _meshes[(visual, DrawKind.Sphere)] = CreateIndexedMesh(device, visual.Spheres);
        }

        if (visual.Sticks is not null)
        {
            _meshes[(visual, DrawKind.Stick)] = CreateIndexedMesh(device, visual.Sticks);
        }

        if (visual.Lines is not null)
        {
            _meshes[(visual, DrawKind.Line)] = CreateLineMesh(device, visual.Lines);
        }
    }

    public bool TryGetMesh(MoleculeVisual visual, DrawKind kind, out GpuMesh mesh) =>
        _meshes.TryGetValue((visual, kind), out mesh!);

    public void Dispose()
    {
        foreach (var mesh in _meshes.Values)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
    }

    private static GpuMesh CreateIndexedMesh(ID3D11Device device, Representations.MeshBatch batch)
    {
        var indices = FlipTriangleWinding(batch.Indices);
        return new GpuMesh
        {
            VertexBuffer = CreateBuffer(device, batch.Vertices, BindFlags.VertexBuffer),
            IndexBuffer = CreateBuffer(device, indices, BindFlags.IndexBuffer),
            IndexCount = indices.Length,
            IsIndexed = true
        };
    }

    private static uint[] FlipTriangleWinding(uint[] indices)
    {
        var flipped = new uint[indices.Length];
        Array.Copy(indices, flipped, indices.Length);
        for (var i = 0; i < flipped.Length; i += 3)
        {
            (flipped[i + 1], flipped[i + 2]) = (flipped[i + 2], flipped[i + 1]);
        }

        return flipped;
    }

    private static GpuMesh CreateLineMesh(ID3D11Device device, Representations.LineBatch batch)
    {
        return new GpuMesh
        {
            VertexBuffer = CreateBuffer(device, batch.Vertices, BindFlags.VertexBuffer),
            VertexCount = batch.VertexCount,
            IsIndexed = false
        };
    }

    private static ID3D11Buffer CreateBuffer<T>(ID3D11Device device, T[] data, BindFlags bindFlags)
        where T : unmanaged
    {
        return device.CreateBuffer(data, bindFlags, ResourceUsage.Default, CpuAccessFlags.None);
    }
}
