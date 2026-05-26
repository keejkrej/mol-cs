using System.Numerics;

namespace MolCs.Representations;

public static class MeshVertexLayout
{
    public const uint Stride = 36;
}

internal static class MeshVertexWriter
{
    public const uint Stride = MeshVertexLayout.Stride;

    public static void Write(List<float> vertices, Vector3 position, Vector3 normal, Vector3 color)
    {
        vertices.Add(position.X);
        vertices.Add(position.Y);
        vertices.Add(position.Z);
        vertices.Add(normal.X);
        vertices.Add(normal.Y);
        vertices.Add(normal.Z);
        vertices.Add(color.X);
        vertices.Add(color.Y);
        vertices.Add(color.Z);
    }
}
