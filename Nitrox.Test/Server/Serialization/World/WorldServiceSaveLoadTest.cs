using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.Serialization.World;

[TestClass]
public class WorldServiceSaveLoadTest
{
    [TestMethod]
    public void BaseWithChargersAndScannerRoomSurvivesSaveAndLoad()
    {
        // Shaped like the client sends it: BuildEntitySpawner.From, ModuleEntitySpawner.From and Items.GetEquipmentModuleEntities.
        // Slot names and class ids are only example strings.
        BuildEntity baseEntity = CreateBase();
        ModuleEntity batteryCharger = AddModule(baseEntity, "BatteryCharger", new NitroxVector3(1, 2, 3));
        AddEquipment(batteryCharger, "BatteryCharger1", "Battery", 73.5f);
        AddEquipment(batteryCharger, "BatteryCharger3", "Battery", 100f);
        ModuleEntity powerCellCharger = AddModule(baseEntity, "PowerCellCharger", new NitroxVector3(-4, 2, 0.25f));
        AddEquipment(powerCellCharger, "PowerCellCharger1", "PowerCell", 12.125f);
        MapRoomEntity scannerRoom = new(new NitroxId(), baseEntity.Id, new NitroxInt3(1, 0, 2));
        scannerRoom.ChildEntities.Add(new InventoryItemEntity(new NitroxId(), "scanner-upgrade-class-id", new NitroxTechType("MapRoomUpgradeScanRange"), null, scannerRoom.Id, []));
        baseEntity.ChildEntities.Add(scannerRoom);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(baseEntity);

        loaded.TryGetEntityById(batteryCharger.Id, out ModuleEntity loadedCharger).Should().BeTrue();
        loadedCharger.ChildEntities.OfType<InstalledModuleEntity>().Select(module => module.Slot).Should().BeEquivalentTo("BatteryCharger1", "BatteryCharger3");
    }

    [TestMethod]
    public void ScannerRoomStateSurvivesSaveAndLoad()
    {
        // FIX_SPEC S2/S10: upgrades (InventoryItemEntity children), the shared scan target and the docked camera drones.
        BuildEntity baseEntity = CreateBase();
        ModuleEntity batteryCharger = AddModule(baseEntity, "BatteryCharger", new NitroxVector3(1, 2, 3));
        AddEquipment(batteryCharger, "BatteryCharger1", "Battery", 42f);
        NitroxId scannerRoomId = new();
        NitroxId dockedCameraId = scannerRoomId.Increment().Increment();
        MapRoomEntity scannerRoom = new(scannerRoomId, baseEntity.Id, new NitroxInt3(1, 0, 2))
        {
            Metadata = new MapRoomMetadata(new NitroxTechType("Titanium"), [dockedCameraId])
        };
        scannerRoom.ChildEntities.Add(new InventoryItemEntity(new NitroxId(), "scan-range-class-id", new NitroxTechType("MapRoomUpgradeScanRange"), null, scannerRoom.Id, []));
        scannerRoom.ChildEntities.Add(new InventoryItemEntity(new NitroxId(), "scan-range-class-id", new NitroxTechType("MapRoomUpgradeScanRange"), null, scannerRoom.Id, []));
        baseEntity.ChildEntities.Add(scannerRoom);
        MapRoomEntity idleScannerRoom = new(new NitroxId(), baseEntity.Id, new NitroxInt3(3, 0, 2))
        {
            Metadata = new MapRoomMetadata(new NitroxTechType("None"), [])
        };
        baseEntity.ChildEntities.Add(idleScannerRoom);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(baseEntity);

        loaded.TryGetEntityById(scannerRoomId, out MapRoomEntity loadedScannerRoom).Should().BeTrue();
        loadedScannerRoom.ChildEntities.OfType<InventoryItemEntity>().Should().HaveCount(2);
        MapRoomMetadata metadata = loadedScannerRoom.Metadata.Should().BeOfType<MapRoomMetadata>().Subject;
        metadata.TypeToScan.Name.Should().Be("Titanium");
        metadata.DockedCameraIds.Should().Equal(dockedCameraId);
        loaded.TryGetEntityById(idleScannerRoom.Id, out MapRoomEntity loadedIdleRoom).Should().BeTrue();
        ((MapRoomMetadata)loadedIdleRoom.Metadata).DockedCameraIds.Should().BeEmpty();
    }

    [TestMethod]
    public void CyclopsDamagePointsAndFiresSurviveSaveAndLoad()
    {
        // FIX_SPEC S1 (#2220, #2230): damage points and fires are entities under the Cyclops (PR #2881)
        VehicleEntity cyclops = new(null, 0, new NitroxTransform(new NitroxVector3(5, -100, 5), NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, "cyclops-class-id", false, new NitroxId(),
                                    new NitroxTechType("Cyclops"), new CyclopsMetadata(false, true, false, false, 0, 1080.5f, false), null, []);
        cyclops.ChildEntities.Add(new CyclopsDamagePointEntity(3, new NitroxId(), new CyclopsDamagePointMetadata(1f), cyclops.Id));
        cyclops.ChildEntities.Add(new CyclopsDamagePointEntity(11, new NitroxId(), new CyclopsDamagePointMetadata(42.75f), cyclops.Id));
        cyclops.ChildEntities.Add(new CyclopsFireEntity(CyclopsRooms.EngineRoom, 2, new NitroxId(), cyclops.Id));

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(cyclops);

        loaded.TryGetEntityById(cyclops.Id, out VehicleEntity loadedCyclops).Should().BeTrue();
        loadedCyclops.ChildEntities.OfType<CyclopsDamagePointEntity>().Select(point => point.DamagePointIndex).Should().BeEquivalentTo(new[] { 3, 11 });
        loadedCyclops.ChildEntities.OfType<CyclopsFireEntity>().Should().ContainSingle(fire => fire.Room == CyclopsRooms.EngineRoom && fire.NodeIndex == 2);
    }

    [TestMethod]
    public void BaseFloodLevelsSurviveSaveAndLoad()
    {
        // FIX_SPEC S5b (#2808): the base entity carries its flood levels
        BuildEntity flooded = CreateBase();
        flooded.Metadata = new BaseFloodMetadata(new NitroxInt3(3, 1, 3), [0f, 0.25f, 1f, 0f, 0.5f, 0f, 0f, 0f, 0.125f]);
        BuildEntity dry = CreateBase();
        dry.Metadata = new BaseFloodMetadata(new NitroxInt3(3, 1, 3), []);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(flooded, dry);

        loaded.TryGetEntityById(flooded.Id, out BuildEntity loadedBase).Should().BeTrue();
        loadedBase.Metadata.Should().BeOfType<BaseFloodMetadata>().Which.CellWaterLevels.Should().Equal(0f, 0.25f, 1f, 0f, 0.5f, 0f, 0f, 0f, 0.125f);
        loaded.TryGetEntityById(dry.Id, out BuildEntity loadedDry).Should().BeTrue();
        ((BaseFloodMetadata)loadedDry.Metadata).IsDry.Should().BeTrue();
    }

    [TestMethod]
    public void BulkheadDoorsSurviveSaveAndLoad_NextToTheFloodLevels()
    {
        // FIX_SPEC S20: each base door has its own entity under the base, which keeps its flood levels in its own metadata
        BuildEntity baseEntity = CreateBase();
        baseEntity.Metadata = new BaseFloodMetadata(new NitroxInt3(3, 1, 3), [0f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 0f]);
        BulkheadDoorEntity open = new(new NitroxId(), baseEntity.Id, new NitroxBaseFace(new NitroxInt3(1, 0, 0), 2), new BulkheadDoorMetadata(true));
        BulkheadDoorEntity closed = new(new NitroxId(), baseEntity.Id, new NitroxBaseFace(new NitroxInt3(1, 0, 1), 3), new BulkheadDoorMetadata(false));
        baseEntity.ChildEntities.Add(open);
        baseEntity.ChildEntities.Add(closed);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(baseEntity);

        loaded.TryGetEntityById(baseEntity.Id, out BuildEntity loadedBase).Should().BeTrue();
        loadedBase.Metadata.Should().BeOfType<BaseFloodMetadata>().Which.CellWaterLevels.Should().HaveCount(9);
        loadedBase.ChildEntities.OfType<BulkheadDoorEntity>().Should().HaveCount(2);
        loaded.TryGetEntityById(open.Id, out BulkheadDoorEntity loadedOpen).Should().BeTrue();
        loadedOpen.Face.Should().Be(open.Face);
        loadedOpen.Metadata.Should().BeOfType<BulkheadDoorMetadata>().Which.Opened.Should().BeTrue();
        loaded.TryGetEntityById(closed.Id, out BulkheadDoorEntity loadedClosed).Should().BeTrue();
        loadedClosed.Face.Should().Be(closed.Face);
        ((BulkheadDoorMetadata)loadedClosed.Metadata).Opened.Should().BeFalse();
    }

    [TestMethod]
    public void BasePowerSurvivesSaveAndLoad()
    {
        // COOP_FEATURES_SPEC B3 (#1811): the charge of each power source, as the base's lock holder sends it (BasePowerSync)
        BuildEntity baseEntity = CreateBase();
        InteriorPieceEntity bioReactor = AddInteriorPiece(baseEntity, "BaseBioReactor", new PowerSourceMetadata(123.25f));
        InteriorPieceEntity emptyReactor = AddInteriorPiece(baseEntity, "BaseNuclearReactor", new PowerSourceMetadata(0f));
        InteriorPieceEntity oldReactor = AddInteriorPiece(baseEntity, "BaseNuclearReactor", null);
        ModuleEntity solarPanel = AddModule(baseEntity, "SolarPanel", new NitroxVector3(0, 3, 0));
        solarPanel.Metadata = new PowerSourceMetadata(41.5f);
        ModuleEntity thermalPlant = AddModule(baseEntity, "ThermalPlant", new NitroxVector3(5, 0, 0));
        thermalPlant.Metadata = new ThermalPlantMetadata(71f, 12.5f);
        ModuleEntity oldThermalPlant = AddModule(baseEntity, "ThermalPlant", new NitroxVector3(-5, 0, 0));
        oldThermalPlant.Metadata = new ThermalPlantMetadata(71f, null);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(baseEntity);

        loaded.TryGetEntityById(bioReactor.Id, out InteriorPieceEntity loadedBioReactor).Should().BeTrue();
        loadedBioReactor.Metadata.Should().BeOfType<PowerSourceMetadata>().Which.Power.Should().Be(123.25f);
        loaded.TryGetEntityById(emptyReactor.Id, out InteriorPieceEntity loadedEmpty).Should().BeTrue();
        ((PowerSourceMetadata)loadedEmpty.Metadata).Power.Should().Be(0f);
        loaded.TryGetEntityById(oldReactor.Id, out InteriorPieceEntity loadedOld).Should().BeTrue();
        loadedOld.Metadata.Should().BeNull();
        loaded.TryGetEntityById(thermalPlant.Id, out ModuleEntity loadedThermal).Should().BeTrue();
        loadedThermal.Metadata.Should().BeOfType<ThermalPlantMetadata>().Which.Power.Should().Be(12.5f);
        loaded.TryGetEntityById(oldThermalPlant.Id, out ModuleEntity loadedOldThermal).Should().BeTrue();
        ((ThermalPlantMetadata)loadedOldThermal.Metadata).Power.Should().BeNull();
    }

    [TestMethod]
    public void ThermalPlantSavedBeforeB3_LoadsWithoutPower()
    {
        // A save written before B3 has no "Power" in a thermal plant's metadata: it must load (as null, i.e. "fill up when
        // spawned", BasePowerSync.RestoredPower) and keep its temperature.
        ModuleEntity thermalPlant = new(1, true, new NitroxTransform(new NitroxVector3(5, -30, 5), NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, "thermal-class-id", true,
                                        new NitroxId(), new NitroxTechType("ThermalPlant"), new ThermalPlantMetadata(64.5f, 99f), null, []);
        string file = Path.Combine(Path.GetTempPath(), $"NitroxTest_{Guid.NewGuid():N}.json");
        try
        {
            ServerJsonSerializer serializer = new(new SaveLoadRoundTrip.ThrowOnErrorLogger<ServerJsonSerializer>());
            serializer.Serialize(file, new List<Entity> { thermalPlant });
            string json = File.ReadAllText(file);
            json.Should().Contain("\"Power\":99");
            File.WriteAllText(file, json.Replace(",\"Power\":99.0", "").Replace(",\"Power\":99", ""));
            File.ReadAllText(file).Should().NotContain("Power", "this is what an old save looks like");

            List<Entity> loaded = serializer.Deserialize<List<Entity>>(file);

            ThermalPlantMetadata metadata = loaded.Should().ContainSingle().Which.Metadata.Should().BeOfType<ThermalPlantMetadata>().Subject;
            metadata.Temperature.Should().Be(64.5f);
            metadata.Power.Should().BeNull();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void CuddlefishStateSurvivesSaveAndLoad()
    {
        // COOP_FEATURES_SPEC P1: follow/stay, the farewell and the water park state (age) of a released cuddlefish, which is a
        // cell entity (Items.Dropped: level Medium), and one hatched in a tank (a global root entity; the tank is left out here)
        NitroxTechType cutefish = new("Cutefish");
        WorldEntity staying = new(new NitroxTransform(new NitroxVector3(48, -17, 226), NitroxQuaternion.Identity, NitroxVector3.One), 1, "cutefish-class-id", false, new NitroxId(), cutefish,
                                  new CuddlefishMetadata(false, false, new WaterParkCreatureMetadata(0.25f, 2376.07, -1, true)), null, []);
        WorldEntity saidFarewell = new(new NitroxTransform(new NitroxVector3(-60, -10, 380), NitroxQuaternion.Identity, NitroxVector3.One), 1, "cutefish-class-id", false, new NitroxId(), cutefish,
                                       new CuddlefishMetadata(false, true, null), null, []);
        GlobalRootEntity inTank = new(new NitroxTransform(new NitroxVector3(60, -28, 207), NitroxQuaternion.Identity, new NitroxVector3(0.4f, 0.4f, 0.4f)), 1, "cutefish-class-id", true, new NitroxId(), cutefish,
                                      new CuddlefishMetadata(true, false, new WaterParkCreatureMetadata(0, 2376.07, -1, true)), null, []);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(staying, saidFarewell, inTank);

        loaded.TryGetEntityById(staying.Id, out WorldEntity loadedStaying).Should().BeTrue();
        CuddlefishMetadata metadata = loadedStaying.Metadata.Should().BeOfType<CuddlefishMetadata>().Subject;
        metadata.FollowingPlayer.Should().BeFalse();
        metadata.GoodbyePlayed.Should().BeFalse();
        metadata.WaterParkCreature.Age.Should().Be(0.25f);
        metadata.WaterParkCreature.BornInside.Should().BeTrue();
        ((CuddlefishMetadata)loaded.GetEntityById<WorldEntity>(saidFarewell.Id).Value.Metadata).GoodbyePlayed.Should().BeTrue();
        ((CuddlefishMetadata)loaded.GetEntityById<WorldEntity>(saidFarewell.Id).Value.Metadata).WaterParkCreature.Should().BeNull();
        ((CuddlefishMetadata)loaded.GetEntityById<GlobalRootEntity>(inTank.Id).Value.Metadata).FollowingPlayer.Should().BeTrue();
    }

    [TestMethod]
    public void EscapePodHatchUseSurvivesSaveAndLoad()
    {
        // COOP_FEATURES_SPEC R1b (upstream #2859): who has opened each pod hatch once, so the first-use cinematic plays once per player
        EscapePodMetadata metadata = new(true, false, ["Alice", "Bob"], ["Bob"]);
        EscapePodEntity pod = new(new NitroxVector3(-112, 0, -50), new NitroxId(), metadata);

        EntityRegistry loaded = SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(pod);

        EscapePodMetadata loadedMetadata = loaded.GetEntityById<EscapePodEntity>(pod.Id).Value.Metadata.Should().BeOfType<EscapePodMetadata>().Subject;
        loadedMetadata.PlayersWithBottomHatchUsed.Should().Equal(metadata.PlayersWithBottomHatchUsed);
        loadedMetadata.PlayersWithTopHatchUsed.Should().Equal(metadata.PlayersWithTopHatchUsed);
    }

    [TestMethod]
    public void EscapePodSavedBeforeR1b_LoadsWithNoHatchUse()
    {
        // A save written before R1b has only the repair flags in the pod's metadata: it must load, with nobody's hatch use
        EscapePodEntity pod = new(new NitroxVector3(-112, 0, -50), new NitroxId(), new EscapePodMetadata(true, true, [], []));
        string file = Path.Combine(Path.GetTempPath(), $"NitroxTest_{Guid.NewGuid():N}.json");
        try
        {
            ServerJsonSerializer serializer = new(new SaveLoadRoundTrip.ThrowOnErrorLogger<ServerJsonSerializer>());
            serializer.Serialize(file, new List<Entity> { pod });
            string json = File.ReadAllText(file);
            json.Should().Contain("\"PlayersWithBottomHatchUsed\":[]");
            File.WriteAllText(file, json.Replace(",\"PlayersWithBottomHatchUsed\":[]", "").Replace(",\"PlayersWithTopHatchUsed\":[]", ""));
            File.ReadAllText(file).Should().NotContain("HatchUsed", "this is what an old save looks like");

            List<Entity> loaded = serializer.Deserialize<List<Entity>>(file);

            EscapePodMetadata metadata = loaded.Should().ContainSingle().Which.Metadata.Should().BeOfType<EscapePodMetadata>().Subject;
            metadata.PodRepaired.Should().BeTrue();
            metadata.RadioRepaired.Should().BeTrue();
            metadata.PlayersWithBottomHatchUsed.Should().BeEmpty();
            metadata.PlayersWithTopHatchUsed.Should().BeEmpty();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void DestroyedCyclopsIsNotSaved()
    {
        // WorldEntityManager.GetPersistentGlobalRootEntities skips Cyclops wrecks on purpose.
        VehicleEntity wreck = new(null, 0, new NitroxTransform(new NitroxVector3(5, -100, 5), NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, "cyclops-class-id", true, new NitroxId(),
                                  new NitroxTechType("Cyclops"), new CyclopsMetadata(false, false, false, false, 0, 0, true), null, []);

        SaveLoadRoundTrip.SaveAndLoad(wreck).TryGetEntityById(wreck.Id, out Entity _).Should().BeFalse();
        Invoking(() => SaveLoadRoundTrip.AssertSurvivesSaveAndLoad(wreck)).Should().Throw<Exception>("the helper must report entities that are not saved");
    }

    [TestMethod]
    public void AssertSameEntityComparesSubtypeMembers()
    {
        // Guards against the comparison only looking at the members declared on Entity.
        NitroxId id = new();
        InstalledModuleEntity expected = new("BatteryCharger1", "battery-class-id", id, new NitroxTechType("Battery"), new BatteryMetadata(50), new NitroxId(), []);
        InstalledModuleEntity otherSlot = new("BatteryCharger2", "battery-class-id", id, new NitroxTechType("Battery"), new BatteryMetadata(50), expected.ParentId, []);
        InstalledModuleEntity otherCharge = new("BatteryCharger1", "battery-class-id", id, new NitroxTechType("Battery"), new BatteryMetadata(49), expected.ParentId, []);

        SaveLoadRoundTrip.AssertSameEntity(expected, expected);
        Invoking(() => SaveLoadRoundTrip.AssertSameEntity(otherSlot, expected)).Should().Throw<Exception>();
        Invoking(() => SaveLoadRoundTrip.AssertSameEntity(otherCharge, expected)).Should().Throw<Exception>();
    }

    private static BuildEntity CreateBase()
    {
        BuildEntity baseEntity = BuildEntity.MakeEmpty();
        baseEntity.Id = new NitroxId();
        baseEntity.Level = GlobalRootEntity.GLOBAL_ROOT_LEVEL;
        // The client sends false, but the constructor JSON loads BuildEntity with always sets it to true (same pattern as
        // the ModuleEntity constructor, whose remarks say it's so the entity gets simulation locks).
        baseEntity.SpawnedByServer = true;
        baseEntity.Transform = new NitroxTransform(new NitroxVector3(120.5f, -35.25f, -480), new NitroxQuaternion(0, 0.7071068f, 0, 0.7071068f), NitroxVector3.One);
        baseEntity.BaseData = new BaseData
        {
            BaseShape = new NitroxInt3(3, 1, 3),
            CellOffset = new NitroxInt3(-1, 0, -1),
            Anchor = new NitroxInt3(0, 0, 0),
            PreCompressionSize = 9,
            Faces = [1, 2, 3, 4],
            Cells = [5, 6, 7],
            Links = [8, 9],
            Masks = [10],
            IsGlass = [0, 1]
        };
        return baseEntity;
    }

    private static ModuleEntity AddModule(BuildEntity baseEntity, string techType, NitroxVector3 localPosition)
    {
        ModuleEntity module = new(1, true, new NitroxTransform(localPosition, NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, $"{techType}-class-id", true, new NitroxId(),
                                  new NitroxTechType(techType), null, baseEntity.Id, []);
        baseEntity.ChildEntities.Add(module);
        return module;
    }

    private static InteriorPieceEntity AddInteriorPiece(BuildEntity baseEntity, string techType, EntityMetadata metadata)
    {
        InteriorPieceEntity piece = new(new NitroxBaseFace(new NitroxInt3(1, 0, 1), 4), new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL,
                                        $"{techType}-class-id", true, new NitroxId(), new NitroxTechType(techType), metadata, baseEntity.Id, []);
        baseEntity.ChildEntities.Add(piece);
        return piece;
    }

    private static void AddEquipment(ModuleEntity owner, string slot, string techType, float charge)
    {
        owner.ChildEntities.Add(new InstalledModuleEntity(slot, $"{techType}-class-id", new NitroxId(), new NitroxTechType(techType), new BatteryMetadata(charge), owner.Id, []));
    }
}
