using Game.Combat;
using Game.Movement;
using Game.Simulation.Poses;

namespace Game.Simulation;

/// <summary>
/// One tick of one player: the view kept within a slide's limit, the weapon first, then movement, then the
/// body's pose. Aim afterwards reads <see cref="PlayerState.Yaw"/>, the yaw the tick used.
/// </summary>
public static class PlayerSimulation
{
    public static AttackKind Step(ref PlayerState state, in PlayerInput sent, in CollisionScene scene)
    {
        var input = sent.WithYaw(PlayerMovement.LimitYaw(state, sent.Yaw));
        var previousStance = state.Stance;
        var wasReloading = state.IsReloading;
        var emote = Emotes.Pressed(input, state.HeldButtons);
        var attack = PlayerCombat.Step(ref state, input);
        var onGround = PlayerMovement.Step(ref state, input, scene);
        state.OnGround = onGround;
        PlayerAnimation.Step(
            ref state,
            onGround,
            previousStance,
            wasReloading,
            PlayerMovement.IsMoving(input),
            attack,
            emote);
        return attack;
    }
}
