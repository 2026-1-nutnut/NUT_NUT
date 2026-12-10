using System.Collections.Generic;
using UnityEngine;

// Swimmers stay on the submerged part of the baked river, including when a cast crosses a bend.
internal sealed class TownRiverSchool
{
    internal sealed class Swimmer
    {
        internal readonly TownFishItem Fish;
        internal readonly Transform Body;
        internal readonly int Length;
        internal Vector3 Goal;
        private readonly Transform tail;
        private readonly Quaternion tailRest;
        private readonly Vector3 tailAxis;
        private Vector3 heading;
        private float beat;

        internal Swimmer(TownFishItem fish, Transform parent, Vector3 surface, Dictionary<Material, Material> waterMaterials)
        {
            Fish = fish;
            Length = Random.Range(fish.lengthRangeCm.x, fish.lengthRangeCm.y + 1);
            Body = new GameObject("Swimming " + fish.displayName).transform;
            Body.SetParent(parent, false);
            Body.position = surface + Vector3.down * Depth;
            var model = Object.Instantiate(fish.model, Body, false);
            model.transform.localScale *= Length / 30f;
            // A little reflected light keeps the flank and fins legible in shaded water.
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var original = slots[i];
                    if (!original || !original.HasProperty("_EmissionColor")) continue;
                    if (!waterMaterials.TryGetValue(original, out var lit))
                    {
                        lit = new Material(original);
                        lit.EnableKeyword("_EMISSION");
                        if (original.GetColor("_EmissionColor").maxColorComponent <= 0f)
                            lit.SetColor("_EmissionColor", Color.Lerp(original.color, new Color(.64f,.83f,.84f), .16f) * .20f);
                        waterMaterials.Add(original, lit);
                    }
                    slots[i] = lit;
                }
                renderer.sharedMaterials = slots;
            }
            var eye = model.transform.Find("Eye rim");
            var fin = model.transform.Find("Caudal");
            if (eye != null && fin != null)
            {
                var rear = fin.GetComponent<Renderer>().bounds;
                var nose = eye.GetComponent<Renderer>().bounds.center - rear.center;
                nose.y = 0f;
                model.transform.rotation = Quaternion.FromToRotation(nose.normalized, Vector3.forward) * model.transform.rotation;
                tail = new GameObject("Tail joint").transform;
                tail.SetParent(model.transform, false);
                var rearBounds = fin.GetComponent<Renderer>().bounds;
                tail.position = rearBounds.center + Vector3.forward * rearBounds.extents.z * .85f;
                fin.SetParent(tail, true);
                tailRest = tail.localRotation;
                tailAxis = tail.InverseTransformDirection(Vector3.up);
            }
            heading = Vector3.forward;
            beat = Random.value * Mathf.PI * 2;
            Goal = surface;
        }

        internal void Swim(Vector3 surface, float speed, float dt)
        {
            var destination = surface + Vector3.down * Depth;
            var delta = Vector3.ProjectOnPlane(destination - Body.position, Vector3.up);
            if (delta.sqrMagnitude > .0001f)
                heading = Vector3.RotateTowards(heading, delta.normalized, dt * 7f, 0f);
            Body.position = Vector3.MoveTowards(Body.position, destination, dt * speed);
            beat += dt * (6f + speed * 5f);
            Body.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(0, Mathf.Sin(beat) * 5f, 0);
            if (tail != null) tail.localRotation = tailRest * Quaternion.AngleAxis(Mathf.Sin(beat) * 19f, tailAxis);
        }
    }

    internal const float Depth = .085f;
    private readonly List<Swimmer> residents = new();
    private readonly Dictionary<Material, Material> waterMaterials = new();
    private readonly HashSet<Vector2Int> wet = new();
    private readonly List<Vector3> points = new();
    private readonly TownRiverWater river;
    private readonly Transform parent;
    private readonly TownFishItem[] species;
    private readonly Vector3 step, origin;
    private Swimmer hooked;
    private bool specialHook;

    internal TownRiverSchool(TownRiverWater river, TownFishItem[] species, IEnumerable<List<Vector3>> pools, Vector3 player)
    {
        this.species = species;
        parent = river.transform;
        this.river = river;
        step = river.terrain.terrainData.heightmapScale;
        origin = river.terrain.transform.position;
        foreach (var pool in pools)
            foreach (var p in pool) { wet.Add(Cell(p)); points.Add(p); }

        // Begin near the stretch of river closest to the player, then roam independently.
        var start = points[0];
        foreach (var p in points)
            if ((p-player).sqrMagnitude < (start-player).sqrMagnitude) start = p;
        for (int i = 0; i < 3; i++)
        {
            start = NextPool(start);
            residents.Add(Spawn(start));
        }
    }

    private Vector2Int Cell(Vector3 p) => new(Mathf.RoundToInt((p.x-origin.x)/step.x),
        Mathf.RoundToInt((p.z-origin.z)/step.z));

    private Swimmer Spawn(Vector3 p) => new(species[Random.Range(0, species.Length)], parent, p, waterMaterials);

    internal void Dispose()
    {
        foreach (var material in waterMaterials.Values) Object.Destroy(material);
    }

    // Stop at the first dry sample, so even long routes cannot cut across a peninsula.
    internal Vector3 Reachable(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / .18f));
        var last = from;
        for (int i = 1; i <= steps; i++)
        {
            var p = from + delta * ((float)i / steps);
            if (!wet.Contains(Cell(p)) || !river.HasDepth(p, Depth + .02f)) break;
            last = p;
        }
        return last;
    }

    private Vector3 NextPool(Vector3 from)
    {
        float angle = Random.Range(0f, 360f);
        Vector3 best = from;
        for (int i = 0; i < 12; i++)
        {
            var dir = Quaternion.Euler(0,angle + i * 30f,0) * Vector3.forward;
            var end = Reachable(from, from + dir * Random.Range(1.5f,4f));
            if ((end-from).sqrMagnitude > (best-from).sqrMagnitude) best = end;
            if ((best-from).sqrMagnitude > 2f) break;
        }
        return best;
    }

    internal void Patrol(float dt)
    {
        foreach (var swimmer in residents)
        {
            if (swimmer == hooked) continue;
            var surface = swimmer.Body.position + Vector3.up * Depth;
            if ((surface-swimmer.Goal).sqrMagnitude < .015f) swimmer.Goal = NextPool(surface);
            swimmer.Swim(swimmer.Goal, .4f + swimmer.Length * .008f, dt);
        }
    }

    internal void GatherAtBank(Vector3 water)
    {
        // Keep a few swimmers in the stretch of river the player has walked to.
        // Only reposition distant fish, beyond the shore camera's immediate view.
        foreach (var fish in residents)
        {
            if ((fish.Body.position - water).sqrMagnitude <= 18f * 18f) continue;
            var pool = NextPool(NextPool(water));
            fish.Body.position = pool + Vector3.down * Depth;
            fish.Goal = NextPool(pool);
        }
    }

    internal Swimmer Approach(Vector3 bait, TownFishItem special)
    {
        specialHook = special != null;
        if (specialHook)
        {
            hooked = new Swimmer(special, parent, NextPool(bait), waterMaterials);
            return hooked;
        }
        float best = 5f;
        foreach (var swimmer in residents)
        {
            var start = swimmer.Body.position + Vector3.up * Depth;
            float distance = Vector3.Distance(start, bait);
            if (distance >= best || Vector3.Distance(Reachable(start,bait),bait) > .02f) continue;
            hooked = swimmer;
            best = distance;
        }
        if (hooked == null) hooked = Spawn(NextPool(bait));
        return hooked;
    }

    internal void Release(bool landed)
    {
        if (hooked == null) return;
        if (specialHook)
        {
            // A rare visitor belongs to this cast only, so it never enters the normal patrol pool.
            if (!landed) Object.Destroy(hooked.Body.gameObject);
            hooked = null;
            specialHook = false;
            return;
        }
        if (landed)
        {
            if (residents.Remove(hooked)) residents.Add(Spawn(points[Random.Range(0,points.Count)]));
            // The fishing rod now owns and displays the landed fish.
        }
        else
        {
            hooked.Goal = NextPool(hooked.Body.position + Vector3.up * Depth);
            if (!residents.Contains(hooked))
            {
                // Leave the escaping fish in view; retire the most distant patrol.
                var farthest = residents[0];
                foreach (var fish in residents)
                    if ((fish.Body.position-hooked.Body.position).sqrMagnitude >
                        (farthest.Body.position-hooked.Body.position).sqrMagnitude) farthest = fish;
                residents.Remove(farthest);
                Object.Destroy(farthest.Body.gameObject);
                residents.Add(hooked);
            }
        }
        hooked = null;
    }
}
