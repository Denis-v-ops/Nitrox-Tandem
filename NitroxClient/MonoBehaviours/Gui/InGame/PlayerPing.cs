using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Gui.InGame;

/// <summary>
///     A player's context ping (COOP_FEATURES_SPEC F2): a <see cref="PingInstance" /> that lasts <see cref="Lifetime" />
///     seconds, or until the partner arrives for a "come here" ping. A ping on a creature, an item or a player follows it
///     while this game has it, and shows in the world as a <see cref="PlayerPingPulse" />.
/// </summary>
public class PlayerPing : MonoBehaviour
{
    private const float ARRIVAL_CHECK_INTERVAL = 0.25f;

    /// <summary>
    ///     A soft short ping, the game's own for "found something" (its metal detector, <c>LootSensor</c>, plays it at half
    ///     volume at the find). Played <see cref="PingRules.SOUND_DISTANCE" /> toward the ping, so it is heard from the
    ///     ping's side.
    /// </summary>
    public const string PING_SOUND = "event:/interface/ping";

    /// <summary>The sound's reach around where it plays (FMOD's maximum distance for a 3D event).</summary>
    private const float PING_SOUND_RADIUS = 20f;

    private Func<Vector3, bool>? hasArrived;
    private float nextArrivalCheck;
    private Transform? followTarget;
    private Vector3 followOffset;

    public PingKind Kind { get; private set; }
    public NitroxId PingId { get; private set; } = null!;
    public string SenderName { get; private set; } = "";
    public TechType TargetTechType { get; private set; }
    public float SpawnTime { get; private set; }
    public float Lifetime { get; private set; }

    /// <summary>The item's own sprite for a "look" ping, null to keep the ping type's icon.</summary>
    public Sprite? Icon { get; private set; }

    public Color Color { get; private set; }

    /// <summary>What the ping follows, null once it is gone (picked up, unloaded, destroyed) or for a place.</summary>
    public Transform? FollowTarget => followTarget ? followTarget : null;

    internal PlayerPingPulse Pulse { get; private set; } = null!;

#if DEBUG
    /// <summary>The ping sound this game played last: where, how loud, and whether FMOD placed it in 3D.</summary>
    public static (string Path, Vector3 Position, float Volume, float DistanceToPing, bool? Is3D)? LastSound { get; private set; }
#endif

    private void Update()
    {
        if (Time.time - SpawnTime >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }
        if (hasArrived != null && Time.time >= nextArrivalCheck)
        {
            nextArrivalCheck = Time.time + ARRIVAL_CHECK_INTERVAL;
            if (hasArrived(transform.position))
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>After the target has moved this frame. The ping isn't parented to it: the marker keeps its own object.</summary>
    private void LateUpdate()
    {
        // Nothing to follow; or picked up (an item in an inventory is inactive), unloaded or destroyed: the ping stays
        // where it last was.
        if (!followTarget || !followTarget.gameObject.activeInHierarchy)
        {
            followTarget = null;
            return;
        }
        transform.position = followTarget.TransformPoint(followOffset);
    }

    /// <summary>
    ///     Gives the ping's marker its own icon and colour. <see cref="uGUI_Pings" /> resets both whenever it adds the
    ///     marker again or the icon changes, so its OnAdd/OnIconChange patches call this too.
    /// </summary>
    public void ApplyTo(uGUI_Ping marker)
    {
        if (Icon)
        {
            marker.SetIcon(Icon);
        }
        marker.SetColor(Color);
    }

    /// <param name="position">Where the ping is when it doesn't follow anything.</param>
    /// <param name="followTarget">The creature, item or player the ping is on in this game, which it follows; null for a place.</param>
    /// <param name="followOffset">The ping's position in <paramref name="followTarget" />'s local space.</param>
    /// <param name="hasArrived">For a "come here" ping: whether the partner is at the given ping position.</param>
    public static PlayerPing SpawnPlayerPing(PingKind kind, Vector3 position, string senderName, string label, TechType targetTechType, NitroxId pingId, Color playerColor,
                                             Func<Vector3, bool>? hasArrived, Transform? followTarget = null, Vector3 followOffset = default)
    {
        GameObject pingObject = new($"Nitrox_PlayerPing_{kind}_{pingId}");
        pingObject.transform.position = followTarget ? followTarget.TransformPoint(followOffset) : position;

        // Set up before the PingInstance registers: registering adds the marker, and the OnAdd patch reads these.
        PlayerPing playerPing = pingObject.AddComponent<PlayerPing>();
        playerPing.Kind = kind;
        playerPing.PingId = pingId;
        playerPing.SenderName = senderName;
        playerPing.TargetTechType = targetTechType;
        playerPing.SpawnTime = Time.time;
        playerPing.Lifetime = PingRules.Lifetime(kind);
        playerPing.hasArrived = kind == PingKind.ComeHere ? hasArrived : null;
        playerPing.followTarget = followTarget ? followTarget : null;
        playerPing.followOffset = followOffset;
        // A ping at a partner keeps the Signal icon, in the sender's colour (MULTINAUGHTICA_SPEC M9).
        playerPing.Icon = kind == PingKind.Look && targetTechType != TechType.None && targetTechType != PingTarget.PLAYER_TECH_TYPE
            ? SpriteManager.Get(SpriteManager.Group.Item, targetTechType.AsString(), null)
            : null;
        playerPing.Color = kind switch
        {
            PingKind.Danger => Color.red,
            // An item's own icon keeps its colours.
            PingKind.Look when playerPing.Icon => Color.white,
            _ => playerColor
        };

        PingInstance signal = pingObject.AddComponent<PingInstance>();
        signal.pingType = kind == PingKind.ComeHere ? PingType.Beacon : PingType.Signal;
        signal.origin = pingObject.transform;
        signal.minDist = 5f;
        signal._label = label;
        signal.displayPingInManager = false;
        signal.visible = true;
        signal.Initialize();

        // The ring is in the sender's colour also when the marker shows an item's own icon.
        playerPing.Pulse = PlayerPingPulse.Attach(pingObject, kind == PingKind.Danger ? Color.red : playerColor, PingRules.PulsePeriod(kind));
        PlaySound(kind, pingObject.transform.position);

        return playerPing;
    }

    private static void PlaySound(PingKind kind, Vector3 pingPosition)
    {
        Camera camera = MainCamera.camera;
        if (!camera && !Player.main)
        {
            return;
        }
        // The listener is the camera (in a vehicle too), not the player's feet.
        Vector3 listener = camera ? camera.transform.position : Player.main.transform.position;
        Vector3 toPing = pingPosition - listener;
        float distance = toPing.magnitude;
        Vector3 origin = distance > 0.01f ? listener + toPing / distance * PingRules.SoundDistanceFromListener(distance) : listener;
        float volume = PingRules.SoundVolume(kind, distance);
        FMODEmitterController.PlayEventOneShot(PING_SOUND, PING_SOUND_RADIUS, origin, volume);
#if DEBUG
        LastSound = (PING_SOUND, origin, volume, distance, PlayerPingManager.IsSound3D(PING_SOUND));
#endif
    }
}
