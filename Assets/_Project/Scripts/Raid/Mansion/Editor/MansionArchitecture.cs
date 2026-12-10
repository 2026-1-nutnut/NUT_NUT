using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

/// <summary>Collector's house shell. All dimensions are floor coordinates in metres.</summary>
public static class MansionArchitecture
{
    const float Storey = 3.6f;
    // The joint belongs inside the 60 mm upper floor, below its recessed inlays.
    const float StoreyJointDepth = .048f;
    const float StairFoot = -2.6f;
    const float StairHead = 3.8f;
    const string Library = "Assets/LowPolyInteriors/Prefabs/";
    const string Timber = "01_Structure/SM_LPI_Struct_";
    const string Stairs = "03_Stairs/SM_LPI_Stair_";
    const string Doors = "02_Openings/SM_LPI_Open_";
    const string MansionArt = "Assets/_Project/Scenes/04_MansionRaid/";
    const string Decor = "14_Decor/SM_LPI_Decor_";
    const string Lights = "13_Lighting/SM_LPI_Light_";
    const string Textiles = "16_Textiles/SM_LPI_Text_";
    const string Parquet = "22_Flooring/SM_LPI_Floor_";
    static readonly Dictionary<string, GameObject> Prefabs = new();
    static readonly Dictionary<string, Material> Palette = new();

    public static void Build(Transform root)
    {
        var shell = Group(root, "Shell");
        var floors = Group(shell, "Floor");
        // The upper platform is genuinely open above both stair flights.
        Deck(floors, "Pantry and service passage", -12, -4, -6, 6, 0, Timber + "FloorLarge_03");
        Deck(floors, "Entrance hall", -4, 4, -6, 6, 0, Timber + "FloorLarge_05");
        Deck(floors, "Dining room", 4, 12, -6, 0, 0, Parquet + "ParquetOak_01");
        Deck(floors, "Fireside salon", 4, 12, 0, 6, 0, Parquet + "BlockDark_02");
        Deck(floors, "West apartments", -9.85f, -4, -6, 6, Storey, Timber + "FloorLarge_04");
        Deck(floors, "Service stair head", -12, -9.85f, StairHead, 6, Storey, Timber + "FloorLarge_04");
        Deck(floors, "Service stair foot ceiling", -12, -9.85f, -6, StairFoot, Storey, Timber + "FloorLarge_04");
        Deck(floors, "East apartments", 4, 12, -6, 6, Storey, Parquet + "ParquetDark_02");
        Deck(floors, "North gallery", -4, 4, StairHead, 6, Storey, Parquet + "MosaicOak_02");
        Deck(floors, "South gallery", -4, 4, -6, -4.5f, Storey, Parquet + "MosaicOak_02");

        for (int i = 0; i < 2; i++)
        {
            float y = i * Storey;
            Transform walls = Group(shell, i == 0 ? "Ground envelope" : "Upper envelope");
            if (i == 0)
            {
                Outside(walls, new Vector3(-12,y,-6), new Vector3(-9.90f,y,-6), 0);
                Outside(walls, new Vector3(-8.10f,y,-6), new Vector3(-.88f,y,-6), 0);
                Outside(walls, new Vector3(.88f,y,-6), new Vector3(12,y,-6), 0);
                Passage(walls, new Vector3(0,y,-6), 1.76f, 0, false);
                foreach (int side in new[] {-1, 1})
                    Box(walls, "Front door jamb", new Vector3(side * .785f,1.25f,-6), new Vector3(.19f,2.50f,.19f));
                Box(walls, "Front door head rail", new Vector3(0,2.575f,-6), new Vector3(1.76f,.15f,.19f));
                OpenPantryWindow(walls);
            }
            else Outside(walls, new Vector3(-12,y,-6), new Vector3(12,y,-6), 0);
            Outside(walls, new Vector3(-12,y,6), new Vector3(12,y,6), 180);
            Outside(walls, new Vector3(-12,y,-6), new Vector3(-12,y,6), 90);
            Outside(walls, new Vector3(12,y,-6), new Vector3(12,y,6), -90);

            foreach (float x in new[] {-4f, 4f})
            {
                float yaw = x < 0 ? 90 : -90;
                if (i == 0)
                {
                    Partition(walls,new Vector3(x,y,-6),new Vector3(x,y,-3.55f),yaw);
                    Passage(walls,new Vector3(x,y,-2.5f),2.1f,yaw,true);
                    Partition(walls,new Vector3(x,y,-1.45f),new Vector3(x,y,2.15f),yaw);
                    Passage(walls,new Vector3(x,y,3.2f),2.1f,yaw,true);
                    Partition(walls,new Vector3(x,y,4.25f),new Vector3(x,y,6),yaw);
                }
                else
                {
                    // The collector displays the east cabinet behind an arched loggia. From the
                    // grand stair its glow and silhouette reveal the reward before the player climbs.
                    if (x > 0)
                    {
                        Partition(walls,new Vector3(x,y,-4.5f),new Vector3(x,y,-3.6f),yaw);
                        Passage(walls,new Vector3(x,y,-2.25f),2.7f,yaw,true);
                        Guard(walls,-3.6f,-.9f,x,90);
                        Partition(walls,new Vector3(x,y,-.9f),new Vector3(x,y,StairHead),yaw);
                    }
                    else Partition(walls,new Vector3(x,y,-4.5f),new Vector3(x,y,StairHead),yaw);
                    Cornice(walls,new Vector3(x,y,-5.25f),1.5f,yaw);
                    Cornice(walls,new Vector3(x,y,4.9f),2.2f,yaw);
                }
            }
            float westDoor = i == 0 ? -7f : -6.8f;
            CrossWall(walls, -9.85f, -4, y, westDoor);
            CrossWall(walls, 4, 12, y, 8);
        }

        var hinged = Group(shell, "Front Door Hinge");
        hinged.localPosition = new Vector3(-.69f,0,-6);
        Vector3 leafCenter = new Vector3(.69f,1.25f,0);
        // DoorLeaf_10 has its handle on local -X. Put it opposite the west hinge.
        // Seat the visual leaf behind both jambs to cover the closed-door seam.
        Model(hinged, Doors + "DoorLeaf_10", leafCenter, new Vector3(1.46f,2.50f,.19f), 180, isStatic:false);
        var leaf = hinged.gameObject.AddComponent<BoxCollider>();
        leaf.center = leafCenter;
        leaf.size = new Vector3(1.38f,2.50f,.10f);

        // The garden ground and gravel path are flush with the house floor. A shallow
        // timber veranda joins the path at the pantry to the working front door.
        var porch = Group(floors, "Garden veranda");
        const float porchHeight = .065f;
        for (int bay = 0; bay < 6; bay++)
            Model(porch, Timber + "FloorLarge_03", new Vector3(-9.45f + 2f * bay,porchHeight * .5f,-6.76f),
                new Vector3(2f,porchHeight,1.52f));
        Box(porch, "Veranda floor", new Vector3(-4.45f,porchHeight * .5f,-6.76f), new Vector3(12f,porchHeight,1.52f));
        Model(porch, Stairs + "Step_01", new Vector3(0,.02f,-7.9f), new Vector3(2.25f,.04f,.76f));
        Box(porch, "Front doorstep", new Vector3(0,.02f,-7.9f), new Vector3(2.25f,.04f,.76f));

        var stair = Group(shell,"Stair");
        Flight(stair, 0, 2.6f, true);
        Flight(stair, -10.9f, 1.7f, false);
        var gallery = Group(shell, "Portrait gallery balustrade");
        Guard(gallery,-4,-1.37f,StairHead,0);
        Guard(gallery,1.37f,4,StairHead,0);
        Guard(gallery,-4,4,-4.5f,0);
        Guard(gallery,StairFoot,StairHead,-9.85f,90);
        Guard(gallery,-11.95f,-9.85f,StairFoot,0);

        var hall = Group(shell, "Great hall joinery");
        DressGreatHall(hall);
        var ceilings = Group(shell, "Ceilings");
        Model(ceilings,Timber+"Ceiling_04",new Vector3(0,2*Storey+.09f,0),new Vector3(24,.18f,12));
        Box(ceilings,"Roof",new Vector3(0,2*Storey+.12f,0),new Vector3(24,.2f,12));
        for (int i=-2;i<=2;i++)
            Model(ceilings,Timber+"Beam_03",new Vector3(i*4.2f,2*Storey-.04f,0),new Vector3(12,.19f,.23f),90);
    }

    static void OpenPantryWindow(Transform walls)
    {
        var window = Group(walls, "Open Pantry Window");
        window.localPosition = new Vector3(-9,0,-6);
        const float width = 1.8f, sill = .48f, head = 2.05f;
        var apron = new Vector3(width,sill - .085f,.19f);
        Model(window, Timber + "Panel_02", Vector3.up * (apron.y / 2), apron);
        Box(window, "Wall below window", Vector3.up * (apron.y / 2), apron);
        Model(window, Doors + "Sill_01", Vector3.up * (sill - .045f), new Vector3(width + .10f,.09f,.52f));
        Box(window, "Window sill", Vector3.up * (sill - .045f), new Vector3(width,.09f,.52f));

        var header = new Vector3(width,Storey - head,.19f);
        Vector3 headerCenter = Vector3.up * (head + header.y * .5f);
        WallFinish(window, "Wall_02", Vector3.zero, width, header.z, 0, head);
        Box(window, "Wall above window", headerCenter, header);
        Model(window, Timber + "Beam_01", Vector3.up * (head + .04f), new Vector3(width,.08f,.235f));
        Cornice(window, Vector3.zero, width, 0);

        foreach (int side in new[] {-1, 1})
        {
            float middle = (sill + head) * .5f;
            Vector3 jamb = new Vector3(side * .863f,middle,0);
            Model(window, Timber + "Column_01", jamb, new Vector3(.074f,head - sill,.20f));
            Box(window, "Casement jamb", jamb, new Vector3(.074f,head - sill,.20f));
            var casement = Group(window, side < 0 ? "Open left casement" : "Open right casement");
            casement.localPosition = new Vector3(side * .83f,middle,-.11f);
            casement.localRotation = Quaternion.Euler(0,-side * 105f,0);
            var sashSize = new Vector3(.823f,head - sill - .025f,.08f);
            var sashCenter = Vector3.right * (-side * sashSize.x * .5f);
            Model(casement, Doors + "Window_01", sashCenter, sashSize);
            Box(casement, "Casement sash", sashCenter, sashSize);
        }

        // Both approaches meet the same sill. Stepped joinery sits on a continuous
        // walkable slope so traversal does not depend on a jump or collider step offset.
        WindowSteps(window, 1, 0f, sill);
        WindowSteps(window, -1, .065f, sill);
    }

    static void WindowSteps(Transform window, int side, float ground, float sill)
    {
        var steps = Group(window, side > 0 ? "Pantry library steps" : "Garden window steps");
        const float run = 1.08f, landing = .26f, width = 1.22f;
        float rise = sill - ground;
        for (int i = 0; i < 4; i++)
        {
            float height = rise * (1f - (i + .5f) / 4f);
            float z = side * (landing + run * (i + .5f) / 4f);
            Model(steps, Stairs + "Step_01", new Vector3(0,ground + height * .5f,z),
                new Vector3(width,height,run / 4f));
        }

        var ramp = Group(steps, "Window stair walk surface");
        ramp.localPosition = new Vector3(0,(sill + ground) * .5f,side * (landing + run * .5f));
        ramp.localRotation = Quaternion.Euler(side * Mathf.Atan2(rise,run) * Mathf.Rad2Deg,0,0);
        var surface = ramp.gameObject.AddComponent<BoxCollider>();
        surface.size = new Vector3(width,.08f,Mathf.Sqrt(run * run + rise * rise));
        surface.center = Vector3.down * .04f;
    }

    static void DressGreatHall(Transform hall)
    {
        var brass = MansionMaterial("Mansion_AntiqueBrass");
        var art = Group(hall, "Collector's picture gallery");
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 3.76f;
            foreach (float z in new[] { -4.3f, 1.35f, 4.55f })
            {
                WallFinish(hall, "Column_03", new Vector3(x, 0, z), .41f, .41f, 0);
                Model(hall, Timber + "Rail_02", new Vector3(x, 3.29f, z), new Vector3(.43f, .045f, .43f),
                    bodyFinish: brass);
            }

            // The DOLLHOUSE wall plates and pictures face local -Z. Anchor the back of
            // each casting against the wall and project the light into the hall.
            float wallYaw = side * 90f;
            Model(hall, Lights + "Sconce_01", new Vector3(side * 3.72f, 2.05f, .72f),
                new Vector3(.40f, .39f, .38f), wallYaw, bodyFinish: brass);
            Model(art, Textiles + "WallBanner_02", new Vector3(side * 3.81f, 5.28f, 2.1f),
                new Vector3(.74f, 1.93f, .09f), wallYaw);
            Model(art, Decor + (side < 0 ? "PictureSet_03" : "PictureSet_05"),
                new Vector3(side * 3.86f, 5.45f, .32f), new Vector3(1.36f, 1.10f, .09f), wallYaw);

            // The upper north window belongs to the central bay. Keep it exposed and
            // use the two flanking panel bays for the large works seen from the stair.
            Model(art, Timber + "Column_04", new Vector3(side * 1.27f, 5.40f, 5.78f),
                new Vector3(.36f, 3.55f, .27f));
            Model(art, Lights + "Sconce_09", new Vector3(side * 2.66f, 6.63f, 5.68f),
                new Vector3(.76f, .31f, .44f), bodyFinish: brass);
        }

        Picture(art, "Mansion_Portrait", new Vector3(-3.85f, 1.96f, -.56f), -90, 1.49f);
        Picture(art, "Mansion_Silver", new Vector3(3.85f, 2.02f, -.56f), 90, 1.48f);
        Picture(art, "Mansion_Estate", new Vector3(-2.66f, 5.36f, 5.81f), 0, 1.95f);
        Picture(art, "Mansion_Heron", new Vector3(2.66f, 5.36f, 5.81f), 0, 1.95f);

        var canopy = Group(hall, "Two-tier candle chandelier");
        canopy.localPosition = new Vector3(0, 0, -.70f);
        Model(canopy, Timber + "Rose_03", new Vector3(0, 7.11f, 0), new Vector3(1.9f, .16f, 1.9f));
        Model(canopy, Timber + "Rose_02", new Vector3(0, 7.055f, 0), new Vector3(1.21f, .12f, 1.21f),
            bodyFinish: brass);
        // The lower crown's canopy meets the terminal of the upper spindle. The two
        // rotated tiers retain the asset's candle, crystal and emissive wick submeshes.
        Model(canopy, Lights + "Chandelier_01", new Vector3(0, 6.41f, 0), new Vector3(1.55f, 1.24f, 1.62f), 23);
        Model(canopy, Lights + "Chandelier_02", new Vector3(0, 4.89f, 0), new Vector3(2.95f, 1.85f, 2.57f));
    }

    static Material MansionMaterial(string name)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MansionArt + name + ".mat");
        if (material == null) throw new InvalidOperationException("Missing mansion material: " + name);
        return material;
    }

    static void Picture(Transform root, string painting, Vector3 center, float yaw, float width)
    {
        var frame = Group(root, painting.Substring("Mansion_".Length));
        frame.localPosition = center;
        frame.localRotation = Quaternion.Euler(0f, yaw, 0f);
        const float frameDepth = .094f;
        Model(frame, Decor + "Picture_06", Vector3.zero, new Vector3(width, width, frameDepth));

        var canvas = Group(frame, "Oil on canvas");
        canvas.localPosition = Vector3.back * (frameDepth * .5f + .003f);
        canvas.localScale = new Vector3(width * .836f, width * .843f, 1f);
        canvas.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = canvas.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = MansionMaterial(painting);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(canvas.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void Deck(Transform root,string name,float left,float right,float south,float north,float y,string asset)
    {
        var area = Group(root,name);
        float width = right-left, depth = north-south;
        // FloorLarge is a two-metre architectural bay. The half-metre flooring variants
        // contain actual inlaid strips; keep those joints fine enough at squirrel eye level.
        float module = asset.StartsWith(Parquet,StringComparison.Ordinal) ? 1f : 2.2f;
        int nx = Mathf.CeilToInt(width/module), nz = Mathf.CeilToInt(depth/module);
        float dx=width/nx,dz=depth/nz;
        for (int x=0; x<nx; x++)
            for (int z=0; z<nz; z++)
                Model(area,asset,new Vector3(left+(x+.5f)*dx,y-.03f,south+(z+.5f)*dz),new Vector3(dx,.06f,dz));
        Box(area,name+" floor",new Vector3((left+right)/2,y-.095f,(south+north)/2),new Vector3(width,.19f,depth));
        if(y>0)
            Model(area,Timber+"Ceiling_02",new Vector3((left+right)/2,y-.125f,(south+north)/2),new Vector3(width,.13f,depth));
    }

    static void CrossWall(Transform root,float left,float right,float y,float door)
    {
        Partition(root,new Vector3(left,y,0),new Vector3(door-.88f,y,0),0);
        Passage(root,new Vector3(door,y,0),1.76f,0,false);
        Partition(root,new Vector3(door+.88f,y,0),new Vector3(right,y,0),0);
    }

    static void Outside(Transform root, Vector3 start, Vector3 end,float yaw)
    {
        float length=Vector3.Distance(start,end);
        int bays=Mathf.Max(1,Mathf.RoundToInt(length/2.75f));
        for(int i=0;i<bays;i++)
        {
            Vector3 foot=Vector3.Lerp(start,end,(i+.5f)/bays);
            // Window wall kits carry their own jambs, sills and glass.
            string asset=i%3==1 ? "Window_04" : "Panel_02";
            WallFinish(root,asset,foot,length/bays,.19f,yaw);
        }
        WallCollision(root,start,end,yaw);
        Dado(root,(start+end)/2,length,yaw,false);
        Cornice(root,(start+end)/2,length,yaw);
    }

    static void Partition(Transform root,Vector3 start,Vector3 end,float yaw)
    {
        float width=Vector3.Distance(start,end);
        int bays=Mathf.Max(1,Mathf.RoundToInt(width/1.9f));
        for(int i=0;i<bays;i++)
            WallFinish(root,"Panel_02",Vector3.Lerp(start,end,(i+.5f)/bays),width/bays,.17f,yaw);
        WallCollision(root,start,end,yaw);
        Dado(root,(start+end)/2,width,yaw,true);
        Cornice(root,(start+end)/2,width,yaw);
    }

    static void WallCollision(Transform root,Vector3 start,Vector3 end,float yaw)
    {
        Box(root,"Wall",(start+end)/2+Vector3.up*(Storey/2),new Vector3(Vector3.Distance(start,end),Storey,.16f),yaw);
    }

    static void WallFinish(Transform root,string asset,Vector3 foot,float width,float depth,float yaw,float sill=0f)
    {
        bool groundFloor = foot.y < Storey;
        float bottom = groundFloor || sill > 0f ? sill : -StoreyJointDepth;
        float top = groundFloor ? Storey - StoreyJointDepth : Storey;
        Model(root, Timber + asset, foot + Vector3.up * ((bottom + top) * .5f),
            new Vector3(width, top - bottom, depth), yaw);
    }

    static void Cornice(Transform root,Vector3 foot,float width,float yaw)
    {
        float top = foot.y < Storey ? Storey - StoreyJointDepth + .01f : Storey;
        Model(root,Timber+"Cove_02",foot+Vector3.up*(top-.09f),new Vector3(width,.18f,.29f),yaw);
    }

    static void Dado(Transform root,Vector3 foot,float width,float yaw,bool bothSides)
    {
        // Small-scale mouldings run to the jamb, never across a doorway. The lower
        // rail stays readable at the animal's camera height even in the dim galleries.
        Vector3 normal=Quaternion.Euler(0,yaw,0)*Vector3.forward;
        for (int side=1; side>=(bothSides?-1:1); side-=2)
        {
            Vector3 face=foot+normal*(side*.095f);
            Model(root,Timber+"Skirting_03",face+Vector3.up*.09f,new Vector3(width,.18f,.09f),yaw);
            Model(root,Timber+"Rail_02",face+Vector3.up*.93f,new Vector3(width,.075f,.065f),yaw);
        }
    }

    static void Passage(Transform root,Vector3 foot,float width,float yaw,bool arch)
    {
        const float lintel=2.65f;
        Model(root,Doors+(arch?"Arch_03":"Frame_02"),foot+Vector3.up*(lintel/2),
            new Vector3(width,lintel,.23f),yaw);
        if (arch) AddArchSpandrel(root, foot, width, lintel, yaw);
        Vector3 center=foot+Vector3.up*((lintel+Storey)/2);
        var header=new Vector3(width,Storey-lintel,.17f);
        WallFinish(root,"Wall_02",foot,width,header.z,yaw,lintel);
        Box(root,"Lintel",center,header,yaw);
        Cornice(root,foot,width,yaw);
    }

    static void AddArchSpandrel(Transform root, Vector3 foot, float width, float height, float yaw)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MansionArt + "Mansion_ArchSpandrel.asset");
        var wall = AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyInteriors/Materials/M_LPI_Main.mat");
        if (!mesh || !wall) throw new InvalidOperationException("Missing mansion arch spandrel mesh or wall material.");

        // The infill follows the outside of the trim and sits just behind the lintel faces.
        var spandrel = Group(root, "Arch spandrel");
        spandrel.localPosition = foot;
        spandrel.localRotation = Quaternion.Euler(0f, yaw, 0f);
        spandrel.localScale = new Vector3(width, height, .166f);
        spandrel.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        spandrel.gameObject.AddComponent<MeshRenderer>().sharedMaterial = wall;
        spandrel.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(spandrel.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void Flight(Transform root,float x,float width,bool formal)
    {
        var flight=Group(root,formal?"Grand stair":"Service stair");
        float run = StairHead-StairFoot;
        float middle=(StairFoot+StairHead)/2;
        string asset=Stairs+"Flight_01";
        float yaw=FlightYaw(asset);
        // The landing variant omits the concealed faces inside the two stringer caps.
        var flightMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MansionArt + "Mansion_StairFlight.asset");
        if (!flightMesh) throw new InvalidOperationException("Missing mansion stair flight mesh.");
        // Two consecutive 15-tread modules give a 12 cm rise, so the smooth collision
        // surface always stays within one short riser of the visible tread.
        foreach(float fraction in new[]{.25f,.75f})
            Model(flight,asset,new Vector3(x,Storey*fraction,StairFoot+fraction*run),
                new Vector3(width,Storey*.5f,run*.5f),yaw,meshOverride:flightMesh);
        if (formal) LayGrandStairRunner(flight);
        // Use one smooth surface under the treads. The NPC and the squirrel can share the ramp
        // regardless of character radius, voxel size or animation step height.
        var ramp=Group(flight,"Stair Walk Surface");
        float angle=-Mathf.Atan2(Storey,run)*Mathf.Rad2Deg;
        ramp.localRotation=Quaternion.Euler(angle,0,0);
        ramp.localPosition=new Vector3(x,Storey/2,middle);
        var collider=ramp.gameObject.AddComponent<BoxCollider>();
        collider.size=new Vector3(width,.16f,Mathf.Sqrt(run*run+Storey*Storey));
        collider.center=Vector3.down*.08f;
        int posts=formal?12:8;
        foreach(int side in new[]{-1,1})
        {
            float railX=x+side*(width/2+.015f);
            for(int i=0;i<=posts;i++)
            {
                float t=(float)i/posts;
                bool terminal=i==0||i==posts;
                float height=terminal?1.05f:.89f, thick=terminal?.20f:.09f;
                Model(flight,Stairs+(terminal?"Newel_01":"Baluster_01"),
                    new Vector3(railX,Storey*t+height/2,StairFoot+t*run),new Vector3(thick,height,thick));
            }
            var rail=Group(flight,"Handrail");
            rail.localPosition=new Vector3(railX,Storey/2+.88f,middle);
            rail.localRotation=Quaternion.Euler(angle,0,0);
            float length=collider.size.z;
            Model(rail,Timber+"Beam_01",Vector3.zero,new Vector3(length,.1f,.12f),90);
            Box(rail,"Handrail",Vector3.down*.38f,new Vector3(.08f,.79f,length));
        }
    }

    // The source carpet is six risers with brass keeper rods. Five drops cover the
    // thirty treads. Shorten only the flat tails where successive pieces meet.
    static void LayGrandStairRunner(Transform flight)
    {
        string key = Stairs + "Runner_01";
        var original = Prefab(key).GetComponent<MeshFilter>().sharedMesh;
        Quaternion rotation = Quaternion.Euler(0f, FlightYaw(key), 0f);
        Bounds b = original.bounds;
        using var reader = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(original);
        var data = reader[0];
        using var vertices = new NativeArray<Vector3>(original.vertexCount, Allocator.Temp);
        using var normals = new NativeArray<Vector3>(original.vertexCount, Allocator.Temp);
        using var uvs = new NativeArray<Vector2>(original.vertexCount, Allocator.Temp);
        using var indices = new NativeArray<int>(data.GetSubMesh(0).indexCount, Allocator.Temp);
        data.GetVertices(vertices);
        data.GetNormals(normals);
        data.GetUVs(0, uvs);
        data.GetIndices(indices, 0);

        const int sections = 5;
        var clothVertices = new Vector3[vertices.Length * sections];
        var clothNormals = new Vector3[clothVertices.Length];
        var clothUV = new Vector2[clothVertices.Length];
        var clothIndices = new int[indices.Length * sections];
        for (int section = 0; section < sections; section++)
        {
            int offset = section * vertices.Length;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 local = rotation * (vertices[i] - b.center);
                // The original cloth is 2.024 m deep with 0.26 m treads and 0.18 m risers.
                float u = ((local.z / b.size.z + .5f) * 2.024f - .446f) / .26f;
                if (section > 0) u = Mathf.Max(u, -.56f);
                if (section < sections - 1) u = Mathf.Min(u, 5.44f);
                float v = (vertices[i].y - b.min.y) / b.size.y * (1.1305f / .18f);
                float along = section * 6 + u;
                float up = section * 6 + v;
                int whole = Mathf.FloorToInt(up);
                float y = Mathf.Lerp(CarpetTreadHeight(whole), CarpetTreadHeight(whole + 1), up - whole);
                const float halfRun = (StairHead - StairFoot) * .5f;
                int module = Mathf.Clamp(Mathf.FloorToInt(along / 15f), 0, 1);
                // The nosings occupy 3.928 m of each source flight. Stand the cloth just
                // proud of the nosing; the landing lip accounts for the extra .055 m of rise.
                float z = StairFoot + halfRun * (module + (along - module * 15f) * .26f / 3.928f);
                clothVertices[offset + i] = new Vector3(local.x / b.size.x * 1.46f, y + .006f, z - .008f);
                Vector3 n = rotation * normals[i];
                clothNormals[offset + i] = new Vector3(n.x * .794f / 1.46f, n.y * 1.53f, n.z * 1.23f).normalized;
                clothUV[offset + i] = uvs[i];
            }
            for (int i = 0; i < indices.Length; i++)
                clothIndices[section * indices.Length + i] = offset + indices[i];
        }

        const string path = MansionArt + "Mansion_StairCarpet.asset";
        var carpet = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = carpet == null;
        if (create) carpet = new Mesh { name = "Oxblood wool runner and brass rods" };
        else carpet.Clear();
        carpet.vertices = clothVertices;
        carpet.normals = clothNormals;
        carpet.uv = clothUV;
        carpet.triangles = clothIndices;
        carpet.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(carpet, path);
        else
        {
            EditorUtility.SetDirty(carpet);
            AssetDatabase.SaveAssetIfDirty(carpet);
        }

        var runner = Group(flight, "Oxblood runner");
        runner.gameObject.AddComponent<MeshFilter>().sharedMesh = carpet;
        runner.gameObject.AddComponent<MeshRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyInteriors/Materials/M_LPI_Main.mat");
        GameObjectUtility.SetStaticEditorFlags(runner.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static float CarpetTreadHeight(int tread)
    {
        if (tread <= 0) return 0f;
        int module = Mathf.Min((tread - 1) / 15, 1);
        return Storey * .5f * (module + (tread - module * 15) * .18f / 2.755f);
    }

    // Mesh orientation includes the FBX axis conversion. Read via MeshUtility in the editor
    // so shipping models do not need Read/Write enabled to orient the upper landing.
    static float FlightYaw(string asset)
    {
        var mesh=Prefab(asset).GetComponent<MeshFilter>().sharedMesh;
        using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
        using var verts=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
        data[0].GetVertices(verts);
        float z=0;
        foreach(var v in verts)
            if(v.y>=mesh.bounds.max.y-.04f) z+=v.z-mesh.bounds.center.z;
        return z>=0?0:180;
    }

    static void Guard(Transform root,float from,float to,float cross,float yaw)
    {
        float length=to-from;
        var guard=Group(root,"Gallery rail");
        guard.localPosition=yaw==0?new Vector3((from+to)/2,Storey,cross):new Vector3(cross,Storey,(from+to)/2);
        guard.localRotation=Quaternion.Euler(0,yaw,0);
        int count=Mathf.CeilToInt(length/1.8f);
        for(int i=0;i<count;i++)
            Model(guard,Stairs+"Handrail_01",new Vector3(-length/2+(i+.5f)*length/count,.50f,0),new Vector3(length/count,1,.16f));
        Box(guard,"Balustrade",new Vector3(0,.5f,0),new Vector3(length,1,.12f));
    }

    static GameObject Prefab(string asset)
    {
        if(Prefabs.TryGetValue(asset,out var cached) && cached!=null) return cached;
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Library+asset+".prefab");
        if(prefab==null) throw new InvalidOperationException("Missing DOLLHOUSE prefab: "+asset);
        return Prefabs[asset]=prefab;
    }

    // These architectural modules are single shared meshes. Referencing the vendor's original
    // mesh and materials avoids hundreds of mesh colliders; gameplay uses the clean shell above.
    static void Model(Transform root,string asset,Vector3 center,Vector3 size,float yaw=0,bool isStatic=true,Material bodyFinish=null,Mesh meshOverride=null)
    {
        var prefab=Prefab(asset);
        Mesh mesh=meshOverride ? meshOverride : prefab.GetComponent<MeshFilter>().sharedMesh;
        var t=Group(root,prefab.name);
        var b=mesh.bounds;
        Vector3 s=new Vector3(size.x/Mathf.Max(.001f,b.size.x),size.y/Mathf.Max(.001f,b.size.y),size.z/Mathf.Max(.001f,b.size.z));
        t.localScale=s;
        t.localRotation=Quaternion.Euler(0,yaw,0);
        t.localPosition=center-t.localRotation*Vector3.Scale(b.center,s);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var slots=prefab.GetComponent<MeshRenderer>().sharedMaterials;
        for(int i=0;i<slots.Length;i++)
        {
            // DOLLHOUSE FBXs embed separate copies of the same palette (one per model).
            // Preserve submesh order while letting all the masonry, joinery and glass batch.
            string matName=slots[i].name;
            if (matName == "M_LPI_Emissive" && asset.StartsWith(Lights, StringComparison.Ordinal))
            {
                slots[i] = MansionMaterial("Mansion_CandleFlame");
                continue;
            }
            if (bodyFinish != null && matName == "M_LPI_Main")
            {
                slots[i] = bodyFinish;
                continue;
            }
            if(!Palette.TryGetValue(matName,out var mat))
            {
                mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyInteriors/Materials/"+matName+".mat");
                Palette[matName]=mat;
            }
            if(mat!=null) slots[i]=mat;
        }
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=slots;
        if(isStatic) GameObjectUtility.SetStaticEditorFlags(t.gameObject,StaticEditorFlags.BatchingStatic);
    }

    static void Box(Transform root,string name,Vector3 center,Vector3 size,float yaw=0)
    {
        var t=Group(root,name);
        t.localPosition=center;
        t.localRotation=Quaternion.Euler(0,yaw,0);
        t.gameObject.AddComponent<BoxCollider>().size=size;
    }

    static Transform Group(Transform root,string name)
    {
        var t=new GameObject(name).transform;
        t.SetParent(root,false);
        return t;
    }
}
