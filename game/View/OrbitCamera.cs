using Godot;

namespace MineBoss.Game.View;

// Angled overhead camera (UI-01): orbits a ground target, never controls an avatar.
public partial class OrbitCamera : Camera3D
{
    private const float RotateDegreesPerPixel = 0.3f;
    private const float MinPitch = 12f, MaxPitch = 85f;
    private const float MinDistance = 6f, MaxDistance = 260f;

    private Vector3 _target;
    private Vector3 _boundsMin, _boundsMax;
    private float _yaw = 35f, _pitch = 42f, _distance = 110f;
    private bool _rotating, _panning;

    public void Setup(Vector3 target, Vector3 boundsMin, Vector3 boundsMax)
    {
        _target = target;
        _boundsMin = boundsMin;
        _boundsMax = boundsMax;
        Far = 2000f;
        UpdateTransform();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } b:
                _rotating = b.Pressed;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } b:
                _panning = b.Pressed;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                _distance = Mathf.Max(MinDistance, _distance * 0.9f);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                _distance = Mathf.Min(MaxDistance, _distance * 1.1f);
                break;
            case InputEventMouseMotion motion when _rotating:
                _yaw -= motion.Relative.X * RotateDegreesPerPixel;
                _pitch = Mathf.Clamp(_pitch + motion.Relative.Y * RotateDegreesPerPixel, MinPitch, MaxPitch);
                break;
            case InputEventMouseMotion motion when _panning:
                // Scale with distance so dragging feels like grabbing the ground at any zoom.
                Pan(new Vector2(-motion.Relative.X, motion.Relative.Y) * _distance * 0.0016f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        var input = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) input.Y += 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) input.Y -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) input.X += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) input.X -= 1;
        if (input != Vector2.Zero)
            Pan(input.Normalized() * _distance * 0.8f * (float)delta);

        UpdateTransform();
    }

    // x = screen right, y = screen up/forward, both in world metres along the ground.
    private void Pan(Vector2 amount)
    {
        float yaw = Mathf.DegToRad(_yaw);
        var right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        var forward = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        _target += right * amount.X + forward * amount.Y;
        _target = _target.Clamp(_boundsMin, _boundsMax);
    }

    private void UpdateTransform()
    {
        var orbit = Basis.FromEuler(new Vector3(-Mathf.DegToRad(_pitch), Mathf.DegToRad(_yaw), 0));
        Position = _target + orbit * new Vector3(0, 0, _distance);
        LookAt(_target, Vector3.Up);
    }
}
