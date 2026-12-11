using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Test.Model.DataStructures.GameLogic;

/// <summary>
///     FIX_SPEC S23: a creature's stored health and its other metadata share one slot, and neither drops the other.
/// </summary>
[TestClass]
public class CreatureHealthMetadataTest
{
    private static readonly CuddlefishMetadata following = new(true, false, null);
    private static readonly CuddlefishMetadata staying = new(false, true, null);

    [TestMethod]
    public void WithHealth_OnACreatureWithoutMetadata_HoldsOnlyTheHealth()
    {
        CreatureHealthMetadata stored = CreatureHealthMetadata.WithHealth(null, 120f, 4f);

        stored.Health.Should().Be(120f);
        stored.TempDamage.Should().Be(4f);
        stored.Metadata.Should().BeNull();
    }

    [TestMethod]
    public void WithHealth_KeepsTheCreaturesOtherMetadata_AlsoWhenHealthWasStoredBefore()
    {
        CreatureHealthMetadata first = CreatureHealthMetadata.WithHealth(following, 120f, 0f);
        CreatureHealthMetadata second = CreatureHealthMetadata.WithHealth(first, 80f, 2f);

        first.Metadata.Should().BeSameAs(following);
        second.Metadata.Should().BeSameAs(following, "it isn't wrapped twice");
        second.Health.Should().Be(80f);
        second.TempDamage.Should().Be(2f);
    }

    [TestMethod]
    public void KeepHealth_AnUpdateOfTheOtherMetadata_KeepsTheStoredHealth()
    {
        EntityMetadata stored = CreatureHealthMetadata.KeepHealth(CreatureHealthMetadata.WithHealth(following, 120f, 3f), staying);

        stored.Should().BeOfType<CreatureHealthMetadata>().Which.Metadata.Should().BeSameAs(staying);
        ((CreatureHealthMetadata)stored).Health.Should().Be(120f);
        ((CreatureHealthMetadata)stored).TempDamage.Should().Be(3f);
    }

    [TestMethod]
    public void KeepHealth_WithoutStoredHealth_StoresTheUpdate()
    {
        CreatureHealthMetadata.KeepHealth(following, staying).Should().BeSameAs(staying);
        CreatureHealthMetadata.KeepHealth(null, staying).Should().BeSameAs(staying);
    }

    [TestMethod]
    public void Unwrap_GivesWhatTheGamesKnow()
    {
        CreatureHealthMetadata.Unwrap(CreatureHealthMetadata.WithHealth(following, 120f, 0f)).Should().BeSameAs(following);
        CreatureHealthMetadata.Unwrap(CreatureHealthMetadata.WithHealth(null, 120f, 0f)).Should().BeNull();
        CreatureHealthMetadata.Unwrap(staying).Should().BeSameAs(staying);
    }
}
