using Smoke.Camera;
using Smoke.Mathematics;
using Smoke.Physics;
using System.Numerics;

namespace ThirdPerson;

internal sealed class Orbit : ThirdPersonCameraBase
{
    internal const float Radius = .15f;
    private ShoulderSwapController _shoulder;
    private float _reach = float.PositiveInfinity;

    internal float Reach => _reach;
    internal float Desired { get; private set; }
    internal void Swap() => _shoulder.Toggle();

    internal void Reset()
    {
        _shoulder.Reset();
        _reach = float.PositiveInfinity;
        Yaw = 0;
        Pitch = -.18f;
        Distance = 3;
    }

    internal Camera3D Resolve(Vector3 pivot, ICollisionQueries? world, Vector3 shake, float dt)
    {
        var forward = ComputeOrbitForward(Yaw, Pitch);
        var right = new Vector3(MathF.Cos(Yaw), 0, -MathF.Sin(Yaw));
        var offset = right * (.48f * _shoulder.Step(dt)) - forward * Distance + shake;
        Desired = offset.Length();
        var direction = Desired > 1e-5f ? offset / Desired : Vector3.Zero;
        // Sweep the final diagonal once, including all shoulder and impact motion.
        var clear = direction == Vector3.Zero ? 0 : Desired;
        if (clear > 0 && world != null &&
            world.SweepSphere(pivot, Radius, offset, CollisionLayer.All & ~CollisionLayer.Character, out var fraction))
            clear = MathF.Max(0, fraction * Desired - .005f);

        _reach = float.IsFinite(_reach) ? UpdateBoomReach(_reach, clear, 8, dt) : clear;
        var eye = pivot + direction * _reach;
        return new(eye, eye + forward, Vector3.UnitY, DefaultVerticalFovRadians, .04f, 100);
    }
}
