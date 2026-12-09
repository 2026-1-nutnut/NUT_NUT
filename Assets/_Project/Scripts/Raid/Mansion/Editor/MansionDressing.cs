using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only authoring; the saved level contains regular DOLLHOUSE prefab instances.
public static class MansionDressing
{
    const string Pack = "Assets/LowPolyInteriors/";
    const float UpperFloor = 3.6f;
    static readonly Color Amber = new Color(1f, .78f, .53f);
    static readonly Color Linen = new Color(.82f, .92f, .86f);

    public static void Build(Transform root)
    {
        var furnishings = Group(root, "Furnishings");
        var props = new Props(furnishings);
        Kitchen(props);
        Laundry(props);
        Dining(props);
        Salon(props);
        Hall(props);
        Bedroom(props);
        DressingRoom(props);
        Collection(props);
        Study(props);
        Gallery(props);
    }

    static void Kitchen(Props p)
    {
        p.Room("Butler’s pantry", 0);
        var cabinet = p.Place("Kitchen_Base_12", -6.3f, -5.57f, 180, "Pantry Cabinet");
        p.Place("Kitchen_SinkBase_01", -7.25f, -5.57f, 180, "Kitchen Basin");
        var pantry = p.Place("Storage_Shelving_02", -11, -5.54f, 180, "Pantry Shelf");
        p.Shelf(pantry, "Ware_Canister_02", .25f, .8f);
        p.Shelf(pantry, "Food_HoneyJar_01", -.22f, 1.4f);
        p.Top(cabinet, "Ware_Board_01", .25f, .04f, 9);
        p.Place("Appl_Fridge_02", -5.25f, -5.5f, 180);
        var island = p.Place("Kitchen_Island_02", -6.45f, -1.4f, 4);
        p.Top(island, "Ware_BreadBin_01", -.32f, -.06f, -3);
        p.Top(island, "Food_Baguette_01", .3f, .06f, 52);
        p.Place("Food_PotatoSack_01", -10.25f, -5.46f, 14);
        p.Place("Decor_Basket_01", -9.97f, -5.61f, 8);
        p.Place("Text_RugRunner_02", -7.2f, -4.34f, 0, solid:false);
        p.Pendant("Light_Pendant_02", -6.35f, -1.4f, 3.44f, Linen, 3.6f, 4.3f, true);
        p.Pendant("Light_Flush_02", -9.55f, -4.65f, 3.44f, Amber, 2.5f, 4.2f);
    }

    static void Laundry(Props p)
    {
        p.Room("Linen and silver room", 0);
        var work = p.Place("Table_Dining_07", -7, 5.35f, 0, "Laundry Table",
            size:new Vector3(1.85f,.85f,.83f));
        p.Top(work, "Text_TeaTowelFolded_01", -.38f, 0, -7);
        p.Place("Appl_Washer_02", -5.28f, .54f, 180);
        p.Place("Appl_Dryer_01", -6.03f, .54f, 180);
        p.Place("Util_Hamper_02", -4.62f, .66f, 166);
        p.Place("Storage_Cabinet_03", -8.85f, 5.45f, 0);
        p.Place("Util_IronBoard_01", -8.95f, 2.3f, 90);
        p.Place("Decor_WallClock_02", -7.06f, 5.84f, 0, height:1.68f, solid:false);
        p.Pendant("Light_Flush_01", -6.85f, 3.55f, 3.44f, Linen, 4.3f, 4.3f, true);
    }

    static void Dining(Props p)
    {
        p.Room("Banqueting room", 0);
        p.Place("Text_RugLayered_01", 8, -3.25f, 0, size:new Vector3(4.15f, 0, 2.7f), solid:false);
        var table = p.Place("Table_Dining_07", 8, -3.25f, 0, "Dining Table", size:new Vector3(3.1f, 0, 1.12f));
        // Leave the ends free: the squirrel can enter under the table with occupied chairs.
        for (int i = 0; i < 3; ++i)
        {
            float x = -1.03f + i * 1.03f;
            p.Place("Seat_Chair_06", 8 + x, -2.48f, 0);
            p.Place("Seat_Chair_06", 8 + x, -4.02f, 180);
            p.Top(table, "Ware_PlateDinner_02", x, .31f, 0);
            p.Top(table, "Ware_PlateDinner_02", x, -.31f, 0);
            p.Top(table, "Ware_WineGlass_02", x + .2f, .21f, 0);
            p.Top(table, "Ware_WineGlass_02", x - .2f, -.21f, 0);
        }
        p.Top(table, "Decor_Candlestick_01", -.5f, 0, 0);
        p.Top(table, "Decor_Candlestick_01", .5f, 0, 0);
        var side = p.Place("Storage_Sideboard_04", 10.65f, -5.6f, 180, "Dining Sideboard");
        p.Top(side, "Ware_Carafe_01", .43f, 0, 0);
        p.Place("Plant_Palm_01", 5.2f, -5.22f, 46, scale:1.4f);
        p.Place("Util_PetBed_01", 10.8f, -.91f, -16, "Dog Cushion", scale:1.45f, solid:false);
        p.Place("Util_PetBowl_01", 11.45f, -.98f, 17, solid:false);
        p.Pendant("Light_Chandelier_02", 8, -3.25f, 3.44f, Amber, 5.0f, 5.4f, true, 1.35f);
        p.Place("Decor_PictureSet_01", 8.15f, -5.83f, 180, height:1.27f, scale:1.3f, solid:false);
    }

    static void Salon(Props p)
    {
        p.Room("Fireside salon", 0);
        p.Place("Text_RugRect_03", 8.35f, 3.05f, 0, size:new Vector3(3.7f,0,2.55f), solid:false);
        var hearth = p.Place("Fire_Surround_01", 11.38f, 3.16f, 90, "Marble chimneypiece", scale:1.36f);
        p.Top(hearth, "Decor_MantelClock_01", -.14f, 0, 90);
        p.Place("Fire_Grate_01", 10.98f, 3.16f, 90, solid:false);
        p.Place("Fire_Logs_01", 10.99f, 3.19f, 85, height:.09f, solid:false);
        p.Place("Fire_Embers_01", 10.98f, 3.16f, 90, height:.07f, solid:false);
        p.Place("Fire_Flame_02", 10.98f, 3.16f, 90, height:.19f, solid:false);
        p.Light("Hearth glow",10.88f, .43f,3.16f,new Color(1,.47f,.23f),1.45f,3.3f);
        p.Place("Fire_LogBasket_01", 11.18f, 1.81f, 73);
        p.Place("Seat_Sofa_03", 6.75f, 3.08f, -90);
        p.Place("Seat_Armchair_02", 8.8f, 5.05f, 12);
        var table = p.Place("Table_Coffee_03", 8.45f, 3.07f, 90, "Salon Coffee Table");
        p.Top(table, "Decor_Magazine_02", .02f, .29f, 14);
        p.Place("Plant_FiddleLeaf_01", 5.05f, 5.15f, -18, scale:1.3f);
        var side = p.Place("Table_Side_01", 7.66f, 5.06f, 0);
        p.TableLamp(side, "Light_Table_02", 1.0f, 3.75f);
        p.Pendant("Light_Chandelier_04", 8.4f, 3.1f, 3.44f, Amber, 4.2f, 5.1f,true);
    }

    static void Hall(Props p)
    {
        p.Room("Entrance and double-height hall", 0);
        p.Place("Text_RugRunner_01", 0,-4.63f,0, size:new Vector3(5.8f,0,1.39f), solid:false);
        p.Place("Decor_CoatRack_02", -3.37f, -5.36f, 15);
        p.Place("Decor_UmbrellaStand_01", -2.89f, -5.47f, -5);
        var hall = p.Place("Table_Hall_02", 2.65f, -5.48f, 180);
        p.TableLamp(hall, "Light_Table_03", .48f, 2.95f);
        p.Place("Plant_Orchid_01", -3.15f, 5.16f, -20, scale:1.25f);
        p.Pendant("Light_Cluster_02", 0, -4.65f, 3.45f, Amber, 1.55f, 3.65f);
        // The matching fixture is suspended from the upper ceiling by MansionArchitecture.
        var grand = p.Light("Grand chandelier", 0, 5.56f, .45f, Amber, 3.3f, 6.9f);
        grand.type = LightType.Spot;
        grand.spotAngle = 96f;
        grand.innerSpotAngle = 52f;
        grand.transform.localRotation = Quaternion.Euler(90,0,0);
    }

    static void Bedroom(Props p)
    {
        p.Room("Owner’s bedroom", UpperFloor);
        p.Place("Text_RugRect_04", -7.23f,-2.05f,0,size:new Vector3(3.48f,0,2.85f),solid:false);
        p.Place("Bed_King_01", -7.65f,-2.15f,-90,"Bedroom Bed");
        var night = p.Place("Bed_Nightstand_03", -8.48f,-3.48f,-90,"Bedroom Nightstand");
        p.TableLamp(night,"Light_Table_03",2.65f,3.5f);
        var reading = p.Place("Bed_Nightstand_03", -8.48f,-.81f,-90);
        p.Top(reading,"Decor_BookStack_01",0,0,18);
        p.Place("Storage_Drawers_05", -6.1f,-5.5f,180);
        p.Place("Decor_Mirror_03", -6.12f,-5.82f,180,height:1.1f, solid:false);
        // Put the bedroom pool along the approach like the reference house, leaving the landing dim.
        p.Pendant("Light_Chandelier_03",-6.42f,-3.5f,3.44f,new Color(1,.84f,.63f),3.9f,3.9f,true);
    }

    static void DressingRoom(Props p)
    {
        p.Room("Dressing room", UpperFloor);
        p.Place("Bed_Ottoman_01",-7.8f,2.05f,0,"Dressing Ottoman");
        p.Place("Storage_Wardrobe_01",-8.47f,.49f,180);
        var console = p.Place("Table_Console_03",-6.5f,5.48f,0,"Dressing Console");
        p.Top(console,"Decor_Tray_01", .4f,0,-8);
        p.Place("Decor_Mirror_01",-6.48f,5.84f,0,height:1.17f,scale:1.3f,solid:false);
        p.Place("Plant_Fern_01",-8.43f,5.22f,38);
        p.Pendant("Light_Flush_03",-7.2f,3.05f,3.44f,Linen,3.6f,4.5f,true);
    }

    static void Collection(Props p)
    {
        p.Room("Collector’s cabinet",UpperFloor);
        var console = p.Place("Table_Console_04",9.85f,-5.52f,180,"Collection Console");
        p.Top(console,"Decor_Trophy_01", .45f,0,164);
        p.Place("Decor_Picture_03",9.85f,-5.83f,180,height:1.12f,scale:1.45f,solid:false);
        var plinth = p.Place("Table_Occasional_01",6.7f,-2.57f,12, "Collector’s globe stand");
        p.Top(plinth,"Decor_Globe_01",0,0,-18,1.7f);
        var records = p.Place("Storage_Cabinet_03",11.5f,-2.42f,90);
        p.Top(records,"Decor_RecordPlayer_01",0,0,90);
        p.Place("Decor_PictureSet_02",11.83f,-3.8f,90,height:1.35f, solid:false);
        p.Place("Seat_Bench_01",8.66f,-1.42f,12);
        p.Place("Text_RugRound_02",6.72f,-2.55f,0,scale:1.18f,solid:false);
        p.Pendant("Light_Chandelier_01",8.05f,-3.05f,3.44f,Amber,4.25f,4.9f,true);
        p.Pendant("Light_Spot_01",9.9f,-4.35f,3.44f,Amber,2.8f,3.8f,downTo:new Vector3(9.85f,1,-5.52f));
    }

    static void Study(Props p)
    {
        p.Room("Library and study",UpperFloor);
        var desk = p.Place("Office_Desk_05",9.78f,3.1f,0,"Study Desk");
        p.Top(desk,"Office_PaperStack_01",.42f,-.04f,11);
        p.Top(desk,"Office_DeskLamp_02",-.51f,.14f,48);
        p.Light("Desk task light",9.26f,1.15f,3.19f,Amber,.56f,2.85f);
        // Park the owner's chair at the filing station, out of jumping distance of the desk.
        p.Place("Office_ChairExec_01",7.05f,5.16f,34);
        p.Place("Office_Safe_01",5.64f,5.52f,0,"Study Safe");
        p.Place("Util_StepStool_01",8.4f,1.25f,0,"Study Footstool",size:new Vector3(.55f,.36f,.48f));
        for (int i=0;i<3;++i)
        {
            float z=4.2f+(i-1)*1.05f;
            var shelf = p.Place("Storage_Bookcase_02",11.53f,z,90,i==1?"Study Bookcase":"Library shelf");
            p.Shelf(shelf,"Decor_BookRow_01",0,.55f);
            p.Shelf(shelf,"Decor_BookRow_02",.04f,1.03f);
            p.Shelf(shelf,"Office_BinderRow_01",-.06f,1.56f);
        }
        p.Place("Seat_Armchair_04",5.8f,1.05f,-140,"Reading chair");
        var chairSide = p.Place("Table_Nest_01",5.19f,1.92f,-30);
        p.Top(chairSide,"Decor_Book_01",0,0,21);
        p.Pendant("Light_Pendant_05",8.8f,3.45f,3.44f,Amber,4.5f,4.8f,true,initiallyOn:false);
    }

    static void Gallery(Props p)
    {
        p.Room("Gallery landings",UpperFloor);
        p.Place("Text_RugRunner_03",0,4.96f,0,size:new Vector3(4.9f,0,.83f), solid:false);
        p.Place("Text_RugRunner_02",0,-5.25f,0,size:new Vector3(5.1f,0,.68f), solid:false);
        p.Pendant("Light_Chandelier_05",.6f,4.92f,3.44f, Amber,4.8f,5f);
        p.Pendant("Light_Lantern_06",-.55f,-5.2f,3.44f,Amber,3.85f,4.6f);
    }

    // Awake residents occasionally turn on the room's main fixture. Fixed reading
    // lamps and sconces remain as sound-independent wayfinding lights.
    public static void BindRoomLighting(Transform root)
    {
        var zones = root.gameObject.scene.GetRootGameObjects()
            .SelectMany(obj => obj.GetComponentsInChildren<RoomZone>(true)).ToArray();
        var groups = root.GetComponentsInChildren<Light>(true)
            .Where(l => l.name == Switchable)
            .GroupBy(l => zones.FirstOrDefault(r =>
                !r.IsHall && r.Contains(l.transform.position - Vector3.up * 1.1f)))
            .Where(g => g.Key != null).ToArray();
        if (groups.Length == 0) return;
        var component = root.gameObject.AddComponent<RaidRoomFluorescentLights>();
        var so = new SerializedObject(component);
        var lit = AssetDatabase.LoadAssetAtPath<Material>(Pack+"Materials/M_LPI_Emissive.mat");
        var unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Scenes/HouseRaid/Raid_Fluorescent_Off.mat");
        so.FindProperty("fluorescentLitMaterial").objectReferenceValue = lit;
        so.FindProperty("fluorescentUnlitMaterial").objectReferenceValue = unlit;
        var rooms = so.FindProperty("roomFluorescents");
        rooms.arraySize = groups.Length;
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            var entry = rooms.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("room").objectReferenceValue = group.Key;
            var source = group.ToArray();
            var lights = entry.FindPropertyRelative("lights");
            var fixtures = entry.FindPropertyRelative("fixtures");
            lights.arraySize = source.Length;
            fixtures.arraySize = source.Length;
            for (int j = 0; j < lights.arraySize; j++)
            {
                lights.GetArrayElementAtIndex(j).objectReferenceValue = source[j];
                var mesh = source[j].GetComponentInParent<MeshRenderer>();
                fixtures.GetArrayElementAtIndex(j).objectReferenceValue = mesh;
                if (source[j].enabled || mesh == null) continue;
                mesh.sharedMaterials = mesh.sharedMaterials.Select(m => m == lit ? unlit : m).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    const string Switchable = "Resident light";
    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        return t;
    }

    sealed class Props
    {
        readonly Transform root;
        readonly Dictionary<string, string> prefabPaths;
        readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Transform room;
        float floor;

        public Props(Transform root)
        {
            this.root = root;
            prefabPaths = AssetDatabase.FindAssets("t:Prefab", new[] {Pack+"Prefabs"})
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToDictionary(path => System.IO.Path.GetFileNameWithoutExtension(path), StringComparer.Ordinal);
            foreach (var key in new[] {"M_LPI_Main","M_LPI_Glass","M_LPI_Emissive"})
                materials[key] = AssetDatabase.LoadAssetAtPath<Material>(Pack+"Materials/"+key+".mat");
        }

        public void Room(string name,float y)
        {
            room = Group(root,name);
            room.localPosition = Vector3.up*y;
            floor = y;
        }

        public Transform Place(string model,float x,float z,float yaw,string name=null,
            float height=0,float scale=1,Vector3 size=default,bool solid=true)
        {
            if (!models.TryGetValue(model,out var prefab))
            {
                if (!prefabPaths.TryGetValue("SM_LPI_"+model, out string path))
                    throw new InvalidOperationException("Missing DOLLHOUSE prefab: "+model);
                models[model] = prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,room);
            var t=go.transform;
            if (name!=null) go.name=name;
            var mesh=t.GetComponent<MeshFilter>().sharedMesh;
            Vector3 dimensions=mesh.bounds.size;
            t.localRotation=Quaternion.Euler(0,yaw,0);
            t.localScale=new Vector3(size.x>0?size.x/dimensions.x:scale,
                size.y>0?size.y/dimensions.y:scale, size.z>0?size.z/dimensions.z:scale);
            var baseCenter=new Vector3(mesh.bounds.center.x,mesh.bounds.min.y,mesh.bounds.center.z);
            t.localPosition=new Vector3(x,height,z)-t.localRotation*Vector3.Scale(t.localScale,baseCenter);
            var renderer=t.GetComponent<MeshRenderer>();
            var slots=renderer.sharedMaterials;
            for(int i=0;i<slots.Length;++i)
                if(slots[i]!=null && materials.TryGetValue(slots[i].name,out var shared) && shared!=null)
                    slots[i]=shared;
            renderer.sharedMaterials=slots;
            if (!solid)
            {
                foreach (var collider in go.GetComponents<Collider>())
                {
                    collider.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                }
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            return t;
        }

        public void Top(Transform furniture,string model,float dx,float dz,float yaw,float scale=1)
        {
            var box=furniture.GetComponent<Renderer>().bounds;
            // Keep these meshes solid so the loot sampler excludes table settings and books.
            Place(model,box.center.x+dx,box.center.z+dz,yaw,height:box.max.y-floor,scale:scale);
        }

        public void Shelf(Transform furniture,string model,float across,float aboveBase)
        {
            Physics.SyncTransforms();
            var collider=furniture.GetComponent<MeshCollider>();
            var origin=furniture.position+furniture.right*across+Vector3.up*aboveBase;
            if (!collider.Raycast(new Ray(origin,Vector3.down),out var hit,.7f)) return;
            Place(model,hit.point.x,hit.point.z,furniture.eulerAngles.y,height:hit.point.y-floor,solid:false);
        }

        public void TableLamp(Transform table,string model,float power,float range)
        {
            var b=table.GetComponent<Renderer>().bounds;
            var lamp=Place(model,b.center.x,b.center.z,0,height:b.max.y-floor,solid:false);
            var shade=lamp.GetComponent<Renderer>().bounds;
            Light("Reading light",b.center.x,shade.center.y-floor,b.center.z,Amber,power,range);
        }

        public void Pendant(string model,float x,float z,float top,Color color,float power,float range,
            bool switched=false,float scale=1,Vector3? downTo=null,bool initiallyOn=true)
        {
            var fixture=Place(model,x,z,0,height:top,scale:scale,solid:false);
            var renderer=fixture.GetComponent<Renderer>();
            float height=renderer.bounds.size.y;
            fixture.localPosition-=Vector3.up*height;
            PrefabUtility.RecordPrefabInstancePropertyModifications(fixture);
            var lamp=Light(switched?Switchable:"Pool of light",x,top-height+.07f,z,color,power,range);
            lamp.type=LightType.Spot;
            lamp.spotAngle=113f;
            lamp.innerSpotAngle=56f;
            lamp.enabled=initiallyOn;
            var target=downTo??new Vector3(x,0,z);
            lamp.transform.LookAt(room.TransformPoint(target));
            lamp.transform.SetParent(fixture,true);
        }

        public Light Light(string name,float x,float height,float z,Color color,float power,float range)
        {
            var t=Group(room,name);
            t.localPosition=new Vector3(x,height,z);
            var lamp=t.gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.color=color;
            lamp.intensity=power;
            lamp.range=range;
            lamp.shadows=LightShadows.None;
            return lamp;
        }
    }
}
