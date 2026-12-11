using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
///     A downed partner's body (COOP_FEATURES_SPEC T1): it collapses with the game's <c>player_death</c> animation and
///     stays down. It makes no sound of its own (proposed 2026-12-11): a pain sound from it every few seconds was the
///     game's own player voice, heard without a direction, so it sounded as if you were the one hurt. The rescuer follows
///     the distress call instead (<see cref="PartnerSignal" />).
/// </summary>
/// <remarks>
///     The death clips play once (about 1.2 s) and the animator's "Death" layer then goes back to its empty state (A0
///     probe), so the trigger alone gives a collapse, not a lying body. The pose is held by stopping the animator near
///     the clip's end; if the clip was already left, it is played again at that point first. Revived: the animator runs
///     on, the clip ends and the body gets up.
/// </remarks>
public class DownedPose : MonoBehaviour
{
    public const string DEATH_LAYER = "Death";
    public const string DEATH_TRIGGER = "player_death";

    /// <summary>
    ///     Where in the death clip (normalized time) the pose is held.
    /// </summary>
    public const float HOLD_AT = 0.9f;

    private Animator animator;
    private int layer = -1;
    private int deathStateHash;

    /// <summary>
    ///     The animator is stopped in the collapsed pose (for the dev bridge).
    /// </summary>
    public bool Held { get; private set; }

    public bool Active => enabled;

    public void Begin(RemotePlayer player)
    {
        animator = player.PlayerModel.GetComponent<Animator>();
        layer = animator.GetLayerIndex(DEATH_LAYER);
        animator.speed = 1f;
        animator.SetTrigger(DEATH_TRIGGER);
        Held = false;
        deathStateHash = 0;
        enabled = true;
    }

    public void End()
    {
        if (animator)
        {
            animator.ResetTrigger(DEATH_TRIGGER);
            animator.speed = 1f;
        }
        Held = false;
        enabled = false;
    }

    public void Update()
    {
        if (!animator)
        {
            return;
        }
        if (!Held && layer >= 0)
        {
            HoldWhenCollapsed();
        }
    }

    public void OnDisable()
    {
        if (animator)
        {
            animator.speed = 1f;
        }
    }

    private void HoldWhenCollapsed()
    {
        bool inClip = animator.GetCurrentAnimatorClipInfoCount(layer) > 0 && !animator.IsInTransition(layer);
        if (inClip)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            deathStateHash = state.fullPathHash;
            if (state.normalizedTime >= HOLD_AT)
            {
                Hold();
            }
        }
        else if (deathStateHash != 0)
        {
            // The clip ended between two frames: back to its end, then hold
            animator.Play(deathStateHash, layer, HOLD_AT);
            Hold();
        }
    }

    private void Hold()
    {
        animator.speed = 0f;
        Held = true;
    }
}
