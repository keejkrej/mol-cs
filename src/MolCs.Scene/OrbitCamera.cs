using System.Numerics;

namespace MolCs.Scene;

public sealed class OrbitCamera
{
    private Vector3 _target = Vector3.Zero;
    private float _distance = 50f;
    private float _yaw = 0.7853982f;
    private float _pitch = 0.5235988f;

    public float FieldOfViewRadians { get; set; } = MathF.PI / 4f;
    public float NearPlane { get; set; } = 0.1f;
    public float FarPlane { get; set; } = 10_000f;
    public float MinDistance { get; set; } = 1f;
    public float MaxDistance { get; set; } = 5_000f;

    public Vector3 Target
    {
        get => _target;
        set => _target = value;
    }

    public float Distance
    {
        get => _distance;
        set => _distance = Math.Clamp(value, MinDistance, MaxDistance);
    }

    public Vector3 Position
    {
        get
        {
            var cosPitch = MathF.Cos(_pitch);
            var offset = new Vector3(
                _distance * cosPitch * MathF.Sin(_yaw),
                _distance * MathF.Sin(_pitch),
                _distance * cosPitch * MathF.Cos(_yaw));
            return _target + offset;
        }
    }

    public Matrix4x4 ViewMatrix => Matrix4x4.CreateLookAt(Position, _target, Vector3.UnitY);

    public Matrix4x4 GetProjectionMatrix(float aspectRatio) =>
        Matrix4x4.CreatePerspectiveFieldOfView(FieldOfViewRadians, aspectRatio, NearPlane, FarPlane);

    public void Rotate(float deltaX, float deltaY)
    {
        _yaw += deltaX * 0.01f;
        _pitch = Math.Clamp(_pitch + deltaY * 0.01f, -1.45f, 1.45f);
    }

    public void Pan(float deltaX, float deltaY)
    {
        var view = ViewMatrix;
        var right = Vector3.Normalize(new Vector3(view.M11, view.M21, view.M31));
        var up = Vector3.Normalize(new Vector3(view.M12, view.M22, view.M32));
        var scale = _distance * 0.002f;
        _target -= right * deltaX * scale;
        _target += up * deltaY * scale;
    }

    public void Zoom(float delta)
    {
        Distance *= MathF.Pow(0.9f, delta);
    }

    public void FitToBounds(Vector3 min, Vector3 max, float aspectRatio)
    {
        _target = (min + max) * 0.5f;
        var halfSize = (max - min) * 0.5f;
        var radius = halfSize.Length();
        if (radius <= 0.001f)
        {
            radius = 5f;
        }

        aspectRatio = MathF.Max(aspectRatio, 0.05f);
        var tanHalfFovY = MathF.Tan(FieldOfViewRadians * 0.5f);
        var tanHalfFovX = tanHalfFovY * aspectRatio;
        var distanceForHeight = radius / tanHalfFovY;
        var distanceForWidth = radius / tanHalfFovX;
        _distance = Math.Clamp(MathF.Max(distanceForHeight, distanceForWidth) * 1.15f, MinDistance, MaxDistance);
        _yaw = 0.7853982f;
        _pitch = 0.5235988f;
        NearPlane = MathF.Max(0.01f, _distance * 0.001f);
        FarPlane = MathF.Max(NearPlane * 100f, _distance * 20f);
    }

    public void Reset()
    {
        _target = Vector3.Zero;
        _distance = 50f;
        _yaw = 0.7853982f;
        _pitch = 0.5235988f;
    }
}
