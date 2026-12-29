using Game.Combat;
using Game.Movement;

namespace Game.Simulation;

/// <summary>One tick of one player: the weapon first, then movement, then the body's pose.</summary>
public static class PlayerSimulation
{
    public static AttackKind Step(ref PlayerState state, in PlayerInput input, in CollisionScene scene)
    {
        var previousStance = state.Stance;
        var wasReloading = state.IsReloading;
        var attack = PlayerCombat.Step(ref state, input);
        var onGround = PlayerMovement.Step(ref state, input, scene);
        PlayerAnimation.Step(ref state, onGround, previousStance, wasReloading);
        return attack;
    }
}
