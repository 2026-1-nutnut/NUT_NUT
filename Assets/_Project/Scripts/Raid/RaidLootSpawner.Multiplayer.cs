using System;
using System.Collections.Generic;
using System.Linq;
using NutNut.Multiplayer;
using UnityEngine;

public sealed partial class RaidLootSpawner : IRoundLootSource
{
    RoundDrop[] IRoundLootSource.Plan(int goal, int seed)
    {
        Physics.SyncTransforms();
        RefreshValidRoutes();
        var candidates = GetLootCandidates(GetAvailableSurfaces(GetSpawnSurfaces()), GetLootOptions());
        var random = new System.Random(seed);
        var groups = candidates.GroupBy(c => c.Model.Item).ToArray();
        var utility = groups.Where(g => g.Key is RaidUtilityItemData || RaidAcornSling.IsAcorn(g.Key) ||
            g.Key.id == "jack_in_the_box").Select(g => g.ToList()).ToList();
        var sale = groups.Where(g => g.Key.baseValue > 0).Select(g => g.ToList()).ToList();
        var placed = new List<LootCandidate>(32);
        // Rotate through usable types before repeating them. Keep space for the goal's sale loot.
        for (int cycle = 0; cycle < 3 && placed.Count < 12; cycle++)
            foreach (var group in utility.OrderBy(_ => random.Next()))
                if (placed.Count < 12) TryPlaceCountedItem(random, group, placed, preferFurniture: false);

        while (sale.Count > 0 && placed.Count < 32)
        {
            bool needsValue = placed.Sum(p => p.Model.Value) < goal;
            var group = needsValue ? sale.OrderByDescending(g => g[0].Model.Value).First() : sale[random.Next(sale.Count)];
            if (!TryPlaceCountedItem(random, group, placed, preferFurniture: true))
                sale.Remove(group);
            if (!needsValue && placed.Count >= 24) break;
        }
        if (placed.Sum(p => p.Model.Value) < goal) return Array.Empty<RoundDrop>();
        return placed.Select(p => new RoundDrop {
            Type = checked((ushort)Array.FindIndex(items, i => i.prefab && i.prefab.gameObject == p.Model.Source)),
            Position = p.Center - p.Rotation * p.Model.Bounds.center, Rotation = p.Rotation
        }).ToArray();
    }

    ScriptableObject IRoundLootSource.Item(ushort type) => items[type].prefab.Item;

    Vector3 IRoundLootSource.PickupPoint(GameObject drop) => drop.GetComponent<WorldItem>().PickupPoint;

    string IRoundLootSource.Label(ushort type) => items[type].prefab.Item.displayName;
    Sprite IRoundLootSource.Icon(ushort type) => items[type].prefab.Item.icon;
    RaidTool IRoundLootSource.Tool(ushort type)
    {
        var item = items[type].prefab.Item;
        if (RaidAcornSling.IsAcorn(item)) return RaidTool.Acorn;
        if (item.id == "jack_in_the_box") return RaidTool.Jack;
        return item is RaidUtilityItemData utility ? utility.kind switch {
            RaidUtilityItemData.UtilityKind.Firework => RaidTool.Firework,
            RaidUtilityItemData.UtilityKind.Timer => RaidTool.Timer,
            RaidUtilityItemData.UtilityKind.HideBox => RaidTool.HideBox,
            _ => RaidTool.None } : RaidTool.None;
    }

    void IRoundLootSource.PresentTool(ushort type, Transform owner, Vector3 position, Vector3 direction)
    {
        var item = items[type].prefab.Item;
        if (item is RaidUtilityItemData tool && tool.model != null)
        {
            var device = Instantiate(tool.model, position, Quaternion.identity, transform);
            device.AddComponent<RaidUtilityDecoy>().Initialize(tool, direction * 5.5f + Vector3.up * 3.1f,
                owner, Array.Empty<NpcBrain>());
            return;
        }
        var model = ((IRoundLootSource)this).Spawn(new RoundDrop {
            Type = type, Position = position, Rotation = Quaternion.identity }, transform);
        if (item.id == "jack_in_the_box")
        {
            var world = model.GetComponent<WorldItem>();
            PlacedInteriorItem.Configure(world, true);
            var jack = model.GetComponent<PlacedInteriorItem>();
            jack.enabled = true;
            jack.TriggerJack();
            Destroy(model, 3.2f);
        }
        else
        {
            var body = model.GetComponent<Rigidbody>() ?? model.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.useGravity = false;
            body.linearVelocity = direction * 14f;
            Destroy(model, .55f);
        }
    }

    GameObject IRoundLootSource.Spawn(RoundDrop drop, Transform parent)
    {
        var entry = items[drop.Type];
        var world = Instantiate(entry.prefab, drop.Position, drop.Rotation, parent);
        world.transform.localScale = entry.prefab.transform.localScale * entry.scale;
        world.CanBePickedUp = false;
        foreach (var behaviour in world.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var collider in world.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var body in world.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
        world.gameObject.SetActive(true);
        return world.gameObject;
    }
}
