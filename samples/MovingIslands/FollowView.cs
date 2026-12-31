using Smoke.Camera;
using Smoke.Mathematics;
using Smoke.Physics;
using System.Numerics;

namespace MovingIslands;

/// <summary>An orbit camera that stops short of geometry and smooths the height of jumps.</summary>
internal sealed class FollowView : ThirdPersonCameraBase
{
    private const float Radius = .2f;
    private float _reach, _height;

    public Camera3D Camera { get; private set; }

    public void Reset(Vector3 feet, float yaw)
    {
        Yaw = yaw;
        Pitch = -.32f;
        Distance = 7;
        _reach = float.PositiveInfinity;
        _height = feet.Y;
        Follow(feet, null, 0);
    }

    public void Follow(Vector3 feet, PhysicsWorld? world, float deltaTime)
    {
        _height += (feet.Y - _height) * (1 - MathF.Exp(-10 * deltaTime));
        var pivot = new Vector3(feet.X, _height + 1.4f, feet.Z);
        var forward = ComputeOrbitForward(Yaw, Pitch);
        var clear = Distance;
        if (world is not null && world.SweepSphere(pivot, Radius, -forward * Distance,
                CollisionLayer.All & ~CollisionLayer.Character, out var fraction))
            clear = fraction * Distance;
        _reach = float.IsFinite(_reach) ? UpdateBoomReach(_reach, clear, 8, deltaTime) : clear;
        Camera = new(pivot - forward * _reach, pivot, Vector3.UnitY, DefaultVerticalFovRadians, .05f, 300);
    }
}
