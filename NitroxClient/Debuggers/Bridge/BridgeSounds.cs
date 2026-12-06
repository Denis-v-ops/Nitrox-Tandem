#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FMOD.Studio;
using FMODUnity;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Debuggers.Bridge;

/// <summary>
///     Ring buffer of recently started FMOD events (<c>sounds [seconds] [filter]</c>) and a read of the PDA voice queue
///     (<c>pdaqueue</c>). Fed by Debug-only hooks where the game and Nitrox start sounds: the emitters
///     (<c>FMOD_CustomEmitter.OnPlay</c>, <c>FMOD_StudioEventEmitter.StartEvent/PlayUI</c>, FMODUnity's
///     <c>StudioEventEmitter.Play</c>), one-shots (<c>FMODUWE.PlayOneShotImpl</c>), the PDA voice
///     (<c>SoundQueue.Play</c>) and the raw event instances <see cref="FMODEmitterController" /> starts for remote
///     players. Windowless games mute the master channel group only, so events still start and get recorded.
/// </summary>
public static class BridgeSounds
{
    private const int CAPACITY = 512;
    private static readonly Queue<Entry> entries = new();
    private static readonly object entriesLock = new();
    private static readonly Dictionary<string, (bool?, float?)> descriptions = new();

    public static void Record(string source, string? path, Component? emitter)
    {
        try
        {
            // Nitrox scales some sounds of other players' vehicles by distance through the instance's volume (e.g. SeaMothMovementReplicator)
            float? volume = null;
            if (emitter is FMOD_CustomEmitter customEmitter && customEmitter.GetEventInstance().getVolume(out float customVolume, out float _) == FMOD.RESULT.OK)
            {
                volume = customVolume;
            }
            else if (emitter is FMOD_StudioEventEmitter studioEmitter && studioEmitter.evt.getVolume(out float studioVolume, out float _) == FMOD.RESULT.OK)
            {
                volume = studioVolume;
            }
            Record(source, path, emitter ? emitter!.transform.position : null, emitter ? emitter!.gameObject : null, volume);
        }
        catch (Exception ex)
        {
            Log.Debug($"[{nameof(BridgeSounds)}] {source} {path}: {ex.Message}");
        }
    }

    public static void Record(string source, string? path, Vector3? position, GameObject? owner = null, float? volume = null)
    {
        try
        {
            Entry entry = new()
            {
                Time = Time.time,
                Frame = Time.frameCount,
                Source = source,
                Path = path ?? "",
                Position = position,
                Volume = volume
            };
            if (owner)
            {
                entry.Object = owner!.name;
                if (owner.TryGetComponentInParent(out NitroxEntity entity, true) && entity.Id != null)
                {
                    entry.OwnerId = entity.Id.ToString();
                    entry.OwnerName = entity.gameObject.name;
                }
                if (owner.TryGetComponentInParent(out RemotePlayerIdentifier remote, true))
                {
                    entry.RemotePlayer = remote.RemotePlayer?.PlayerName;
                }
                entry.LocalPlayer = Player.main && owner.transform.IsChildOf(Player.main.transform);
            }
            if (position.HasValue && Player.main)
            {
                entry.Distance = Vector3.Distance(position.Value, Player.main.transform.position);
            }
            (entry.Is3D, entry.MaxDistance) = Describe(entry.Path);
            lock (entriesLock)
            {
                entries.Enqueue(entry);
                while (entries.Count > CAPACITY)
                {
                    entries.Dequeue();
                }
            }
        }
        catch (Exception ex)
        {
            Log.Debug($"[{nameof(BridgeSounds)}] {source} {path}: {ex.Message}");
        }
    }

    /// <summary>
    ///     <c>sounds [seconds] [filter]</c>: the events started in the last <c>seconds</c> (default all kept), whose path,
    ///     source, object or player contains <c>filter</c>. <c>sounds clear</c> empties the buffer. <c>sounds describe
    ///     &lt;path&gt;</c>: whether that event is 3D and its maximum distance.
    /// </summary>
    public static object Command(List<string> args)
    {
        if (args.Count > 0 && args[0].Equals("clear", StringComparison.OrdinalIgnoreCase))
        {
            lock (entriesLock)
            {
                entries.Clear();
            }
            return "cleared";
        }
        if (args.Count > 1 && args[0].Equals("describe", StringComparison.OrdinalIgnoreCase))
        {
            (bool? is3D, float? maxDistance) = Describe(args[1]);
            return new Dictionary<string, object?> { ["path"] = args[1], ["is3D"] = is3D, ["maxDistance"] = maxDistance };
        }
        float since = args.Count > 0 ? float.Parse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture) : float.MaxValue;
        string? filter = args.Count > 1 ? args[1] : null;
        float now = Time.time;
        List<Entry> snapshot;
        lock (entriesLock)
        {
            snapshot = entries.ToList();
        }
        return snapshot.Where(e => now - e.Time <= since)
                       .Where(e => filter == null || Matches(e, filter))
                       .Select(e => new Dictionary<string, object?>
                       {
                           ["ago"] = Math.Round(now - e.Time, 2),
                           ["frame"] = e.Frame,
                           ["source"] = e.Source,
                           ["path"] = e.Path,
                           ["position"] = e.Position.HasValue ? BridgeReflection.Round(e.Position.Value) : null,
                           ["distance"] = e.Distance.HasValue ? Math.Round(e.Distance.Value, 1) : null,
                           ["object"] = e.Object,
                           ["ownerId"] = e.OwnerId,
                           ["ownerName"] = e.OwnerName,
                           ["remotePlayer"] = e.RemotePlayer,
                           ["localPlayer"] = e.LocalPlayer,
                           ["is3D"] = e.Is3D,
                           ["maxDistance"] = e.MaxDistance.HasValue ? Math.Round(e.MaxDistance.Value, 1) : null,
                           ["volume"] = e.Volume.HasValue ? Math.Round(e.Volume.Value, 2) : null,
                           // Whether the local player can hear it where it started: a 2D event anywhere, a 3D one within its maximum
                           // distance (the event's own; FMODEmitterController's relayed copies use the whitelist radius instead),
                           // unless its volume is known to be 0
                           ["audible"] = e.Is3D.HasValue ? (!e.Is3D.Value || (e.Distance.HasValue && e.MaxDistance.HasValue && e.Distance.Value <= e.MaxDistance.Value)) && !(e.Volume <= 0f) : null
                       })
                       .ToList();
    }

    /// <summary>
    ///     Whether the FMOD event is 3D and its maximum distance (cached per path; a path, a <c>{guid}</c>, or either with a
    ///     <c> [subtitles]</c> suffix as <c>SoundQueue.Play</c> records it). Unknown events give nulls.
    /// </summary>
    private static (bool? Is3D, float? MaxDistance) Describe(string path)
    {
        string key = path.Split(' ')[0];
        lock (descriptions)
        {
            if (descriptions.TryGetValue(key, out (bool?, float?) known))
            {
                return known;
            }
        }
        (bool?, float?) result = (null, null);
        try
        {
            EventDescription description = key.StartsWith("{") ? RuntimeManager.GetEventDescription(new Guid(key.Trim('{', '}'))) : RuntimeManager.GetEventDescription(key);
            if (description.isValid() && description.is3D(out bool is3D) == FMOD.RESULT.OK && description.getMaximumDistance(out float maxDistance) == FMOD.RESULT.OK)
            {
                result = (is3D, maxDistance);
            }
        }
        catch (Exception)
        {
            // Not an event path (a PDA sound id, an empty path): unknown
        }
        lock (descriptions)
        {
            descriptions[key] = result;
        }
        return result;
    }

    private static bool Matches(Entry entry, string filter) =>
        Contains(entry.Path, filter) || Contains(entry.Source, filter) || Contains(entry.Object, filter) || Contains(entry.OwnerName, filter) ||
        Contains(entry.RemotePlayer, filter) || Contains(entry.OwnerId, filter);

    private static bool Contains(string? text, string filter) => text != null && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>
    ///     <c>pdaqueue</c>: the PDA voice line playing now and the ones waiting (<c>PDASounds.queue</c>). Lines that
    ///     already played are in <c>sounds 600 SoundQueue</c>.
    /// </summary>
    public static object PdaQueue()
    {
        SoundQueue queue = PDASounds.queue;
        if (queue == null)
        {
            return new Dictionary<string, object?> { ["initialized"] = false };
        }
        return new Dictionary<string, object?>
        {
            ["initialized"] = true,
            ["current"] = queue.current,
            ["positionSeconds"] = Math.Round(queue.positionSeconds, 2),
            ["lengthSeconds"] = Math.Round(queue.lengthSeconds, 2),
            ["queued"] = queue.queue.Select(entry => new Dictionary<string, object?> { ["sound"] = entry.sound, ["subtitles"] = entry.subtitles }).ToList()
        };
    }

    private sealed class Entry
    {
        public float Time;
        public int Frame;
        public string Source = "";
        public string Path = "";
        public Vector3? Position;
        public float? Distance;
        public string? Object;
        public string? OwnerId;
        public string? OwnerName;
        public string? RemotePlayer;
        public bool LocalPlayer;
        public bool? Is3D;
        public float? MaxDistance;
        public float? Volume;
    }
}
#endif
