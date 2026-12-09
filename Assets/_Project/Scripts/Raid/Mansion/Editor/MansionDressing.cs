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
        var cabinet = p.Place("Kitchen_Base_12", -6.3f, -5.50f, 180, "Pantry Cabinet");
        p.Place("Kitchen_SinkBase_01", -7.25f, -5.50f, 180, "Kitchen Basin");
        var pantry = p.Place("Storage_Shelving_02", -11, -5.54f, 180, "Pantry Shelf");
        p.Shelf(pantry, "Ware_Canister_02", .25f, .8f);
        p.Shelf(pantry, "Food_HoneyJar_01", -.22f, 1.4f);
        p.Top(cabinet, "Ware_Board_01", .25f, .04f, 9);
        p.Place("Appl_Fridge_02", -5.25f, -5.45f, 180);
        var island = p.Place("Kitchen_Island_02", -6.45f, -1.4f, 4);
        p.Top(island, "Ware_BreadBin_01", -.32f, -.06f, -3);
        p.Top(island, "Food_Baguette_01", .3f, .06f, 52);
        p.Place("Food_PotatoSack_01", -10.43f, -4.92f, 14);
        p.Place("Decor_Basket_01", -10.77f, -5.05f, 8);
        p.Place("Text_RugRunner_02", -7.2f, -4.34f, 0, solid:false);
        // Built-in china above the sink and a separate pastry station against the inner wall.
        p.Place("Kitchen_Wall_03", -7.23f, -5.72f, 180, height:1.54f,
            size:new Vector3(.92f,.91f,.35f), solid:false);
        p.Place("Kitchen_Wall_06", -6.29f, -5.72f, 180, height:1.54f,
            size:new Vector3(.92f,.91f,.35f), solid:false);
        var pastry = p.Place("Storage_Sideboard_02", -5.08f, -.44f, 0, "Pastry service");
        var stand = p.Top(pastry, "Ware_CakeStand_01", -.43f, .02f, 0);
        p.Top(stand, "Food_Cake_01", 0, 0, 13, .76f);
        p.Top(pastry, "Ware_PlateStack_02", .13f, -.04f, 0);
        p.Top(pastry, "Ware_Cafetiere_02", .56f, .02f, 18);
        p.Place("Decor_Picture_02", -5.08f, -.17f, 0, height:1.43f, scale:1.55f, solid:false);
        p.Pendant("Light_Pendant_02", -6.35f, -1.4f, 3.44f, Linen, 13f, 5.8f, true);
        p.Pendant("Light_Flush_02", -9.55f, -4.65f, 3.44f, Amber, 9f, 5.3f);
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
        var ironing = p.Place("Util_IronBoard_01", -8.95f, 2.3f, 90);
        p.Top(ironing, "Util_Iron_02", .18f, 0, 65);
        p.Place("Decor_WallClock_02", -7.06f, 5.84f, 0, height:1.68f, solid:false);
        var silver = p.Place("Storage_Shelving_03", -4.43f, 5.07f, 90, "Silver and linen shelves",
            size:new Vector3(1.17f,1.92f,.42f));
        p.Shelf(silver, "Ware_PlateStack_03", -.23f, 1.14f);
        p.Shelf(silver, "Ware_Jug_03", .26f, 1.14f);
        p.Shelf(silver, "Decor_Basket_03", -.15f, .72f, .49f);
        p.Place("Text_WallWoven_02", -5.69f, 5.82f, 0, height:1.22f, scale:1.1f, solid:false);
        p.Pendant("Light_Flush_01", -6.85f, 3.55f, 3.44f, Linen, 13f, 5.6f, true);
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
        // A standing display of porcelain at the far end reads from beneath the banquet table.
        var server = p.Place("Storage_Sideboard_03", 11.48f, -3.67f, 90, "Wine buffet");
        p.Top(server, "Food_Wine_01", .03f, -.63f, 76);
        p.Top(server, "Food_Wine_02", -.03f, -.43f, 104);
        p.Top(server, "Ware_Champagne_01", -.09f, -.20f, 90);
        p.Top(server, "Plant_Flowers_01", .03f, .45f, 70, 1.35f);
        p.Place("Decor_Mirror_04", 11.79f, -3.67f, 90, height:1.30f,
            size:new Vector3(1.62f,1.34f,.09f), solid:false);
        p.Place("Text_Curtain_05", 11.73f, -1.5f, 90, height:.61f,
            size:new Vector3(2.13f,2.44f,.18f), solid:false);
        p.Place("Storage_Cabinet_05", 5.62f, -.38f, 0, "Banquet china cabinet");
        p.Place("Text_WallBanner_02", 6.57f, -.17f, 0, height:1.34f, scale:1.2f, solid:false);
        p.Place("Util_PetBed_01", 10.8f, -.91f, -16, "Dog Cushion", scale:1.45f, solid:false);
        p.Place("Util_PetBowl_01", 11.45f, -.98f, 17, solid:false);
        p.Pendant("Light_Chandelier_02", 8, -3.25f, 3.44f, Amber, 16f, 6.6f, true, 1.35f);
        p.Place("Decor_PictureSet_01", 10.57f, -5.81f, 180, height:1.27f, scale:1.3f, solid:false);
        var dresser = p.Place("Storage_Sideboard_06", 7.82f, -5.55f, 180, "Porcelain dresser",
            size:new Vector3(2.38f,.99f,.52f));
        p.Top(dresser, "Ware_PlateStack_03", -.74f, .04f, 0, 1.4f);
        p.Top(dresser, "Ware_Jug_04", .72f, .02f, 165, 1.35f);
        p.Place("Decor_WallShelf_02", 7.82f, -5.69f, 180, "Plate rail", height:1.34f,
            size:new Vector3(2.31f,.14f,.21f), solid:false);
        p.DisplayPlate("Ware_PlateDinner_04", new Vector3(7.14f,1.69f,-5.67f), .42f);
        p.DisplayPlate("Ware_PlateDinner_03", new Vector3(7.82f,1.77f,-5.67f), .58f);
        p.DisplayPlate("Ware_PlateDinner_04", new Vector3(8.50f,1.69f,-5.67f), .42f);
    }

    static void Salon(Props p)
    {
        p.Room("Fireside salon", 0);
        p.Place("Text_RugRect_03", 8.35f, 3.05f, 0, size:new Vector3(3.7f,0,2.55f), solid:false);
        var hearth = p.Place("Fire_Surround_01", 11.32f, 3.16f, 90, "Marble chimneypiece", scale:1.36f);
        p.Top(hearth, "Decor_MantelClock_01", .16f, 0, 90);
        p.Place("Fire_Grate_01", 10.92f, 3.16f, 90, height:.096f, solid:false);
        p.Place("Fire_Logs_01", 10.93f, 3.19f, 85, height:.186f, solid:false);
        p.Place("Fire_Embers_01", 10.92f, 3.16f, 90, height:.166f, solid:false);
        p.Place("Fire_Flame_02", 10.92f, 3.16f, 90, height:.286f, solid:false);
        p.Light("Hearth glow",10.82f, .52f,3.16f,new Color(1,.47f,.23f),1.45f,3.3f);
        p.Place("Fire_LogBasket_01", 11.18f, 1.81f, 73);
        p.Place("Seat_Sofa_03", 6.75f, 3.08f, -90);
        p.Place("Seat_Armchair_02", 8.8f, 5.05f, 12);
        var table = p.Place("Table_Coffee_03", 8.45f, 3.07f, 90, "Salon Coffee Table");
        p.Top(table, "Decor_Magazine_02", .02f, .29f, 14);
        p.Place("Plant_FiddleLeaf_01", 5.12f, 4.50f, -18, scale:1.3f);
        var side = p.Place("Table_Side_01", 7.66f, 5.06f, 0);
        p.TableLamp(side, "Light_Table_02", 2.2f, 4.0f);
        // The second seating group faces the hearth without closing the dog's central aisle.
        p.Place("Seat_Armchair_05", 10.15f, 5.15f, 32, "Window armchair");
        var tea = p.Place("Table_Occasional_03", 10.97f, 5.02f, 0, "Tea table",
            size:new Vector3(.60f, .58f, .60f));
        p.Top(tea, "Ware_CupSaucer_01", -.095f, -.025f, -23);
        p.Top(tea, "Ware_Teapot_03", .10f, .04f, 14, .84f);
        p.Place("Text_Curtain_02", 8, 5.75f, 0, height:.52f,
            size:new Vector3(2.68f,2.54f,.17f), solid:false);
        var cabinet = p.Place("Storage_Sideboard_06", 5.85f, 5.32f, 0, "Family photograph console");
        p.Top(cabinet, "Decor_PhotoFrame_03", -.48f, .01f, -12, 1.4f);
        p.Top(cabinet, "Decor_PhotoFrame_01", -.12f, .03f, 7);
        p.Top(cabinet, "Decor_Vase_05", .46f, .02f, -4, 1.15f);
        p.Place("Decor_Picture_05", 5.85f, 5.80f, 0, height:1.55f, scale:1.55f, solid:false);
        p.Place("Decor_Picture_05", 11.80f, 3.16f, 90, "Landscape over the mantel", height:1.90f,
            size:new Vector3(2.22f,.98f,.09f), solid:false);
        foreach (float z in new[] { 1.02f, 5.18f })
        {
            var bookcase = p.Place("Storage_Bookcase_03", 11.61f, z, 90, "Fireside bookcase",
                size:new Vector3(1.03f,2.08f,.39f));
            p.Shelf(bookcase, "Decor_BookRow_03", 0, 1.62f, .80f);
            p.Shelf(bookcase, "Decor_BookRow_02", 0, 1.25f);
        }
        p.Pendant("Light_Chandelier_04", 8.4f, 3.1f, 3.44f, Amber, 13f, 6.2f,true);
    }

    static void Hall(Props p)
    {
        p.Room("Entrance and double-height hall", 0);
        p.Place("Text_RugRunner_01", 0,-4.63f,0, size:new Vector3(5.8f,0,1.39f), solid:false);
        p.Place("Decor_CoatRack_02", -3.37f, -5.36f, 15);
        p.Place("Decor_UmbrellaStand_01", -2.89f, -5.47f, -5);
        var hall = p.Place("Table_Hall_02", 2.65f, -5.48f, 180);
        p.TableLamp(hall, "Light_Table_03", 1.6f, 3.5f);
        p.Place("Plant_Orchid_01", -3.15f, 5.16f, -20, scale:1.25f);
        p.Pendant("Light_Cluster_02", 0, -4.65f, 3.45f, Amber, 8.5f, 5.3f);
        // Two emitters serve the whole fixture. The downlight casts a single
        // shadow map across the steps, while the upper light picks out the cornice.
        var ivory = new Color(1f, .88f, .68f);
        var grand = p.Light("Grand chandelier", 0, 5.15f, -.7f, ivory, 36f, 10.5f);
        grand.type = LightType.Spot;
        grand.spotAngle = 119f;
        grand.innerSpotAngle = 72f;
        grand.shadows = LightShadows.Soft;
        grand.shadowStrength = .60f;
        grand.shadowNormalBias = .20f;
        grand.transform.localRotation = Quaternion.Euler(90,0,0);
        p.Light("Chandelier ceiling glow", 0, 6.51f, -.70f, ivory, 1.45f, 4.1f);
        foreach (int side in new[] { -1, 1 })
            p.Light("Gallery sconce", side * 3.53f, 2.18f, .72f, Amber, 2.4f, 4.3f);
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
        var dresser = p.Place("Storage_Drawers_05", -6.1f,-5.5f,180);
        p.Top(dresser, "Decor_PhotoFrame_02", -.25f, 0, 165);
        p.Top(dresser, "Decor_Vase_06", .25f, .02f, 148);
        p.Place("Decor_Mirror_03", -6.12f,-5.82f,180,height:1.1f, solid:false);
        p.Place("Text_Curtain_03", -8, -5.76f, 180, height:.49f,
            size:new Vector3(2.31f,2.61f,.18f), solid:false);
        p.Place("Seat_Bench_03", -4.49f, -2.51f, 90, "Upholstered bedroom bench",
            size:new Vector3(1.67f,.54f,.53f));
        p.Place("Decor_Picture_10", -4.19f, -2.51f, 90, height:1.36f, scale:2, solid:false);
        p.Place("Plant_FiddleLeaf_02", -4.69f, -.72f, -12, scale:1.1f);
        p.Pendant("Light_Chandelier_03",-6.42f,-3.5f,3.44f,new Color(1,.84f,.63f),11f,5.7f,true);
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
        p.Place("Storage_Wardrobe_05", -4.53f, 1.39f, 90, "Tailored wardrobe",
            size:new Vector3(1.66f,2.31f,.58f));
        p.Place("Storage_Wardrobe_09", -4.53f, 2.9f, 90, "Linen wardrobe",
            size:new Vector3(1.30f,2.31f,.58f));
        p.Place("Text_RugRunner_04", -5.51f, 2.13f, 90, size:new Vector3(2.9f,0,.81f), solid:false);
        p.Place("Decor_Picture_04", -5.34f, .17f, 180, height:1.31f, scale:1.25f, solid:false);
        p.Pendant("Light_Flush_03",-7.2f,3.05f,3.44f,Linen,12f,5.5f,true);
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
        p.Place("Decor_PictureSet_02",11.81f,-4.05f,90,height:1.46f, scale:1.55f, solid:false);
        p.Place("Seat_Bench_01",8.66f,-1.42f,12);
        p.Place("Text_RugRound_02",6.72f,-2.55f,0,scale:1.18f,solid:false);
        // An heirloom miniature and ceramic collection give the upstairs gallery its own silhouette.
        var exhibit = p.Place("Storage_Sideboard_11", 10.54f, -.45f, 0, "Miniature manor exhibit",
            size:new Vector3(2.28f,.9f,.64f));
        p.Top(exhibit, "Kids_DollHouse_01", -.29f, .00f, -7, 1.23f);
        p.Top(exhibit, "Decor_Ornament_07", .69f, -.02f, 5, 1.48f);
        p.Place("Text_WallQuilt_02", 10.55f, -.20f, 0, height:2.02f, scale:1.55f, solid:false);
        p.Place("Text_Curtain_03", 8, -5.76f, 180, height:.54f,
            size:new Vector3(2.12f,2.50f,.16f), solid:false);
        var ceramics = p.Place("Table_Console_02", 5.65f, -5.5f, 180, "Ceramic collection");
        p.Top(ceramics, "Decor_Vase_12", -.31f, 0, 163, 1.3f);
        p.Top(ceramics, "Decor_Vase_04", .18f, -.04f, 150, .92f);
        p.Top(ceramics, "Decor_Ornament_03", .43f, .05f, 178);
        p.Place("Decor_Picture_09", 5.70f, -5.80f, 180, height:1.53f, scale:1.75f, solid:false);
        p.Place("Storage_Cabinet_01", 11.31f, -5.55f, 180, "Glazed collector's case",
            size:new Vector3(1.08f,2.30f,.43f));
        // A freestanding vitrine gives the room a centre. Keep an aisle around all four sides.
        p.Place("Text_RugRunner_04", 8.74f, -3.41f, 90, size:new Vector3(2.57f,0,1.30f), solid:false);
        var display = p.Place("Storage_Sideboard_07", 8.74f, -3.41f, 90, "Carved horse display",
            size:new Vector3(1.54f,.77f,.67f));
        p.Top(display, "Kids_RockingHorse_01", 0, 0, 92, .87f);
        p.Pendant("Light_Chandelier_01",8.05f,-3.05f,3.44f,Amber,15f,6.4f,true);
        p.Pendant("Light_Spot_01",9.9f,-4.35f,3.44f,Amber,6f,4.5f,downTo:new Vector3(9.85f,1,-5.52f));
    }

    static void Study(Props p)
    {
        p.Room("Library and study",UpperFloor);
        var desk = p.Place("Office_Desk_05",9.78f,3.1f,0,"Study Desk");
        p.Top(desk,"Office_PaperStack_01",.42f,-.04f,11);
        p.Top(desk,"Office_DeskLamp_02",-.51f,.14f,48);
        p.Light("Desk task light",9.26f,1.15f,3.19f,Amber,1.65f,3.35f);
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
            p.Shelf(shelf,"Office_BinderRow_01",-.06f,1.56f,.84f);
        }
        p.Place("Seat_Armchair_04",5.8f,1.05f,-140,"Reading chair");
        var chairSide = p.Place("Table_Nest_01",5.19f,1.92f,-30);
        p.Top(chairSide,"Decor_Book_01",0,0,21);
        // The north wall ends the view from the doorway. Leave the desk's south side clear for the stool.
        var archive = p.Place("Office_Bureau_01", 9.78f, 5.55f, 0, "Correspondence bureau");
        p.Top(archive, "Office_PenPot_01", -.27f, -.03f, -12);
        p.Top(archive, "Office_DocumentTray_01", .20f, -.055f, 5, .69f);
        p.Place("Decor_Picture_11", 9.45f, 5.82f, 0, height:1.40f, scale:1.65f, solid:false);
        p.Place("Decor_Picture_02", 10.34f, 5.82f, 0, height:1.65f, scale:1.21f, solid:false);
        p.Place("Decor_Picture_09", 10.34f, 5.82f, 0, height:1.0f, scale:.93f, solid:false);
        p.Place("Text_WallQuilt_01", 11.81f, 1.35f, 90, "Library wall hanging", height:.91f,
            size:new Vector3(1.91f,1.95f,.07f), solid:false);
        p.Place("Text_Curtain_02", 8, 5.76f, 0, height:.62f,
            size:new Vector3(2.02f,2.39f,.16f), solid:false);
        p.Pendant("Light_Pendant_05",8.8f,3.45f,3.44f,Amber,12f,5.9f,true);
    }

    static void Gallery(Props p)
    {
        p.Room("Gallery landings",UpperFloor);
        p.Place("Text_RugRunner_03",0,4.96f,0,size:new Vector3(4.9f,0,.83f), solid:false);
        p.Place("Text_RugRunner_02",0,-5.25f,0,size:new Vector3(5.1f,0,.68f), solid:false);
        p.Pendant("Light_Chandelier_05",.6f,4.92f,3.44f, Amber,11.5f,5.8f);
        p.Pendant("Light_Lantern_06",-.55f,-5.2f,3.44f,Amber,9f,5.6f);
        foreach (float x in new[] { -2.66f, 2.66f })
        {
            var wash = p.Light("Picture light", x, 3.01f, 5.43f, new Color(1f, .91f, .80f), 1.2f, 2.35f);
            wash.type = LightType.Spot;
            wash.spotAngle = 89f;
            wash.innerSpotAngle = 37f;
            wash.transform.LookAt(new Vector3(x, 5.36f, 5.78f));
        }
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

        public Transform Top(Transform furniture,string model,float dx,float dz,float yaw,float scale=1)
        {
            var box=furniture.GetComponent<Renderer>().bounds;
            float x = box.center.x + dx;
            float z = box.center.z + dz;
            // Serving stands and writing bureaus have rims or raised backs above the usable top.
            var origin = new Vector3(x, box.max.y + .04f, z);
            float surfaceY = box.max.y;
            Physics.SyncTransforms();
            if (furniture.TryGetComponent<MeshCollider>(out var support) && support.enabled &&
                support.Raycast(new Ray(origin, Vector3.down), out var hit, box.size.y + .06f))
                surfaceY = hit.point.y;
            // Keep these meshes solid so the loot sampler excludes table settings and books.
            return Place(model,x,z,yaw,height:surfaceY-floor,scale:scale);
        }

        public void Shelf(Transform furniture,string model,float across,float aboveBase,float scale=1)
        {
            Physics.SyncTransforms();
            var collider=furniture.GetComponent<MeshCollider>();
            var origin=furniture.position+furniture.right*across+Vector3.up*aboveBase;
            if (!collider.Raycast(new Ray(origin,Vector3.down),out var hit,.7f)) return;
            Place(model,hit.point.x,hit.point.z,furniture.eulerAngles.y,height:hit.point.y-floor,scale:scale,solid:false);
        }

        public void DisplayPlate(string model, Vector3 position, float diameter)
        {
            var plate = Place(model, position.x, position.z, 0, height:position.y,
                size:new Vector3(diameter, .045f, diameter), solid:false);
            var center = plate.GetComponent<Renderer>().bounds.center;
            plate.RotateAround(center, Vector3.right, 82f);
            plate.position += Vector3.up * (floor + position.y - center.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(plate);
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
