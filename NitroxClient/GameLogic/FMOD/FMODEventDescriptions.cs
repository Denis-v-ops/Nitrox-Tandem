using System;
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     What an FMOD event's description says, cached per path: whether it is 3D (positional, fades with distance) and its
///     maximum distance. A 2D event sounds the same wherever the listener is.
/// </summary>
public static class FMODEventDescriptions
{
    private static readonly Dictionary<string, (bool? Is3D, float? MaxDistance)> cache = new();

    /// <summary>
    ///     True or false from the event's description; null for a path that isn't an event (or no FMOD yet).
    /// </summary>
    public static bool? Is3D(string path) => Describe(path).Is3D;

    /// <summary>
    ///     <paramref name="path" />: an event path or a <c>{guid}</c>.
    /// </summary>
    public static (bool? Is3D, float? MaxDistance) Describe(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return (null, null);
        }
        lock (cache)
        {
            if (cache.TryGetValue(path, out (bool?, float?) known))
            {
                return known;
            }
        }
        (bool?, float?) result = (null, null);
        try
        {
            EventDescription description = path.StartsWith("{") ? RuntimeManager.GetEventDescription(new Guid(path.Trim('{', '}'))) : RuntimeManager.GetEventDescription(path);
            if (description.isValid() && description.is3D(out bool is3D) == global::FMOD.RESULT.OK && description.getMaximumDistance(out float maxDistance) == global::FMOD.RESULT.OK)
            {
                result = (is3D, maxDistance);
            }
        }
        catch (Exception)
        {
            // Not an event: unknown
        }
        lock (cache)
        {
            cache[path] = result;
        }
        return result;
    }
}
