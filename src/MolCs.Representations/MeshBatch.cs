using System.Numerics;

namespace MolCs.Representations;

public sealed class MeshBatch
{
    public required float[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    public PrimitiveTopology Topology { get; init; } = PrimitiveTopology.TriangleList;
}

public sealed class LineBatch
{
    public required float[] Vertices { get; init; }
    public int VertexCount { get; init; }
}

public sealed class SphereImpostorBatch
{
    public required float[] Centers { get; init; }
    public required float[] Colors { get; init; }
    public required float[] Radii { get; init; }
    public int InstanceCount { get; init; }
}

public sealed class CylinderInstanceBatch
{
    public required float[] Starts { get; init; }
    public required float[] Ends { get; init; }
    public required float[] Colors { get; init; }
    public float Radius { get; init; }
    public int InstanceCount { get; init; }
}

public enum PrimitiveTopology
{
    TriangleList,
    LineList
}
