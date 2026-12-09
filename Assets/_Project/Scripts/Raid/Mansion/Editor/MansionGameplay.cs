using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Called by the estate scene author after the shell and furnished rooms have been built.
public static class MansionGameplay
{
    private const float Upstairs = 3.6f;
    private static readonly Vector3 PantryWindowSill = new(-9f, .48f, -6f);

    public static void Build(Transform root)
    {
        var scene = root.gameObject.scene;
        var navigation = Find<HouseNavigation>(scene);
        var resident = Find<NpcBrain>(scene);
        var player = Find<PlayerController>(scene);
        var furnishings = Named(root, "Furnishings");
        DestroyChild(navigation.transform, "Rooms");
        DestroyChild(navigation.transform, "Doors");
        var rooms = New("Rooms", navigation.transform);
        var pantry = Room(rooms, "1F_Pantry", -12, -4, -6, 0);
        var laundry = Room(rooms, "1F_Laundry", -12, -4, 0, 6);
        var dining = Room(rooms, "1F_Dining", 4, 12, -6, 0);
        var salon = Room(rooms, "1F_Salon", 4, 12, 0, 6);
        Room(rooms, "1F_Hall", -4, 4, -6, 6, hall:true);
        var bedroom = Room(rooms, "2F_Bedroom", -12, -4, -6, 0, true);
        var dressing = Room(rooms, "2F_Dressing", -12, -4, 0, 6, true);
        var collection = Room(rooms, "2F_Collection", 4, 12, -6, 0, true);
        var study = Room(rooms, "2F_Study", 4, 12, 0, 6, true);
        Room(rooms, "2F_Gallery", -4, 4, 3.8f, 6, true, true);
        Room(rooms, "2F_Balcony", -4, 4, -6, -4.5f, true, true);

        // The house navigation collects room/spot children from its own transform and
        // geometry separately. Keep furnishing tops, lamps and sleeping poses off the navmesh.
        navigation.Configure(new[] { root });
        SetArray(navigation, "obstacleRoots", new Object[] { furnishings });
        var bed = Named(furnishings, "Bedroom Bed");
        var bedBounds = BoundsOf(bed);
        Vector3 bedPose = new(bedBounds.center.x, Mathf.Lerp(bedBounds.min.y, bedBounds.max.y, .55f),
            bedBounds.center.z);
        var bedside = new Vector3(bed.position.x, Upstairs + .015f, bedBounds.max.z + .55f);
        AddActivity(bedroom, "Sleep", "Lie_Sleep", NpcPosture.Lie, bedside, bedPose, 90, NpcNeed.Energy);
        resident.transform.SetPositionAndRotation(bedside, Quaternion.Euler(0,90,0));
        Standing(furnishings, pantry, "Kitchen Basin", "WashHands", "Stand_WashHands", Vector3.forward, NpcNeed.Hygiene);
        Standing(furnishings, laundry, "Laundry Table", "Laundry", "Stand_Laundry", Vector3.back, NpcNeed.Chores);
        Standing(furnishings, dining, "Dining Sideboard", "DrinkWater", "Stand_Drink", Vector3.forward, NpcNeed.Hunger);
        Standing(furnishings, salon, "Salon Coffee Table", "Coffee", "Stand_Coffee", Vector3.left, NpcNeed.Hunger);
        Standing(furnishings, dressing, "Dressing Console", "Wardrobe", "Stand_Wardrobe", Vector3.back, NpcNeed.Chores);
        Standing(furnishings, collection, "Collection Console", "LookDisplay", "Stand_LookWindow", Vector3.forward, NpcNeed.Fun);
        Standing(furnishings, study, "Study Desk", "Papers", "Stand_Papers", Vector3.back, NpcNeed.Chores);

        player.transform.SetPositionAndRotation(PantryWindowSill + new Vector3(0,-.40f,-2.1f), Quaternion.identity);
        ConfigureDog(scene);
        ConfigureHiding(scene, furnishings);
        ConfigureExit(scene, root);
        Physics.SyncTransforms();
        ConfigureLoot(scene, furnishings, study, rooms);
    }

    private static RoomZone Room(Transform parent, string id, float left, float right, float near, float far,
        bool upper = false, bool hall = false)
    {
        var t = New(id, parent);
        t.position = new Vector3((left+right)*.5f, upper ? Upstairs : 0, (near+far)*.5f);
        var box = t.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0,1.6f,0);
        box.size = new Vector3(right-left,3.25f,far-near);
        var zone = t.gameObject.AddComponent<RoomZone>();
        zone.Configure(id, upper ? 2 : 1, hall, DoorPolicy.LeaveOpen, DoorPolicy.LeaveOpen, 0, 1);
        return zone;
    }

    private static void Standing(Transform furnishings, RoomZone room, string propName, string id,
        string animation, Vector3 approach, NpcNeed need)
    {
        var bounds = BoundsOf(Named(furnishings, propName));
        float radius = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(approach.x),0,Mathf.Abs(approach.z)));
        var feet = bounds.center + approach * (radius + .43f);
        feet.y = room.transform.position.y + .015f;
        AddActivity(room, id, animation, NpcPosture.Stand, feet, feet,
            Quaternion.LookRotation(-approach).eulerAngles.y, need);
    }

    private static void AddActivity(RoomZone room, string id, string animation, NpcPosture posture,
        Vector3 approach, Vector3 pose, float yaw, NpcNeed need)
    {
        var t = New(id, room.transform);
        t.SetPositionAndRotation(approach, Quaternion.Euler(0,yaw,0));
        var spot = t.gameObject.AddComponent<ActivitySpot>();
        var animationPoint = New("Pose",t);
        animationPoint.SetPositionAndRotation(pose,t.rotation);
        spot.SetAnimationSpot(animationPoint);
        spot.Configure(id, animation, posture, new Vector2(9,22), new[] {new NeedEffect(need,3)}, 85,.25f);
    }

    private static void ConfigureDog(Scene scene)
    {
        var dog = Find<DogBrain>(scene);
        var group = ReplaceRoot(scene, "Dog Patrol");
        // The patrol uses open, flat passages. The pantry remains beyond the threshold view.
        var positions = new[] { new Vector3(10.6f,.03f,-1.6f), new Vector3(6.05f,.03f,-2.55f),
            new Vector3(2.65f,.03f,-2.55f), new Vector3(2.65f,.03f,3.2f),
            new Vector3(6.1f,.03f,3.2f), new Vector3(8.05f,.03f,.8f) };
        var points = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            var point = New("Patrol " + (i + 1), group);
            var next = positions[(i + 1) % positions.Length];
            point.SetPositionAndRotation(positions[i], Quaternion.LookRotation(next - positions[i]));
            points[i] = point;
        }
        dog.transform.SetPositionAndRotation(positions[0],Quaternion.LookRotation(Vector3.left));
        SetArray(dog, "patrolSpots", points);
    }

    private static void ConfigureHiding(Scene scene, Transform furnishings)
    {
        var group = ReplaceRoot(scene, "HidingSpots");
        foreach (string name in new[] {"Dining Table", "Study Desk", "Laundry Table"})
        {
            var bounds = BoundsOf(Named(furnishings,name));
            var t = New("Under " + name, group);
            t.position = new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(bounds.size.x*.72f, Mathf.Min(.52f,bounds.size.y*.66f),bounds.size.z*.70f);
            box.center = Vector3.up*(box.size.y*.5f);
            box.isTrigger = true;
            t.gameObject.AddComponent<HidingSpot>();
        }
    }

    private static void ConfigureExit(Scene scene, Transform root)
    {
        var hinge = Named(root, "Front Door Hinge");
        var door = hinge.gameObject.AddComponent<RaidDoor>();
        var serialized = new SerializedObject(door);
        serialized.FindProperty("positiveHandle").vector3Value = new Vector3(1.23f,1.28f,.093f);
        serialized.FindProperty("negativeHandle").vector3Value = new Vector3(1.23f,1.28f,-.093f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var exit = Find<RaidExtraction>(scene);
        exit.transform.SetPositionAndRotation(new Vector3(0,.01f,-6),Quaternion.Euler(0,180,0));
        var window = New("Open Pantry Window Crossing", exit.transform);
        window.SetPositionAndRotation(PantryWindowSill, exit.transform.rotation);
        var opening = window.gameObject.AddComponent<BoxCollider>();
        opening.isTrigger = true;
        opening.center = new Vector3(0,.77f,0);
        opening.size = new Vector3(1.50f,1.78f,.44f);
        var props = new SerializedObject(exit);
        props.FindProperty("promptFont").objectReferenceValue = Resources.Load<Font>("Paperlogy-5Medium");
        props.FindProperty("frontDoor").objectReferenceValue=door;
        props.FindProperty("crossingHalfWidth").floatValue=.68f;
        props.FindProperty("openWindow").objectReferenceValue=opening;
        props.ApplyModifiedPropertiesWithoutUndo();
        var movie = new SerializedObject(exit.GetComponent<RaidExitCutscene>());
        movie.FindProperty("frontDoor").objectReferenceValue=door;
        var cameraPoint = (Transform)movie.FindProperty("cameraPoint").objectReferenceValue;
        cameraPoint.position = exit.transform.position + new Vector3(1.65f,1.1f,-3.9f);
        cameraPoint.LookAt(exit.transform.position + Vector3.up*.4f);
        movie.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureLoot(Scene scene, Transform furnishings, RoomZone study, Transform rooms)
    {
        var spawner = Find<RaidLootSpawner>(scene);
        var props = new SerializedObject(spawner);
        props.FindProperty("mansionAssortment").boolValue = true;
        props.FindProperty("useFixedItemCounts").boolValue = true;
        props.FindProperty("roomDecor").arraySize = 0;
        var surfaces = props.FindProperty("surfaces");
        surfaces.arraySize = 0;
        foreach (string name in new[] {"Pantry Shelf","Pantry Cabinet","Laundry Table","Dining Table",
            "Dining Sideboard","Salon Coffee Table","Bedroom Nightstand","Dressing Console",
            "Collection Console","Study Desk","Study Safe","Study Bookcase"})
        {
            var prop = Named(furnishings,name);
            var zone = rooms.GetComponentsInChildren<RoomZone>()
                .First(r=>r.Contains(prop.position + Vector3.up*.1f));
            foreach (var col in prop.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger))
            {
                surfaces.InsertArrayElementAtIndex(surfaces.arraySize);
                var surface = surfaces.GetArrayElementAtIndex(surfaces.arraySize - 1);
                surface.FindPropertyRelative("collider").objectReferenceValue = col;
                surface.FindPropertyRelative("room").objectReferenceValue = zone;
                surface.FindPropertyRelative("includeLowerShelves").boolValue = name is "Study Bookcase" or "Pantry Shelf";
                surface.FindPropertyRelative("lootOnly").boolValue = true;
                surface.FindPropertyRelative("decorOnly").boolValue = false;
            }
        }
        props.FindProperty("stepRoutes").arraySize=0;
        props.ApplyModifiedPropertiesWithoutUndo();
        AddMovableSeat(furnishings,study,spawner);
    }

    private static void AddMovableSeat(Transform furnishings, RoomZone study, RaidLootSpawner spawner)
    {
        var footstool = Named(furnishings,"Study Footstool");
        var bounds = BoundsOf(footstool);
        var seat = New("Study footstool step", study.transform);
        seat.position = footstool.position;
        footstool.SetParent(seat,true);
        foreach (var col in footstool.GetComponentsInChildren<Collider>()) col.enabled=false;
        var box = seat.gameObject.AddComponent<BoxCollider>();
        box.center = seat.InverseTransformPoint(bounds.center);
        box.size = bounds.size;
        var rigid = seat.gameObject.AddComponent<Rigidbody>();
        rigid.isKinematic = true;
        rigid.useGravity=false;
        var prop = seat.gameObject.AddComponent<Pushable>();
        var serialized = new SerializedObject(prop);
        serialized.FindProperty("rb").objectReferenceValue=rigid;
        serialized.FindProperty("box").objectReferenceValue=box;
        serialized.FindProperty("obstacleMask").intValue=Physics.DefaultRaycastLayers;
        serialized.FindProperty("keepOnSupport").boolValue=true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var desk=Named(furnishings,"Study Desk");
        var surface=desk.GetComponentsInChildren<Collider>().First(c=>c.enabled&&!c.isTrigger);
        var deskBounds=surface.bounds;
        var landing=new Vector3(deskBounds.center.x,deskBounds.max.y+.03f,deskBounds.min.z+.18f);
        var dock=new Vector3(landing.x,Upstairs,deskBounds.min.z-box.size.z*.5f-.14f);
        var route=study.gameObject.AddComponent<RaidLootStepRoute>();
        route.Configure(surface,prop,study,dock,landing,dock+Vector3.back*(box.size.z*.5f+.20f));
        SetArray(spawner,"stepRoutes",new Object[]{route});
    }

    private static Transform ReplaceRoot(Scene scene,string name)
    {
        var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name==name);
        if(old!=null) Object.DestroyImmediate(old);
        var root=new GameObject(name);
        SceneManager.MoveGameObjectToScene(root,scene);
        return root.transform;
    }

    private static void DestroyChild(Transform parent,string name)
    {
        var t=parent.Find(name);
        if (t!=null) Object.DestroyImmediate(t.gameObject);
    }

    private static Transform New(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        return t;
    }

    private static T Find<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).Single();

    private static Transform Named(Transform parent,string name) =>
        parent.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);

    private static Bounds BoundsOf(Transform prop)
    {
        var renderers = prop.GetComponentsInChildren<MeshRenderer>();
        var bounds = renderers[0].bounds;
        foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static bool HasCoverAccess(HidingSpot spot, CharacterController body)
    {
        var cover = spot.GetComponent<BoxCollider>().bounds;
        var feet = new Vector3(cover.center.x, cover.min.y + .025f, cover.center.z);
        float playerHeight = Mathf.Max(body.bounds.size.y, body.height * Mathf.Abs(body.transform.lossyScale.y));
        // Test a continuous player-sized corridor from the aisle through a furniture opening.
        foreach (var approach in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
        {
            var lateral = Vector3.Cross(approach, Vector3.up);
            float depth = Mathf.Abs(Vector3.Dot(cover.extents, approach));
            float width = Mathf.Abs(Vector3.Dot(cover.extents, lateral));
            foreach (float offset in new[] { 0f, -.6f, .6f })
            {
                var inside = feet + lateral * (offset * width) + approach * (depth * .4f);
                if (!spot.Contains(inside + Vector3.up * (playerHeight / 2))) continue;
                var start = feet + lateral * (offset * width) + approach * (depth / .7f + .3f);
                int steps = Mathf.CeilToInt(Vector3.Distance(start, inside) / .05f);
                bool clear = true;
                for (int i = 0; i <= steps; i++)
                {
                    if (RaidLootStepRoute.StandingSpace(Vector3.Lerp(start, inside, (float)i / steps), body, null)) continue;
                    clear = false;
                    break;
                }
                if (clear) return true;
            }
        }
        return false;
    }

    // Run on the saved scene in Edit Mode. The same pickup planner that runs in Start checks
    // geometry, headroom, line of sight and standing/jump access before pooling candidates.
    public static string Validate()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "04_MansionRaid" || Application.isPlaying)
            throw new InvalidOperationException("Open 04_MansionRaid in Edit Mode before validating.");
        var nav = Find<HouseNavigation>(scene);
        var player = Find<PlayerController>(scene);
        var issues = new List<string>();
        Physics.SyncTransforms();
        nav.Build();
        try
        {
            if (!nav.IsBuilt) throw new InvalidOperationException(nav.BuildReport);
            var path = new NavMeshPath();
            bool Reachable(Vector3 a, Vector3 b)
            {
                return NavMesh.SamplePosition(a, out var start, .60f, NavMesh.AllAreas) &&
                       NavMesh.SamplePosition(b, out var end, .60f, NavMesh.AllAreas) &&
                       NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) &&
                       path.status == NavMeshPathStatus.PathComplete;
            }
            // The entry stairs are squirrel-sized. Resident routes begin on the pantry floor.
            Vector3 pantryFloor = PantryWindowSill + new Vector3(0,-.48f,1.55f);
            foreach (var spot in nav.Spots)
                if (!Reachable(pantryFloor, spot.transform.position))
                    issues.Add("activity " + spot.ActivityId + " in " + spot.Room.RoomId);
            var routeMethod = typeof(HouseNavigation).GetMethod("TryGetStairRoute", BindingFlags.Instance | BindingFlags.NonPublic);
            int stairTrips = 0;
            var flights = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider>())
                .Where(c => c.name == "Stair Walk Surface");
            foreach (var flight in flights)
            {
                float x = flight.bounds.center.x;
                var bottom = new Vector3(x, 0, -3.45f);
                var top = new Vector3(x, Upstairs, 4.6f);
                foreach (bool ascending in new[] { true, false })
                {
                    Vector3 start = ascending ? bottom : top;
                    Vector3 end = ascending ? top : bottom;
                    var args = new object[] { start, end, null, null };
                    if ((bool)routeMethod.Invoke(nav, args) && Mathf.Abs(((Vector3)args[2]).x - x) < .9f &&
                        Mathf.Abs(((Vector3)args[3]).x - x) < .9f && Reachable(start,end)) stairTrips++;
                    else issues.Add(flight.transform.parent.name + (ascending ? " ascent" : " descent"));
                }
            }
            var patrol = new SerializedObject(Find<DogBrain>(scene)).FindProperty("patrolSpots");
            for (int i=0;i<patrol.arraySize;i++)
            {
                var a=(Transform)patrol.GetArrayElementAtIndex(i).objectReferenceValue;
                var b=(Transform)patrol.GetArrayElementAtIndex((i+1)%patrol.arraySize).objectReferenceValue;
                if (!Reachable(a.position,b.position) || path.corners.Any(p=>Mathf.Abs(p.y-a.position.y)>.35f))
                    issues.Add("dog patrol " + a.name + " to " + b.name);
            }
            var plan = new List<RaidLootSpawner.SpawnPreviewPatch>();
            int layouts = Find<RaidLootSpawner>(scene).CollectSpawnPreview(30,plan);
            int prizes = plan.Where(p=>p.ItemId=="gold_watch" && p.RoomId is "2F_Collection" or "2F_Dressing")
                .Select(p=>p.Seed).Distinct().Count();
            int pantry = plan.Where(p=>p.RoomId=="1F_Pantry" && p.ItemId is "chestnut" or "mixed_nuts")
                .Select(p=>p.Seed).Distinct().Count();
            int deskPrizes = plan.Where(p => p.RoomId == "2F_Study" && p.RequiresPush &&
                    p.ItemId is "leather_notebook" or "game_console")
                .Select(p => p.Seed).Distinct().Count();
            int varied = plan.GroupBy(p => p.Seed).Count(layout =>
                layout.Count() >= 24 && layout.Select(p => p.ItemId).Distinct().Count() >= 18 &&
                layout.Where(p => p.Value >= 90).Select(p => p.ItemId).Distinct().Count() >= 5 &&
                layout.Select(p => p.RoomId).Distinct().Count() == 8);
            if (layouts != 30 || prizes != layouts || pantry != layouts || deskPrizes != layouts || varied != layouts)
                issues.Add("incomplete seeded loot coverage");
            var routes = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RaidLootStepRoute>()).ToArray();
            var body = player.GetComponent<CharacterController>();
            var cover = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HidingSpot>()).ToArray();
            foreach (var spot in cover)
                if (!HasCoverAccess(spot, body)) issues.Add("concealment blocked: " + spot.name);
            foreach (var route in routes)
                if (!route.Validate(body,out string reason))
                    issues.Add("footstool: " + reason);
            return $"Navigation {nav.BuildReport}; activities {nav.Spots.Count}; stair trips {stairTrips}/4; dog legs {patrol.arraySize}; " +
                $"covers {cover.Length}; layouts {layouts}/30; assorted layouts {varied}/30; heirlooms {prizes}/30; pantry food {pantry}/30; desk prizes {deskPrizes}/30; " +
                "issues: " + (issues.Count==0 ? "none" : string.Join(", ",issues));
        }
        finally { nav.Clear(); }
    }

    private static void SetArray(Object owner, string field, Object[] values)
    {
        var obj=new SerializedObject(owner);
        var array=obj.FindProperty(field);
        array.arraySize=values.Length;
        for(int i=0;i<values.Length;i++) array.GetArrayElementAtIndex(i).objectReferenceValue=values[i];
        obj.ApplyModifiedPropertiesWithoutUndo();
    }
}
