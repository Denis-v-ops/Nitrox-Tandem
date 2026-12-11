using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning;

public class CyclopsFireEntitySpawner : SyncEntitySpawner<CyclopsFireEntity>
{
    protected override IEnumerator SpawnAsync(CyclopsFireEntity entity, TaskResult<Optional<GameObject>> result)
    {
        SpawnSync(entity, result);
        return null;
    }

    protected override bool SpawnSync(CyclopsFireEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!NitroxEntity.TryGetComponentFrom(entity.ParentId, out SubRoot subRoot))
        {
            Log.Error($"[{nameof(CyclopsFireEntitySpawner)}] Couldn't find a {nameof(SubRoot)} from id {entity.ParentId}");
            result.Set(Optional.Empty);
            return true;
        }

        SubFire subFire = subRoot.damageManager.subFire;
        SubFire.RoomFire roomFire = subFire.roomFires[entity.Room];
        Transform spawnNode = roomFire.spawnNodes[entity.NodeIndex];

        PrefabSpawn prefabSpawn = spawnNode.RequireComponent<PrefabSpawn>();

        // If a fire already exists at the node, replace the old Id with the new one
        if (spawnNode.childCount > 0)
        {
            Fire existing = spawnNode.RequireComponentInChildren<Fire>();
            if (!existing.IsExtinguished())
            {
                Transform existingFire = existing.transform.parent;
                NitroxEntity.SetNewId(existingFire.gameObject, entity.Id);

                result.Set(existingFire.gameObject);
                return true;
            }

            // A fire put out here lingers 4 s (Fire.Extinguished destroys its parent late) and may already be gone in the game
            // that made the new fire (SubFire.CreateFire only picks empty nodes). Taking it over would lose the new fire when
            // it's destroyed. PrefabSpawnBase.SpawnManual only spawns while the node holds no object.
            Object.Destroy(existing.transform.parent.gameObject);
            prefabSpawn.spawnedObj = null;
        }

        roomFire.fireValue++;

        // The callback always runs synchronously
        prefabSpawn.SpawnManual(gameObject =>
        {
            Fire fire = gameObject.RequireComponentInChildren<Fire>();
            fire.fireSubRoot = subRoot;
            NitroxEntity.SetNewId(fire.transform.parent.gameObject, entity.Id);

            result.Set(fire.gameObject);
        });

        return true;
    }

    protected override bool SpawnsOwnChildren(CyclopsFireEntity entity) => false;
}
