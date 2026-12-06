using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

/// <summary>
///     Cyclops alerts outside (COOP_FEATURES_SPEC T6): the Cyclops' critical warnings reach its crew who are outside it.
///     <list type="bullet">
///         <item>
///             <b>Detected</b> in the game that holds the sub's lock, the only one that applies its damage
///             (<c>SubRoot_OnTakeDamage_Patch</c>: creature attack, hull low, hull critical, abandon ship) and starts its
///             fires (<c>SubFire_CreateFire_Patch</c>). The game's own lines need the player aboard
///             (<c>VoiceNotificationManager.PlayVoiceNotification</c>), so they are sent to the server whatever the local
///             player does; the server picks the crew outside (<c>CyclopsAlertService</c>).
///         </item>
///         <item>
///             <b>Played</b> where the server sends it, unless the player is in that sub (then the game's own line plays):
///             the sub's own voice line, at the listener (the sub's position would be out of earshot), and its subtitle
///             tagged with the sub's name. The line's own interval (<c>VoiceNotification.minInterval</c>) and the game's
///             spacing between lines (<c>VoiceNotificationManager.voSpacing</c>) hold as aboard; abandon ship cuts the
///             queue as in the game.
///         </item>
///     </list>
/// </summary>
public class CyclopsAlerts
{
    public const string SUBTITLE_KEY = "Nitrox_CyclopsAlertOutside";

    /// <summary>
    ///     For a sub nobody named: a new Cyclops' hull name is empty (<c>SubRoot.GetSubName</c>) until it is named at its
    ///     name console.
    /// </summary>
    public const string SUBTITLE_KEY_UNNAMED = "Nitrox_CyclopsAlertOutsideUnnamed";

    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly List<QueuedAlert> queue = [];
    private bool speaking;

    public CyclopsAlerts(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    /// <summary>
    ///     <see cref="SubRoot.OnTakeDamage" /> ran in this game (only the lock holder's game runs it).
    /// </summary>
    /// <param name="oldHealthFraction">The sub's <c>oldHPPercent</c> before the hit.</param>
    public void OnSubDamaged(SubRoot subRoot, DamageInfo damageInfo, float oldHealthFraction)
    {
        if (!subRoot.isCyclops || !subRoot.live)
        {
            return;
        }
        // In the game's order: the hull line plays at once, the creature warning from the helm's next Update
        CyclopsAlertKind? hullAlert = CyclopsAlertRules.HullAlert(oldHealthFraction, subRoot.live.GetHealthFraction(), subRoot.live.health);
        if (hullAlert.HasValue)
        {
            Send(subRoot, hullAlert.Value);
        }
        if (CyclopsAlertRules.IsCreatureAttack(damageInfo.type, damageInfo.damage))
        {
            Send(subRoot, CyclopsAlertKind.CreatureAttack);
        }
    }

    /// <summary>
    ///     A fire broke out in the sub (this game holds its lock: only that game creates fires).
    /// </summary>
    public void OnFireStarted(SubRoot subRoot)
    {
        if (subRoot && subRoot.isCyclops)
        {
            Send(subRoot, CyclopsAlertKind.Fire);
        }
    }

    /// <summary>
    ///     The server sent an alert of a Cyclops whose crew this player is, while outside it.
    /// </summary>
    public void Play(NitroxId cyclopsId, CyclopsAlertKind kind)
    {
        if (!NitroxEntity.TryGetComponentFrom(cyclopsId, out SubRoot subRoot))
        {
            Log.Debug($"[{nameof(CyclopsAlerts)}] {kind} of Cyclops {cyclopsId}, which isn't loaded here");
            return;
        }
        VoiceNotification notification = CyclopsAlertRules.GetNotification(subRoot, kind);
        if (!notification)
        {
            return;
        }
        if (kind == CyclopsAlertKind.AbandonShip)
        {
            // As game:SubRoot.OnTakeDamage: the queue is cleared and the line plays at once
            queue.Clear();
            Say(subRoot, notification);
            return;
        }
        if (queue.Exists(alert => alert.Notification == notification))
        {
            return;
        }
        queue.Add(new QueuedAlert(subRoot, notification));
        if (!speaking)
        {
            speaking = true;
            CoroutineHost.StartCoroutine(SpeakQueued());
        }
    }

    private void Send(SubRoot subRoot, CyclopsAlertKind kind)
    {
        if (subRoot.TryGetNitroxId(out NitroxId id) && simulationOwnership.HasAnyLockType(id))
        {
            packetSender.Send(new CyclopsAlert(id, kind));
        }
    }

    /// <summary>
    ///     As game:VoiceNotificationManager's queue: one line, then <c>voSpacing</c> seconds until the next.
    /// </summary>
    private IEnumerator SpeakQueued()
    {
        while (queue.Count > 0)
        {
            QueuedAlert alert = queue[0];
            queue.RemoveAt(0);
            if (Say(alert.SubRoot, alert.Notification))
            {
                yield return new WaitForSeconds(alert.SubRoot.voiceNotificationManager ? alert.SubRoot.voiceNotificationManager.voSpacing : 5f);
            }
        }
        speaking = false;
    }

    /// <summary>
    ///     As game:VoiceNotification.Play, but the subtitle names the sub and the voice plays where the player listens.
    /// </summary>
    /// <returns>False if it didn't play: the sub is gone, the player is aboard now, or the line played too recently.</returns>
    private static bool Say(SubRoot subRoot, VoiceNotification notification)
    {
        if (!subRoot || !notification || !Player.main || Player.main.currentSub == subRoot || subRoot.subDestroyed || !DayNightCycle.main)
        {
            return false;
        }
        float now = DayNightCycle.main.timePassedAsFloat;
        if (now < notification.timeNextPlay)
        {
            return false;
        }
        notification.timeNextPlay = now + notification.minInterval;

        string subName = subRoot.GetSubName();
        string line = Language.main.Get(notification.text);
        if (string.IsNullOrWhiteSpace(subName))
        {
            Subtitles.Add(SUBTITLE_KEY_UNNAMED, [line]);
        }
        else
        {
            Subtitles.Add(SUBTITLE_KEY, [subName.Trim(), line]);
        }
        if (notification.sound)
        {
            FMODUWE.PlayOneShot(notification.sound, MainCamera.camera ? MainCamera.camera.transform.position : Player.main.transform.position);
        }
        return true;
    }

    private readonly record struct QueuedAlert(SubRoot SubRoot, VoiceNotification Notification);
}
