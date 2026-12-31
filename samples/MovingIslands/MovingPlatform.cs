using Smoke.Assets.World;
using Smoke.Hosting;
using Smoke.Physics;
using System.Numerics;

namespace MovingIslands;

/// <summary>A kinematic platform whose path comes from the level: <c>travel</c>, <c>period</c>, <c>phase</c> and <c>spin</c>.</summary>
internal sealed class MovingPlatform
{
    private readonly PhysicsWorld _world;
    private readonly Entity _entity;
    private readonly Vector3 _origin, _pivotToCenter, _travel;
    private readonly Quaternion _orientation;
    private readonly double _period, _phase, _spin;
    private double _time;

    public MovingPlatform(PhysicsWorld world, Entity entity, CookedRegionEntity data)
    {
        var box = data.Collider ?? throw new InvalidDataException($"Platform '{data.EffectiveId}' needs collision.");
        _world = world;
        _entity = entity;
        _origin = data.WorldPosition;
        _orientation = entity.Orientation;
        _pivotToCenter = Vector3.Transform((Vector3)box.Center - _origin, Quaternion.Conjugate(_orientation));
        foreach (var extra in data.Extras)
        {
            switch (extra.Key)
            {
                case "travel": _travel = extra.Vector3Value ?? default; break;
                case "period": _period = extra.NumberValue ?? 0; break;
                case "phase": _phase = extra.NumberValue ?? 0; break;
                case "spin": _spin = (extra.NumberValue ?? 0) * Math.PI / 180; break;
            }
        }
        if (_travel != Vector3.Zero && !(_period > 0))
            throw new InvalidDataException($"Platform '{data.EffectiveId}' travels but has no period.");
        Evaluate(out var position, out var orientation);
        Body = world.AddKinematicBox(box.Size, Center(position, orientation), orientation);
        Present();
    }

    public PhysicsBodyId Body { get; }
    public Vector3 Position => _entity.Position;

    /// <summary>Aims the body at the pose it reaches when the physics world steps.</summary>
    public void Drive(float deltaTime)
    {
        _time += deltaTime;
        Evaluate(out var position, out var orientation);
        _world.DriveKinematicBody(Body, Center(position, orientation), orientation, deltaTime);
    }

    public void Present()
    {
        var state = _world.GetBodyState(Body);
        _entity.Orientation = state.Orientation;
        _entity.Position = state.Position - Vector3.Transform(_pivotToCenter, state.Orientation);
    }

    public void Reset()
    {
        _time = 0;
        Evaluate(out var position, out var orientation);
        _world.SetBodyPose(Body, Center(position, orientation), orientation, resetVelocity: true);
        Present();
        _entity.ResetMotion();
    }

    private Vector3 Center(Vector3 position, Quaternion orientation) => position + Vector3.Transform(_pivotToCenter, orientation);

    private void Evaluate(out Vector3 position, out Quaternion orientation)
    {
        // Eases at both ends. The phase is a fraction of the period.
        var along = _period > 0 ? .5 - .5 * Math.Cos(Math.Tau * (_time / _period + _phase)) : 0;
        position = _origin + _travel * (float)along;
        orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY,
            (float)Math.IEEERemainder(_spin * _time, Math.Tau)) * _orientation);
    }
}
