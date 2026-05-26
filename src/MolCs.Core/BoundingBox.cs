using System.Numerics;

namespace MolCs.Core;

public readonly struct BoundingBox
{
    public Vector3 Min { get; }
    public Vector3 Max { get; }

    public BoundingBox(Vector3 min, Vector3 max)
    {
        Min = min;
        Max = max;
    }

    public Vector3 Center => (Min + Max) * 0.5f;

    public float Extent => MathF.Max(Max.X - Min.X, MathF.Max(Max.Y - Min.Y, Max.Z - Min.Z));

    public static BoundingBox FromPoints(IReadOnlyList<Vector3> points)
    {
        if (points.Count == 0)
        {
            return new BoundingBox(Vector3.Zero, Vector3.Zero);
        }

        var min = points[0];
        var max = points[0];
        for (var i = 1; i < points.Count; i++)
        {
            min = Vector3.Min(min, points[i]);
            max = Vector3.Max(max, points[i]);
        }

        return new BoundingBox(min, max);
    }
}
