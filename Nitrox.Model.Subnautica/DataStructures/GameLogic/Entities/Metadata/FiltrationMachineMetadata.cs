using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     The timers of a water filtration machine (<c>FiltrationMachine.timeRemainingWater</c> and <c>timeRemainingSalt</c>),
///     so that a restart or a rejoin goes on with them instead of starting the items over (FIX_SPEC S22).
/// </summary>
[Serializable]
[DataContract]
public class FiltrationMachineMetadata : EntityMetadata
{
    /// <summary>A stopped timer (the field's initial value, and what <c>UpdateFiltering</c> sets when an item is made).</summary>
    public const float IDLE = -1f;

    /// <summary>Start values in <c>FiltrationMachine.TryFilterWater</c> and <c>TryFilterSalt</c> (game 83031).</summary>
    public const float WATER_SECONDS = 840f;

    public const float SALT_SECONDS = 420f;

    [DataMember(Order = 1)]
    public float TimeRemainingWater { get; }

    [DataMember(Order = 2)]
    public float TimeRemainingSalt { get; }

    [IgnoreConstructor]
    protected FiltrationMachineMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FiltrationMachineMetadata(float timeRemainingWater, float timeRemainingSalt)
    {
        TimeRemainingWater = timeRemainingWater;
        TimeRemainingSalt = timeRemainingSalt;
    }

    /// <summary>
    ///     The timers within what the game can have: at most their start values, at least <see cref="IDLE" />.
    /// </summary>
    public FiltrationMachineMetadata Capped() => new(Cap(TimeRemainingWater, WATER_SECONDS), Cap(TimeRemainingSalt, SALT_SECONDS));

    // net472 has neither float.IsFinite nor Math.Clamp
    private static float Cap(float timeRemaining, float startValue) => float.IsNaN(timeRemaining) || float.IsInfinity(timeRemaining) ? IDLE : Math.Max(IDLE, Math.Min(timeRemaining, startValue));

    public override string ToString()
    {
        return $"[{nameof(FiltrationMachineMetadata)} {nameof(TimeRemainingWater)}: {TimeRemainingWater}, {nameof(TimeRemainingSalt)}: {TimeRemainingSalt}]";
    }
}
