#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// TEMP (Sandbox_Player only): builds the NPC_AI rig for the FlatFamily (1F) / FlatOpenplan (2F) house.
// Everything is created under one root "NPC_AI" so the house prefabs are untouched; re-running replaces it.
// The activity table below is the design table (day life) and doubles as documentation.
public static class NpcSandboxSetup_TEMP
{
    private struct RoomDef
    {
        public string Id, Shell, House; public int Floor; public bool Hall;
        public DoorPolicy Enter, Exit; public float Chance, Pref;
    }

    private struct SpotDef
    {
        public string Room, Id, Furniture, Anim; public NpcPosture Pose; public bool FaceAway;
        public float Min, Max, Cooldown, Chain; public NeedEffect[] Effects;
    }

    private static NeedEffect N(NpcNeed n, float v) => new NeedEffect(n, v);

    private static readonly RoomDef[] Rooms =
    {
        R("1F_Hall", "FlatFamily", "Hall", 1, true, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0f, 1f),
        R("1F_Living", "FlatFamily", "Living", 1, false, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0f, 1.2f),
        R("1F_Kitchen", "FlatFamily", "Kitchen", 1, false, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0f, 1.2f),
        R("1F_Bedroom", "FlatFamily", "Bedroom", 1, false, DoorPolicy.Close, DoorPolicy.Chance, 0.5f, 0.6f),
        R("1F_Office", "FlatFamily", "Office", 1, false, DoorPolicy.Chance, DoorPolicy.Chance, 0.5f, 1f),
        R("1F_Bathroom", "FlatFamily", "Bathroom", 1, false, DoorPolicy.Close, DoorPolicy.LeaveOpen, 0f, 1f),
        R("1F_Utility", "FlatFamily", "Utility", 1, false, DoorPolicy.Chance, DoorPolicy.Chance, 0.5f, 1f),
        R("1F_Garage", "FlatFamily", "Garage", 1, false, DoorPolicy.Chance, DoorPolicy.Chance, 0.5f, 1f),
        R("1F_Kids", "FlatFamily", "Kids", 1, false, DoorPolicy.Chance, DoorPolicy.Chance, 0.5f, 1f),
        R("2F_Hall", "FlatOpenplan", "Hall", 2, true, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0f, 1f),
        R("2F_OpenPlan", "FlatOpenplan", "OpenPlan", 2, false, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0f, 1.2f),
        R("2F_Bedroom", "FlatOpenplan", "Bedroom", 2, false, DoorPolicy.Close, DoorPolicy.Chance, 0.5f, 0.6f),
        R("2F_Office", "FlatOpenplan", "Office", 2, false, DoorPolicy.Chance, DoorPolicy.Chance, 0.5f, 1f),
        R("2F_Bathroom", "FlatOpenplan", "Bathroom", 2, false, DoorPolicy.Close, DoorPolicy.LeaveOpen, 0f, 1f),
    };

    private static RoomDef R(string id, string house, string shell, int floor, bool hall, DoorPolicy enter, DoorPolicy exit, float chance, float pref) =>
        new RoomDef { Id = id, House = house, Shell = shell, Floor = floor, Hall = hall, Enter = enter, Exit = exit, Chance = chance, Pref = pref };

    private static SpotDef S(string room, string id, string furniture, string anim, NpcPosture pose, bool faceAway,
        float min, float max, float cooldown, float chain, params NeedEffect[] effects) =>
        new SpotDef { Room = room, Id = id, Furniture = furniture, Anim = anim, Pose = pose, FaceAway = faceAway,
            Min = min, Max = max, Cooldown = cooldown, Chain = chain, Effects = effects };

    // Day-life activity table (design table 6).
    private static readonly SpotDef[] Spots =
    {
        S("1F_Living", "WatchTV", "Seat_Sofa_06", "Sit_TV", NpcPosture.Sit, true, 25, 45, 120, 0.5f, N(NpcNeed.Fun, 2.5f), N(NpcNeed.Energy, 0.3f)),
        S("1F_Living", "SofaNap", "Seat_Armchair_08", "Sit_Nap", NpcPosture.Sit, true, 30, 60, 300, 0.3f, N(NpcNeed.Energy, 2f)),
        S("1F_Living", "LookWindow", "#LivingGlass", "Stand_LookWindow", NpcPosture.Stand, false, 10, 20, 120, 0.5f, N(NpcNeed.Fun, 2f)),
        S("1F_Kitchen", "Cook", "Appl_Oven_03", "Stand_Cook", NpcPosture.Stand, false, 20, 40, 180, 0.6f, N(NpcNeed.Hunger, 3f)),
        S("1F_Kitchen", "OpenFridge", "Appl_Fridge_01", "Stand_Fridge", NpcPosture.Stand, false, 6, 12, 120, 0.6f, N(NpcNeed.Hunger, 3.5f)),
        S("1F_Kitchen", "DrinkWater", "Kitchen_Base_08", "Stand_Drink", NpcPosture.Stand, false, 5, 10, 90, 0.5f, N(NpcNeed.Hunger, 1f), N(NpcNeed.Fun, 0.5f)),
        S("1F_Bedroom", "Sleep", "Bed_Double_07", "Lie_Sleep", NpcPosture.Lie, true, 40, 80, 400, 0.2f, N(NpcNeed.Energy, 3f)),
        S("1F_Bedroom", "Wardrobe", "Storage_Drawers_08", "Stand_Wardrobe", NpcPosture.Stand, false, 6, 12, 200, 0.4f, N(NpcNeed.Chores, 3f)),
        S("1F_Office", "Computer", "Office_Desk_05", "Sit_Computer", NpcPosture.Sit, false, 30, 60, 200, 0.4f, N(NpcNeed.Chores, 1.5f), N(NpcNeed.Fun, 1f)),
        S("1F_Office", "Papers", "Office_FileCabinet_03", "Stand_Papers", NpcPosture.Stand, false, 8, 15, 180, 0.4f, N(NpcNeed.Chores, 3f)),
        S("1F_Bathroom", "Toilet", "Bath_Toilet_04", "Sit_Toilet", NpcPosture.Sit, true, 10, 20, 60, 0.8f, N(NpcNeed.Bladder, 8f)),
        S("1F_Bathroom", "WashHands", "Bath_Vanity_04", "Stand_WashHands", NpcPosture.Stand, false, 5, 10, 60, 0.3f, N(NpcNeed.Hygiene, 6f)),
        S("1F_Utility", "Laundry", "Appl_Washer_01", "Stand_Laundry", NpcPosture.Stand, false, 15, 30, 240, 0.3f, N(NpcNeed.Chores, 3f)),
        S("1F_Garage", "Tools", "Util_Workbench_02", "Stand_Tools", NpcPosture.Stand, false, 20, 40, 240, 0.2f, N(NpcNeed.Fun, 2f), N(NpcNeed.Chores, 1.5f)),
        S("1F_Kids", "TidyToys", "Kids_ToyBox_04", "Stand_Tidy", NpcPosture.Stand, false, 10, 20, 240, 0.2f, N(NpcNeed.Chores, 3f)),
        S("1F_Hall", "CheckFrontDoor", "#EntryDoor", "Stand_CheckDoor", NpcPosture.Stand, false, 4, 8, 240, 0f, N(NpcNeed.Chores, 2f)),
        S("2F_OpenPlan", "Coffee", "Kitchen_Island_04", "Stand_Coffee", NpcPosture.Stand, false, 10, 20, 180, 0.6f, N(NpcNeed.Hunger, 2f), N(NpcNeed.Fun, 1f)),
        S("2F_OpenPlan", "ReadOnSofa", "Seat_Sofa_06", "Sit_Read", NpcPosture.Sit, true, 30, 60, 200, 0.4f, N(NpcNeed.Fun, 2f), N(NpcNeed.Energy, 0.8f)),
        S("2F_OpenPlan", "Eat", "Table_Dining_11", "Sit_Eat", NpcPosture.Sit, false, 20, 35, 240, 0.4f, N(NpcNeed.Hunger, 4f)),
        S("2F_Bedroom", "Sleep", "Bed_Double_07", "Lie_Sleep", NpcPosture.Lie, true, 40, 80, 400, 0.2f, N(NpcNeed.Energy, 3f)),
        S("2F_Office", "Work", "Office_Desk_05", "Sit_Computer", NpcPosture.Sit, false, 30, 60, 200, 0.4f, N(NpcNeed.Chores, 1.5f), N(NpcNeed.Fun, 1f)),
        S("2F_Bathroom", "Toilet", "Bath_Toilet_04", "Sit_Toilet", NpcPosture.Sit, true, 10, 20, 60, 0.8f, N(NpcNeed.Bladder, 8f)),
        S("2F_Bathroom", "WashFace", "Bath_Vanity_04", "Stand_WashFace", NpcPosture.Stand, false, 5, 10, 60, 0.3f, N(NpcNeed.Hygiene, 6f)),
    };

    public static string Run()
    {
        var log = new System.Text.StringBuilder();
        var family = GameObject.Find("FlatFamily");
        var openplan = GameObject.Find("FlatOpenplan");
        if (family == null || openplan == null) return "house roots not found";

        var old = GameObject.Find("NPC_AI");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("NPC_AI");
        var nav = root.AddComponent<HouseNavigation>();
        nav.Configure(new[] { family.transform, openplan.transform });

        // Rooms from the Shell meshes.
        var roomMap = new Dictionary<string, RoomZone>();
        var roomBounds = new Dictionary<string, Bounds>();
        var roomsRoot = new GameObject("Rooms").transform; roomsRoot.SetParent(root.transform, false);
        foreach (var def in Rooms)
        {
            var house = def.House == "FlatFamily" ? family.transform : openplan.transform;
            var shell = house.Find("Shell/SM_LPI_Room_" + def.Shell);
            if (shell == null) { log.AppendLine("missing shell " + def.Shell); continue; }
            var b = shell.GetComponent<Renderer>().bounds;
            var go = new GameObject(def.Id, typeof(BoxCollider), typeof(RoomZone));
            go.transform.SetParent(roomsRoot, false);
            go.transform.position = b.center;
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(Mathf.Max(0.5f, b.size.x - 0.3f), b.size.y, Mathf.Max(0.5f, b.size.z - 0.3f));
            var zone = go.GetComponent<RoomZone>();
            zone.Configure(def.Id, def.Floor, def.Hall, def.Enter, def.Exit, def.Chance, def.Pref);
            roomMap[def.Id] = zone; roomBounds[def.Id] = b;
        }

        // Doors: every interior door leaf (RaidDoor) except the front door.
        var doorsRoot = new GameObject("Doors").transform; doorsRoot.SetParent(root.transform, false);
        int doorCount = 0;
        foreach (var house in new[] { family.transform, openplan.transform })
        {
            foreach (var rd in house.GetComponentsInChildren<RaidDoor>(true))
            {
                // exterior doors (front door, garage door) are not part of the indoor routine
                if (rd.transform.parent != null && (rd.transform.parent.name == "Entry Door" || rd.transform.parent.name.Contains("GarageDoor"))) continue;
                var go = new GameObject("Door_" + (house == family.transform ? "1F_" : "2F_") + doorCount, typeof(DoorPassage));
                go.transform.SetParent(doorsRoot, false);
                go.transform.position = rd.transform.position;
                go.GetComponent<DoorPassage>().Configure(rd);
                doorCount++;
            }
        }

        // Build the NavMesh once in the editor to drop the spots onto it.
        nav.Build();
        log.AppendLine(nav.BuildReport);

        var spawnPoint = new Vector3(3f, 0f, 0f);
        if (NavMesh.SamplePosition(spawnPoint, out var spawnHit, 2f, NavMesh.AllAreas)) spawnPoint = spawnHit.position;
        var reachPath = new NavMeshPath();

        int spotCount = 0;
        foreach (var def in Spots)
        {
            if (!roomMap.TryGetValue(def.Room, out var zone)) { log.AppendLine("no room " + def.Room); continue; }
            var rb = roomBounds[def.Room];
            Bounds fb;
            Transform furniture;
            if (!FindFurniture(def, zone.Floor, rb, family, openplan, out fb, out furniture)) { log.AppendLine("no furniture for " + def.Room + "/" + def.Id); continue; }
            // Prefer the side of the furniture facing the middle of the room, then the other sides; the stand
            // point must be on the floor (not on furniture) and walkable from the hall.
            var toRoom = rb.center - fb.center; toRoom.y = 0f;
            Vector3 main = Mathf.Abs(toRoom.x) > Mathf.Abs(toRoom.z) ? new Vector3(Mathf.Sign(toRoom.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toRoom.z));
            var axes = new[] { main, new Vector3(main.z, 0, -main.x), new Vector3(-main.z, 0, main.x), -main };
            Vector3 stand = Vector3.zero, axis = main; bool placed = false;
            foreach (var ax in axes)
            {
                float extent = Mathf.Abs(Vector3.Dot(fb.extents, ax));
                foreach (float gap in new[] { 0.4f, 0.55f, 0.7f, 0.9f })
                {
                    var probe = new Vector3(fb.center.x, rb.min.y + 0.15f, fb.center.z) + ax * (extent + gap);
                    if (!NavMesh.SamplePosition(probe, out var hit, 0.35f, NavMesh.AllAreas)) continue;
                    if (hit.position.y - (rb.min.y + 0.15f) > 0.15f) continue; // on top of furniture
                    if (!NavMesh.CalculatePath(spawnPoint, hit.position, NavMesh.AllAreas, reachPath) ||
                        reachPath.status != NavMeshPathStatus.PathComplete) continue;
                    stand = hit.position; axis = ax; placed = true; break;
                }
                if (placed) break;
            }
            // Fallback: nearest reachable floor point on rings around the furniture (window walls, crowded corners).
            for (float radius = 0.6f; !placed && radius <= 2.0f; radius += 0.2f)
            {
                float bestD = float.MaxValue;
                for (int a = 0; a < 24; a++)
                {
                    float ang = a * Mathf.PI * 2f / 24f;
                    var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    var probe = new Vector3(fb.center.x, rb.min.y + 0.15f, fb.center.z) + dir * (radius + Mathf.Min(fb.extents.x, fb.extents.z));
                    if (!rb.Contains(new Vector3(probe.x, rb.center.y, probe.z))) continue;
                    if (!NavMesh.SamplePosition(probe, out var hit, 0.3f, NavMesh.AllAreas)) continue;
                    if (hit.position.y - (rb.min.y + 0.15f) > 0.15f) continue;
                    if (!NavMesh.CalculatePath(spawnPoint, hit.position, NavMesh.AllAreas, reachPath) ||
                        reachPath.status != NavMeshPathStatus.PathComplete) continue;
                    var flat = hit.position - fb.center; flat.y = 0f;
                    if (flat.magnitude < bestD) { bestD = flat.magnitude; stand = hit.position; axis = flat.normalized; placed = true; }
                }
            }
            if (!placed) { log.AppendLine("no reachable floor point for " + def.Room + "/" + def.Id); continue; }
            Vector3 facing = def.FaceAway ? (furniture != null ? furniture.forward : axis) : fb.center - stand;
            var go = new GameObject("Spot_" + def.Id, typeof(ActivitySpot));
            go.transform.SetParent(zone.transform, true);
            go.transform.position = stand;
            var activity = go.GetComponent<ActivitySpot>();
            activity.Configure(def.Id, def.Anim, def.Pose, new Vector2(def.Min, def.Max), def.Effects, def.Cooldown, def.Chain);
            Vector3 posePosition = stand;
            if (furniture != null && def.Pose == NpcPosture.Sit)
            {
                float seatHeight = def.Id == "Toilet" ? 0.43f : 0.45f;
                posePosition = new Vector3(fb.center.x, (zone.Floor == 1 ? family : openplan).transform.position.y + seatHeight, fb.center.z);
                if (def.Furniture.Contains("Desk") || def.Furniture.Contains("Dining"))
                {
                    float closest = float.PositiveInfinity;
                    foreach (var chair in (zone.Floor == 1 ? family : openplan).GetComponentsInChildren<Renderer>())
                    {
                        if (!chair.name.StartsWith("SM_LPI_Office_Chair") && !chair.name.StartsWith("SM_LPI_Seat_Chair")) continue;
                        var center = chair.bounds.center;
                        if (center.x < rb.min.x || center.x > rb.max.x || center.z < rb.min.z || center.z > rb.max.z) continue;
                        float distance = (center - fb.center).sqrMagnitude;
                        if (distance >= closest) continue;
                        closest = distance;
                        facing = chair.transform.forward;
                        posePosition = new Vector3(center.x, (zone.Floor == 1 ? family : openplan).transform.position.y + 0.49f, center.z);
                    }
                }
            }
            else if (def.Pose == NpcPosture.Lie)
                posePosition = new Vector3(fb.center.x, Mathf.Lerp(fb.min.y, fb.max.y, 0.55f), fb.center.z);

            var pose = new GameObject("Anim_" + def.Id).transform;
            pose.SetParent(zone.transform, true);
            pose.position = posePosition;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.0001f)
                pose.rotation = Quaternion.LookRotation(facing, Vector3.up);
            activity.SetAnimationSpot(pose);
            spotCount++;
        }

        // NPC placeholder (capsule) in the 1F hall.
        var npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        npc.name = "NPC_MiddleAgedMan_TEMP";
        npc.transform.SetParent(root.transform, false);
        Object.DestroyImmediate(npc.GetComponent<Collider>());
        npc.transform.localScale = new Vector3(0.55f, 0.875f, 0.55f);
        var body = npc; // the capsule's pivot is its centre; wrap it so the NPC pivot is at the feet
        var npcRoot = new GameObject("NPC_MiddleAgedMan", typeof(NpcBrain));
        npcRoot.transform.SetParent(root.transform, false);
        var spawn = spawnPoint;
        npcRoot.transform.position = spawn;
        npcRoot.transform.rotation = Quaternion.Euler(0, -90, 0);
        body.transform.SetParent(npcRoot.transform, false);
        body.transform.localPosition = new Vector3(0, 0.875f, 0);
        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Facing_TEMP"; Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.transform.SetParent(npcRoot.transform, false);
        nose.transform.localPosition = new Vector3(0, 1.5f, 0.25f); nose.transform.localScale = new Vector3(0.12f, 0.08f, 0.2f);

        nav.Clear(); // the runtime component rebuilds on Awake
        log.AppendLine($"rooms {roomMap.Count}, doors {doorCount}, spots {spotCount}, npc at {spawn}");
        return log.ToString();
    }

    // Walkable NavMesh area inside each room box (m²); call after HouseNavigation.Build().
    public static string RoomCoverage(HouseNavigation nav)
    {
        var tri = NavMesh.CalculateTriangulation();
        var sb = new System.Text.StringBuilder();
        foreach (var room in nav.Rooms)
        {
            float area = 0f;
            for (int i = 0; i < tri.indices.Length; i += 3)
            {
                var a = tri.vertices[tri.indices[i]]; var b = tri.vertices[tri.indices[i + 1]]; var c = tri.vertices[tri.indices[i + 2]];
                if (room.Contains((a + b + c) / 3f + Vector3.up * 0.5f))
                    area += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            }
            var size = room.GetComponent<BoxCollider>().size;
            sb.Append(room.RoomId).Append(' ').Append(area.ToString("F1")).Append('/').Append((size.x * size.z).ToString("F0")).Append("m²  ");
        }
        return sb.ToString();
    }

    // Top-down render of the NavMesh over the given floor into a PNG (Temp/ClaudeScreens).
    public static string RenderTop(string file, float cameraY, float far, Vector3 center, float size)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
        var tri = NavMesh.CalculateTriangulation();
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var verts = new Vector3[tri.vertices.Length];
        for (int i = 0; i < verts.Length; i++) verts[i] = tri.vertices[i] + Vector3.up * 0.05f;
        mesh.vertices = verts; mesh.triangles = tri.indices;
        var viz = new GameObject("TEMP_NavViz") { hideFlags = HideFlags.HideAndDontSave };
        viz.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.1f, 0.9f, 0.3f));
        viz.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var camGo = new GameObject("TEMP_TopCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = size;
        cam.transform.SetPositionAndRotation(new Vector3(center.x, cameraY, center.z), Quaternion.Euler(90, 0, 0));
        cam.nearClipPlane = 0.01f; cam.farClipPlane = far; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black; cam.enabled = false;
        var rt = new RenderTexture(1100, 800, 24); cam.targetTexture = rt; cam.aspect = 1100f / 800f;
        try
        {
            cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1100, 800, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1100, 800), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return "written " + file;
        }
        finally
        {
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo); Object.DestroyImmediate(viz);
            Object.DestroyImmediate(mesh); Object.DestroyImmediate(mat);
        }
    }

    private static bool FindFurniture(SpotDef def, int floor, Bounds room, GameObject family, GameObject openplan,
        out Bounds bounds, out Transform furniture)
    {
        bounds = default;
        furniture = null;
        var house = floor == 1 ? family.transform : openplan.transform;
        if (def.Furniture == "#LivingGlass")
        {
            var g = house.Find("Shell/SM_LPI_Room_LivingGlass");
            if (g == null) return false;
            // the pane nearest the room's far wall
            var gb = g.GetComponent<Renderer>().bounds;
            bounds = new Bounds(new Vector3(gb.center.x, room.min.y + 1f, room.max.z - 0.1f), new Vector3(1f, 1f, 0.1f));
            furniture = g;
            return true;
        }
        if (def.Furniture == "#EntryDoor")
        {
            var e = family.transform.Find("Exterior Entry/Entry Door");
            if (e == null) return false;
            bounds = e.GetComponent<Renderer>().bounds;
            furniture = e;
            return true;
        }
        float best = float.MaxValue; bool found = false;
        foreach (var r in house.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("SM_LPI_" + def.Furniture)) continue;
            var c = r.bounds.center;
            if (c.x < room.min.x || c.x > room.max.x || c.z < room.min.z || c.z > room.max.z) continue;
            float d = (new Vector2(c.x, c.z) - new Vector2(room.center.x, room.center.z)).sqrMagnitude;
            if (d < best) { best = d; bounds = r.bounds; furniture = r.transform; found = true; }
        }
        return found;
    }
}
#endif
