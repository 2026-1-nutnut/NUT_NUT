using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Rounded, softly shaded stylized props for the item workshop.
public static class ItemWorkshopModels_TEMP
{
    private const string Root = "Assets/_Project/Scenes/Sandbox/ItemWorkshop_TEMP";
    private static string itemId;
    private static int meshNumber;
    private static Transform parent;
    private static Material walnut, bark, oat, brass, steel, coral, teal, sage, ink, blush, lilac, ivory;

    public static void Build(Transform model, string id)
    {
        Directory.CreateDirectory(Root + "/Models");
        parent = model;
        itemId = id;
        meshNumber = 0;
        walnut = ColorMaterial("Wood", new Color(0.62f, 0.40f, 0.23f));
        bark = ColorMaterial("Bark", new Color(0.43f, 0.29f, 0.19f));
        oat = ColorMaterial("Cream", new Color(0.89f, 0.78f, 0.59f));
        brass = ColorMaterial("Gold", new Color(0.91f, 0.68f, 0.32f), 0.12f);
        steel = ColorMaterial("Steel", new Color(0.66f, 0.76f, 0.77f), 0.15f);
        coral = ColorMaterial("Coral", new Color(0.89f, 0.48f, 0.40f));
        teal = ColorMaterial("Blue", new Color(0.36f, 0.65f, 0.70f));
        sage = ColorMaterial("Green", new Color(0.54f, 0.70f, 0.47f));
        ink = ColorMaterial("Charcoal", new Color(0.27f, 0.34f, 0.34f));
        blush = ColorMaterial("Blush", new Color(0.96f, 0.71f, 0.58f));
        lilac = ColorMaterial("Lilac", new Color(0.71f, 0.64f, 0.77f));
        ivory = ColorMaterial("Ivory", new Color(0.98f, 0.94f, 0.83f));

        switch (id)
        {
            case "acorn": Acorn(); break;
            case "chestnut": Chestnut(); break;
            case "mixed_nuts": NutBag(); break;
            case "screw": Fastener(true); break;
            case "nail": Fastener(false); break;
            case "cloth": Cloth(); break;
            case "cotton": Cotton(); break;
            case "gold_watch": Watch(); break;
            case "ring": Ring(); break;
            case "picture_frame": PictureFrame(); break;
            case "jukebox": Jukebox(); break;
            case "turntable": Turntable(); break;
            case "mirror_ball": MirrorBall(); break;
            case "jack_in_the_box": JackBox(); break;
            case "game_console": GameConsole(); break;
            case "squeaky_shoes": Shoes(false, false); break;
            case "quiet_shoes": Shoes(false, true); break;
            case "boots_of_swiftness": Shoes(true, false); break;
            case "bag_ordinary": Backpack(0); break;
            case "bag_excellent": Backpack(1); break;
            case "bag_legendary": Backpack(2); break;
        }
    }

    public static Material ColorMaterial(string name, Color color, float metallic = 0f)
    {
        string path = Root + "/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", metallic > 0f ? 0.42f : 0.24f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Backpack(int tier)
    {
        Material fabric = ColorMaterial(tier == 0 ? "Bag Honey Canvas" : tier == 1 ? "Bag Deep Teal" : "Bag Royal Plum",
            tier == 0 ? new Color(0.75f, 0.52f, 0.30f) : tier == 1 ? new Color(0.24f, 0.53f, 0.49f) : new Color(0.46f, 0.32f, 0.57f));
        Material trim = tier == 2 ? brass : bark;
        float top = tier == 1 ? 1.16f : 1.06f;
        RoundedBox("Padded woven body", new Vector3(0, top * 0.5f + 0.06f, 0), new Vector3(0.92f, top, 0.57f), 0.23f, fabric);
        RoundedBox("Leather base reinforcement", new Vector3(0, 0.15f, -0.015f), new Vector3(0.91f, 0.21f, 0.56f), 0.09f, trim);
        for (int side = -1; side <= 1; side += 2)
        {
            Tube("Padded shoulder strap", new List<Vector3> {
                new Vector3(side * 0.23f, top - 0.04f, 0.19f),
                new Vector3(side * 0.29f, top - 0.12f, 0.36f),
                new Vector3(side * 0.31f, 0.73f, 0.49f),
                new Vector3(side * 0.27f, 0.38f, 0.46f),
                new Vector3(side * 0.22f, 0.21f, 0.23f) }, 0.054f, trim);
            if (tier > 0)
            {
                RoundedBox("Gathered side pocket", new Vector3(side * 0.49f, 0.42f, 0), new Vector3(0.20f, 0.38f, 0.39f), 0.095f, fabric);
                Tube("Pocket piping", new List<Vector3> { new Vector3(side * 0.51f, 0.60f, -0.17f), new Vector3(side * 0.57f, 0.62f, 0), new Vector3(side * 0.51f, 0.60f, 0.17f) }, 0.015f, oat);
            }
        }
        Tube("Carry handle", new List<Vector3> { new Vector3(-0.15f, top, 0.12f), new Vector3(-0.14f, top + 0.22f, 0.13f), new Vector3(0, top + 0.27f, 0.13f), new Vector3(0.14f, top + 0.22f, 0.13f), new Vector3(0.15f, top, 0.12f) }, 0.037f, trim);
        if (tier == 1)
        {
            var roll = RoundedBox("Rolled canvas closure", new Vector3(0, 1.19f, -0.02f), new Vector3(0.97f, 0.25f, 0.48f), 0.12f, sage);
            roll.localRotation = Quaternion.Euler(0, 0, -3);
            for (int side = -1; side <= 1; side += 2)
            {
                RoundedBox("Roll closure belt", new Vector3(side * 0.28f, 1.16f, -0.27f), new Vector3(0.09f, 0.32f, 0.04f), 0.017f, bark);
                RoundedBox("Roll buckle", new Vector3(side * 0.28f, 1.08f, -0.301f), new Vector3(0.13f, 0.13f, 0.035f), 0.025f, brass);
            }
        }
        else
        {
            RoundedBox("Soft overhanging flap", new Vector3(0, 0.92f, -0.24f), new Vector3(0.94f, 0.43f, 0.18f), 0.085f, tier == 0 ? oat : fabric);
            Tube("Flap stitched border", new List<Vector3> {new Vector3(-0.39f, 0.96f, -0.34f),new Vector3(-0.35f, 0.77f, -0.34f),new Vector3(0,0.74f,-0.34f),new Vector3(0.35f,0.77f,-0.34f),new Vector3(0.39f,0.96f,-0.34f)}, 0.011f, tier == 2 ? brass : ivory);
        }
        RoundedBox("Rounded front pouch", new Vector3(0, 0.41f, -0.31f), new Vector3(0.66f, 0.39f, 0.19f), 0.092f, tier == 0 ? fabric : tier == 1 ? sage : lilac);
        Tube("Pocket zipper seam", new List<Vector3> {new Vector3(-0.26f,0.53f,-0.409f),new Vector3(0,0.56f,-0.414f),new Vector3(0.26f,0.53f,-0.409f)}, 0.012f, trim);
        Rod("Zipper pull", new Vector3(0.20f, 0.53f, -0.425f), new Vector3(0.20f, 0.43f, -0.44f), 0.018f, brass);
        if (tier == 2)
        {
            Blob("Golden crest setting", new Vector3(0, 0.90f, -0.35f), new Vector3(0.27f, 0.30f, 0.06f), brass);
            var jewel = RoundedBox("Jade crest", new Vector3(0, 0.90f, -0.393f), new Vector3(0.12f, 0.16f, 0.055f), 0.035f, teal);
            jewel.localRotation = Quaternion.Euler(0, 0, 45);
            for (int side = -1; side <= 1; side += 2)
            {
                var leaf = Blob("Embroidered laurel", new Vector3(side * 0.19f, 0.87f, -0.357f), new Vector3(0.075f, 0.19f, 0.025f), brass);
                leaf.localRotation = Quaternion.Euler(0, 0, side * -35);
            }
            RoundedBox("Gold front badge", new Vector3(0, 0.37f, -0.421f), new Vector3(0.23f, 0.07f, 0.012f), 0.015f, brass);
        }
        else
        {
            RoundedBox("Woven maker label", new Vector3(-0.08f, 0.37f, -0.418f), new Vector3(0.21f, 0.13f, 0.015f), 0.02f, ivory);
            var leaf = Blob("Leaf mark", new Vector3(-0.08f, 0.37f, -0.432f), new Vector3(0.048f, 0.073f, 0.012f), sage);
            leaf.localRotation = Quaternion.Euler(0,0,-32);
            if (tier == 0)
            {
                RoundedBox("Central leather fastener", new Vector3(0, 0.76f, -0.36f), new Vector3(0.10f, 0.27f, 0.04f), 0.02f, bark);
                RoundedBox("Brass clasp", new Vector3(0, 0.73f, -0.39f), new Vector3(0.16f, 0.13f, 0.035f), 0.025f, brass);
            }
        }
    }

    private static void Acorn()
    {
        Lathe("Honey brown nut", new[] { new Vector2(0.035f, 0.03f), new Vector2(0.19f, 0.10f), new Vector2(0.34f, 0.28f), new Vector2(0.39f, 0.50f), new Vector2(0.36f, 0.73f), new Vector2(0.29f, 0.81f) }, walnut, 28);
        Lathe("Scalloped acorn cap", new[] { new Vector2(0.34f, 0.67f), new Vector2(0.43f, 0.73f), new Vector2(0.42f, 0.83f), new Vector2(0.31f, 0.94f), new Vector2(0.07f, 0.99f) }, bark, 28);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6;
            Blob("Cap scale", new Vector3(Mathf.Cos(angle) * 0.38f, 0.79f, Mathf.Sin(angle) * 0.38f), new Vector3(0.10f, 0.08f, 0.07f), walnut, 12, 8);
        }
        Rod("Bent stem", new Vector3(0, 0.92f, 0), new Vector3(0.09f, 1.13f, 0.02f), 0.06f, bark);
        Blob("Warm highlight", new Vector3(-0.17f, 0.43f, -0.32f), new Vector3(0.055f, 0.12f, 0.012f), oat);
    }

    private static void Chestnut()
    {
        Lathe("Chestnut shell", new[] { new Vector2(0.22f, 0.04f), new Vector2(0.39f, 0.13f), new Vector2(0.46f, 0.34f), new Vector2(0.38f, 0.61f), new Vector2(0.17f, 0.77f), new Vector2(0.035f, 0.81f) }, walnut, 14);
        Blob("Soft tan base", new Vector3(0, 0.11f, -0.17f), new Vector3(0.65f, 0.22f, 0.58f), oat);
        Blob("Shell sheen", new Vector3(-0.21f, 0.47f, -0.33f), new Vector3(0.075f, 0.13f, 0.015f), oat);
        Rod("Tip crease", new Vector3(0, 0.73f, -0.05f), new Vector3(0.03f, 0.84f, 0), 0.025f, bark);
    }

    private static void NutBag()
    {
        var bag = RoundedBox("Plump cloth pouch", new Vector3(0, 0.46f, 0), new Vector3(0.88f, 0.83f, 0.63f), 0.24f, sage);
        bag.localRotation = Quaternion.Euler(0, -7, -3);
        RoundedBox("Gathered neck", new Vector3(0, 0.87f, 0), new Vector3(0.58f, 0.22f, 0.4f), 0.1f, sage);
        Torus("Drawstring", new Vector3(0, 0.84f, 0), 0.27f, 0.023f, oat, Quaternion.identity);
        Rod("String left", new Vector3(-0.08f, 0.84f, -0.23f), new Vector3(-0.23f, 0.65f, -0.35f), 0.018f, oat);
        Rod("String right", new Vector3(0.08f, 0.84f, -0.23f), new Vector3(0.19f, 0.68f, -0.34f), 0.018f, oat);
        RoundedBox("Stitched label", new Vector3(0, 0.44f, -0.305f), new Vector3(0.49f, 0.37f, 0.035f), 0.04f, ivory);
        Blob("Label nut", new Vector3(0, 0.43f, -0.335f), new Vector3(0.18f, 0.23f, 0.035f), walnut);
        for (int i = 0; i < 5; i++)
            Rod("Sewn stitch", new Vector3(-0.2f + i * 0.1f, 0.57f, -0.33f), new Vector3(-0.18f + i * 0.1f, 0.54f, -0.33f), 0.008f, oat);
    }

    private static void Fastener(bool screw)
    {
        Lathe("Tapered metal shaft", new[] { new Vector2(0.005f, 0.02f), new Vector2(0.075f, 0.18f), new Vector2(0.075f, 0.85f) }, steel, 10);
        Lathe("Beveled head", new[] { new Vector2(0.16f, 0.80f), new Vector2(0.24f, 0.86f), new Vector2(0.24f, 0.93f), new Vector2(0.18f, 0.98f) }, steel, screw ? 6 : 12);
        if (screw)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= 100; i++)
            {
                float phase = i * Mathf.PI * 2 / 16;
                points.Add(new Vector3(Mathf.Cos(phase) * 0.095f, 0.15f + i * 0.006f, Mathf.Sin(phase) * 0.095f));
            }
            Tube("Continuous screw thread", points, 0.023f, steel);
            RoundedBox("Cross slot horizontal", new Vector3(0, 0.981f, 0), new Vector3(0.28f, 0.012f, 0.045f), 0.008f, ink);
            RoundedBox("Cross slot vertical", new Vector3(0, 0.983f, 0), new Vector3(0.045f, 0.012f, 0.28f), 0.008f, ink);
        }
        else
        {
            RoundedBox("Head reflection", new Vector3(-0.07f, 0.982f, 0), new Vector3(0.14f, 0.008f, 0.06f), 0.01f, ivory);
        }
    }

    private static void Cloth()
    {
        for (int i = 0; i < 3; i++)
        {
            var fold = RoundedBox("Soft folded fabric", new Vector3(i * 0.02f, 0.09f + i * 0.105f, 0), new Vector3(1.02f, 0.15f, 0.72f), 0.07f, i == 1 ? sage : teal);
            fold.localRotation = Quaternion.Euler(0, i * 3 - 3, 0);
        }
        RoundedBox("Woven hem", new Vector3(0, 0.40f, -0.26f), new Vector3(0.91f, 0.018f, 0.07f), 0.01f, ivory);
        for (int i = 0; i < 9; i++) Rod("Hem stitch", new Vector3(-0.4f + i * 0.1f, 0.412f, -0.28f), new Vector3(-0.37f + i * 0.1f, 0.412f, -0.24f), 0.006f, oat);
        RoundedBox("Fabric label", new Vector3(0.46f, 0.19f, -0.23f), new Vector3(0.12f, 0.06f, 0.14f), 0.01f, ivory);
    }

    private static void Cotton()
    {
        Blob("Central cotton", new Vector3(0, 0.37f, 0), new Vector3(0.9f, 0.65f, 0.75f), ivory, 24, 16);
        for (int i = 0; i < 5; i++)
        {
            float angle = i * Mathf.PI * 2 / 5;
            Blob("Cloud tuft", new Vector3(Mathf.Cos(angle) * 0.25f, 0.3f + (i % 2) * 0.13f, Mathf.Sin(angle) * 0.21f), new Vector3(0.57f, 0.53f, 0.54f), ivory, 24, 16);
        }
        Blob("Top tuft", new Vector3(0.03f, 0.66f, -0.02f), new Vector3(0.42f, 0.31f, 0.38f), ivory);
    }

    private static void Watch()
    {
        RoundedBox("Leather strap", new Vector3(0, 0.13f, 0), new Vector3(0.42f, 0.2f, 1.3f), 0.09f, coral);
        RoundedBox("Buckle", new Vector3(0, 0.25f, 0.52f), new Vector3(0.45f, 0.06f, 0.21f), 0.04f, brass);
        for (int i = 0; i < 3; i++) Blob("Strap hole", new Vector3(0, 0.235f, -0.4f - i * 0.08f), new Vector3(0.035f, 0.008f, 0.035f), bark);
        Cylinder("Watch case", new Vector3(0, 0.28f, 0), 0.43f, 0.19f, brass, 20);
        Cylinder("Ivory face", new Vector3(0, 0.389f, 0), 0.352f, 0.028f, ivory, 20);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6;
            var mark = RoundedBox("Hour marker", new Vector3(Mathf.Sin(angle) * 0.29f, 0.41f, Mathf.Cos(angle) * 0.29f), new Vector3(0.018f, 0.013f, 0.055f), 0.005f, bark);
            mark.localRotation = Quaternion.Euler(0, angle * Mathf.Rad2Deg, 0);
        }
        Rod("Minute hand", new Vector3(0, 0.43f, 0), new Vector3(-0.17f, 0.43f, 0.16f), 0.014f, bark);
        Rod("Hour hand", new Vector3(0, 0.44f, 0), new Vector3(0.17f, 0.44f, 0.04f), 0.02f, bark);
        Cylinder("Crown", new Vector3(0.46f, 0.3f, 0), 0.06f, 0.11f, brass, 8).localRotation = Quaternion.Euler(0, 0, 90);
    }

    private static void Ring()
    {
        Torus("Continuous gold band", new Vector3(0, 0.43f, 0), 0.32f, 0.075f, brass, Quaternion.Euler(90, 0, 0));
        Cylinder("Gem setting", new Vector3(0, 0.78f, 0), 0.19f, 0.1f, brass, 8);
        var gem = Lathe("Cut mint gemstone", new[] { new Vector2(0.02f, 0), new Vector2(0.21f, 0.13f), new Vector2(0.17f, 0.25f), new Vector2(0.08f, 0.29f) }, teal, 8, false);
        gem.localPosition = new Vector3(0, 0.76f, 0);
        for (int i = -1; i <= 1; i += 2) Rod("Gem claw", new Vector3(i * 0.15f, 0.8f, -0.08f), new Vector3(i * 0.15f, 0.97f, -0.08f), 0.025f, brass);
    }

    private static void PictureFrame()
    {
        RoundedBox("Frame backing", new Vector3(0, 0.69f, 0.06f), new Vector3(1.2f, 1.05f, 0.15f), 0.08f, walnut);
        RoundedBox("Picture mat", new Vector3(0, 0.7f, -0.035f), new Vector3(1.02f, 0.86f, 0.025f), 0.025f, ink);
        RoundedBox("Bottom frame rail", new Vector3(0, 0.19f, -0.08f), new Vector3(1.3f, 0.15f, 0.2f), 0.045f, brass);
        RoundedBox("Top frame rail", new Vector3(0, 1.2f, -0.08f), new Vector3(1.3f, 0.15f, 0.2f), 0.045f, brass);
        for (int side = -1; side <= 1; side += 2)
            RoundedBox("Side frame rail", new Vector3(side * 0.58f, 0.7f, -0.08f), new Vector3(0.15f, 1.08f, 0.2f), 0.045f, brass);
        AddMonaLisaCanvas(parent);
        Rod("Easel foot", new Vector3(0, 0.06f, 0.35f), new Vector3(0, 0.8f, 0.11f), 0.05f, walnut);
    }

    internal static void AddMonaLisaCanvas(Transform model)
    {
        const string texturePath = Root + "/Materials/Mona Lisa.jpg";
        const string materialPath = Root + "/Materials/Mona Lisa Canvas.mat";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null) throw new FileNotFoundException("Missing Mona Lisa artwork.", texturePath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.mainTexture = texture;
        EditorUtility.SetDirty(material);

        var picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
        picture.name = "Mona Lisa canvas";
        picture.transform.SetParent(model, false);
        picture.transform.localPosition = new Vector3(0f, .7f, -.053f);
        const float height = .81f;
        picture.transform.localScale = new Vector3(height * texture.width / texture.height, height, 1f);
        Object.DestroyImmediate(picture.GetComponent<Collider>());
        picture.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void Jukebox()
    {
        RoundedBox("Walnut cabinet", new Vector3(0, 0.67f, 0), new Vector3(1.05f, 1.26f, 0.67f), 0.14f, walnut);
        Blob("Arched cabinet top", new Vector3(0, 1.25f, 0), new Vector3(1.05f, 0.8f, 0.67f), coral, 16, 8);
        RoundedBox("Front cloth", new Vector3(0, 0.65f, -0.36f), new Vector3(0.76f, 0.97f, 0.05f), 0.08f, ink);
        var arch = new List<Vector3>();
        for (int i = 0; i <= 16; i++)
        {
            float angle = i * Mathf.PI / 16;
            arch.Add(new Vector3(Mathf.Cos(angle) * 0.39f, 1.17f + Mathf.Sin(angle) * 0.37f, -0.37f));
        }
        Tube("Cream illuminated arch", arch, 0.065f, ivory);
        for (int side = -1; side <= 1; side += 2) Rod("Arch upright", new Vector3(side * 0.39f, 0.32f, -0.37f), new Vector3(side * 0.39f, 1.17f, -0.37f), 0.065f, ivory);
        RoundedBox("Selection window", new Vector3(0, 1.05f, -0.40f), new Vector3(0.59f, 0.29f, 0.035f), 0.025f, teal);
        for (int i = 0; i < 4; i++) RoundedBox("Song card", new Vector3(-0.21f + i * 0.14f, 1.05f, -0.426f), new Vector3(0.08f, 0.19f, 0.015f), 0.01f, ivory);
        for (int i = 0; i < 6; i++) Rod("Speaker slat", new Vector3(-0.26f, 0.35f + i * 0.08f, -0.405f), new Vector3(0.26f, 0.35f + i * 0.08f, -0.405f), 0.018f, brass);
        Cylinder("Coin knob", new Vector3(0, 0.84f, -0.43f), 0.055f, 0.05f, brass, 10).localRotation = Quaternion.Euler(90, 0, 0);
    }

    private static void Turntable()
    {
        RoundedBox("Wood plinth", new Vector3(0, 0.22f, 0), new Vector3(1.3f, 0.36f, 0.92f), 0.1f, walnut);
        RoundedBox("Cream deck", new Vector3(0, 0.405f, 0), new Vector3(1.18f, 0.07f, 0.82f), 0.045f, oat);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2) Cylinder("Rubber foot", new Vector3(x * 0.46f, 0.04f, z * 0.29f), 0.08f, 0.08f, ink, 8);
        Cylinder("Turntable platter", new Vector3(-0.17f, 0.46f, 0), 0.4f, 0.04f, steel, 24);
        Cylinder("Vinyl record", new Vector3(-0.17f, 0.486f, 0), 0.36f, 0.018f, ink, 24);
        for (int i = 0; i < 3; i++) Torus("Record groove", new Vector3(-0.17f, 0.498f, 0), 0.21f + i * 0.05f, 0.004f, steel, Quaternion.identity);
        Cylinder("Paper record label", new Vector3(-0.17f, 0.51f, 0), 0.11f, 0.012f, coral, 16);
        AddTurntableLabelMarks(parent);
        Cylinder("Spindle", new Vector3(-0.17f, 0.53f, 0), 0.025f, 0.045f, steel, 8);
        Cylinder("Arm pivot", new Vector3(0.43f, 0.49f, 0.25f), 0.09f, 0.12f, brass, 10);
        Rod("Tone arm", new Vector3(0.43f, 0.56f, 0.25f), new Vector3(0.31f, 0.56f, -0.2f), 0.025f, steel);
        Rod("Bent tone arm", new Vector3(0.31f, 0.56f, -0.2f), new Vector3(0.15f, 0.56f, -0.24f), 0.025f, steel);
        RoundedBox("Pickup cartridge", new Vector3(0.12f, 0.53f, -0.24f), new Vector3(0.13f, 0.07f, 0.09f), 0.02f, coral);
        Cylinder("Speed selector", new Vector3(0.47f, 0.46f, -0.28f), 0.045f, 0.045f, brass, 8);
    }

    internal static void AddTurntableLabelMarks(Transform model)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Ivory.mat");
        for (int i = 0; i < 2; i++)
        {
            var mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mark.name = "Record label print";
            mark.transform.SetParent(model, false);
            mark.transform.localPosition = new Vector3(-.17f, .518f, .043f + i * .021f);
            mark.transform.localScale = new Vector3(i == 0 ? .078f : .05f, .002f, .01f);
            Object.DestroyImmediate(mark.GetComponent<Collider>());
            mark.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    private static void MirrorBall()
    {
        Cylinder("Weighted stand", new Vector3(0, 0.07f, 0), 0.31f, 0.13f, ink, 16);
        Cylinder("Stand trim", new Vector3(0, 0.13f, 0), 0.25f, 0.045f, brass, 16);
        Rod("Stand pole", new Vector3(0, 0.15f, 0), new Vector3(0, 0.65f, 0), 0.035f, brass);
        Blob("Mirror ball core", new Vector3(0, 1, 0), Vector3.one * 0.83f, steel, 28, 18);
        for (int row = 1; row < 8; row++)
        {
            float latitude = row * Mathf.PI / 8;
            for (int col = 0; col < 14; col++)
            {
                float longitude = col * Mathf.PI * 2 / 14;
                var normal = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude) * Mathf.Sin(longitude));
                var tile = SurfaceTile("Mirror tile", new Vector3(0, 1, 0) + normal * 0.42f,
                    0.15f * Mathf.Sin(latitude), 0.12f,
                    (col + row) % 5 == 0 ? teal : (col + row) % 7 == 0 ? blush : ivory);
                tile.localRotation = Quaternion.LookRotation(normal, Vector3.up);
            }
        }
    }

    private static void JackBox()
    {
        RoundedBox("Toy box", new Vector3(0, 0.35f, 0), new Vector3(0.84f, 0.65f, 0.74f), 0.08f, coral);
        RoundedBox("Box inset", new Vector3(0, 0.38f, -0.385f), new Vector3(0.65f, 0.43f, 0.025f), 0.04f, oat);
        var lid = RoundedBox("Open lid", new Vector3(0, 0.97f, 0.33f), new Vector3(0.89f, 0.68f, 0.12f), 0.06f, teal);
        lid.localRotation = Quaternion.Euler(-12, 0, 0);
        var spring = new List<Vector3>();
        for (int i = 0; i <= 60; i++)
        {
            float angle = i * Mathf.PI / 8;
            spring.Add(new Vector3(Mathf.Cos(angle) * 0.13f, 0.65f + i * 0.006f, Mathf.Sin(angle) * 0.13f));
        }
        Tube("Bouncy spring", spring, 0.022f, brass);
        Blob("Wooden toy face", new Vector3(0, 1.12f, -0.03f), new Vector3(0.43f, 0.4f, 0.39f), ivory);
        for (int side = -1; side <= 1; side += 2)
        {
            Blob("Toy eye", new Vector3(side * 0.08f, 1.15f, -0.215f), new Vector3(0.035f, 0.05f, 0.025f), ink);
            Blob("Rosy cheek", new Vector3(side * 0.13f, 1.07f, -0.20f), new Vector3(0.08f, 0.045f, 0.025f), blush);
        }
        Blob("Round nose", new Vector3(0, 1.1f, -0.245f), new Vector3(0.09f, 0.08f, 0.07f), coral);
        var hat = Lathe("Party hat", new[] { new Vector2(0.23f, 0), new Vector2(0.04f, 0.3f) }, lilac, 10);
        hat.localPosition = new Vector3(0, 1.28f, -0.03f);
        Blob("Hat pompom", new Vector3(0, 1.59f, -0.03f), Vector3.one * 0.1f, oat);
        Rod("Crank shaft", new Vector3(0.42f, 0.4f, 0), new Vector3(0.59f, 0.4f, 0), 0.025f, brass);
        Rod("Crank bend", new Vector3(0.59f, 0.4f, 0), new Vector3(0.59f, 0.55f, 0), 0.025f, brass);
        Blob("Crank handle", new Vector3(0.59f, 0.56f, 0), new Vector3(0.09f, 0.1f, 0.13f), walnut);
    }

    private static void GameConsole()
    {
        var console = new GameObject("Handheld assembly").transform;
        console.SetParent(parent, false);
        console.localRotation = Quaternion.Euler(-15, -8, 0);
        var originalParent = parent;
        parent = console;
        RoundedBox("Rounded handheld shell", new Vector3(0, 0.46f, 0), new Vector3(1.22f, 0.73f, 0.23f), 0.13f, ivory);
        RoundedBox("Screen surround", new Vector3(0, 0.5f, -0.13f), new Vector3(0.70f, 0.51f, 0.035f), 0.06f, ink);
        RoundedBox("Mint screen", new Vector3(0, 0.5f, -0.155f), new Vector3(0.58f, 0.39f, 0.015f), 0.035f, sage);
        Blob("Screen sun", new Vector3(0.14f, 0.6f, -0.17f), new Vector3(0.09f, 0.09f, 0.012f), ivory);
        RoundedBox("Screen hill", new Vector3(-0.06f, 0.38f, -0.171f), new Vector3(0.4f, 0.06f, 0.012f), 0.025f, oat);
        RoundedBox("D pad vertical", new Vector3(-0.47f, 0.47f, -0.14f), new Vector3(0.06f, 0.22f, 0.04f), 0.015f, ink);
        RoundedBox("D pad horizontal", new Vector3(-0.47f, 0.47f, -0.141f), new Vector3(0.21f, 0.065f, 0.04f), 0.015f, ink);
        for (int side = -1; side <= 1; side += 2)
            Blob("Action button", new Vector3(0.46f + side * 0.055f, 0.48f + side * 0.06f, -0.15f), new Vector3(0.10f, 0.10f, 0.05f), side == 1 ? coral : teal);
        for (int i = 0; i < 3; i++) RoundedBox("Speaker slot", new Vector3(0.37f + i * 0.055f, 0.24f, -0.14f), new Vector3(0.018f, 0.06f, 0.012f), 0.005f, oat);
        parent = originalParent;
    }

    private static void Shoes(bool boots, bool quiet)
    {
        Material upper = boots ? teal : quiet ? sage : coral;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.27f;
            var shoe = new GameObject(side < 0 ? "Left shoe" : "Right shoe").transform;
            shoe.SetParent(parent, false);
            shoe.localPosition = new Vector3(x, 0, 0);
            shoe.localRotation = Quaternion.Euler(0, side * -6, 0);
            var originalParent = parent;
            parent = shoe;
            RoundedBox("Cushioned sole", new Vector3(0, 0.09f, -0.09f), new Vector3(0.45f, 0.18f, 0.89f), 0.09f, ivory);
            RoundedBox("Outsole edge", new Vector3(0, 0.035f, -0.09f), new Vector3(0.45f, 0.055f, 0.88f), 0.025f, oat);
            Blob("Rounded toe", new Vector3(0, 0.24f, -0.25f), new Vector3(0.43f, 0.35f, 0.61f), upper, 12, 7);
            RoundedBox("Heel quarter", new Vector3(0, boots ? 0.49f : 0.29f, 0.15f), new Vector3(0.40f, boots ? 0.78f : 0.36f, 0.40f), 0.08f, upper);
            RoundedBox("Tongue", new Vector3(0, 0.39f, -0.06f), new Vector3(0.23f, 0.06f, 0.37f), 0.025f, boots ? oat : upper);
            for (int lace = 0; lace < 3; lace++)
            {
                float z = -0.23f + lace * 0.11f;
                Rod("Crossed lace", new Vector3(-0.12f, 0.4f, z), new Vector3(0.12f, 0.4f, z + 0.05f), 0.013f, ivory);
                Rod("Crossed lace", new Vector3(0.12f, 0.402f, z), new Vector3(-0.12f, 0.402f, z + 0.05f), 0.013f, ivory);
            }
            RoundedBox("Collar opening", new Vector3(0, boots ? 0.90f : 0.495f, 0.15f), new Vector3(0.28f, 0.018f, 0.27f), 0.05f, ink);
            RoundedBox("Padded collar", new Vector3(0, boots ? 0.84f : 0.44f, 0.15f), new Vector3(0.42f, 0.09f, 0.42f), 0.04f, boots ? oat : upper);
            if (boots)
            {
                RoundedBox("Boot strap", new Vector3(0, 0.58f, -0.065f), new Vector3(0.42f, 0.09f, 0.035f), 0.018f, walnut);
                RoundedBox("Brass buckle", new Vector3(0.13f, 0.58f, -0.09f), new Vector3(0.10f, 0.12f, 0.025f), 0.02f, brass);
                Rod("Heel tab", new Vector3(0, 0.85f, 0.34f), new Vector3(0, 1.01f, 0.32f), 0.025f, walnut);
            }
            else if (quiet)
            {
                Blob("Leaf badge", new Vector3(0.22f, 0.30f, 0.1f), new Vector3(0.025f, 0.13f, 0.23f), ivory);
            }
            else
            {
                Blob("Squeaker button", new Vector3(0, 0.39f, -0.40f), new Vector3(0.17f, 0.12f, 0.17f), brass);
                Blob("Squeaker hole", new Vector3(0, 0.45f, -0.40f), new Vector3(0.06f, 0.01f, 0.06f), bark);
            }
            parent = originalParent;
        }
    }

    private static Transform Blob(string name, Vector3 position, Vector3 scale, Material material, int sides = 24, int rings = 16)
    {
        sides = Mathf.Max(16, sides);
        rings = Mathf.Max(10, rings);
        var profile = new Vector2[rings + 1];
        for (int i = 0; i <= rings; i++)
        {
            float angle = i * Mathf.PI / rings;
            profile[i] = new Vector2(Mathf.Max(0.001f, Mathf.Sin(angle) * 0.5f), -Mathf.Cos(angle) * 0.5f);
        }
        var part = Lathe(name, profile, material, sides, true, false);
        part.localPosition = position;
        part.localScale = scale;
        return part;
    }

    private static Transform SurfaceTile(string name, Vector3 position, float width, float height, Material material)
    {
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        var vertices = new List<Vector3>
        {
            new Vector3(-halfWidth, -halfHeight, 0),
            new Vector3(halfWidth, -halfHeight, 0),
            new Vector3(halfWidth, halfHeight, 0),
            new Vector3(-halfWidth, halfHeight, 0)
        };
        var part = MeshPart(name, vertices, new List<int> { 0, 1, 2, 0, 2, 3 }, material);
        part.localPosition = position;
        return part;
    }

    private static Transform Cylinder(string name, Vector3 position, float radius, float height, Material material, int sides)
    {
        var part = Lathe(name, new[] { new Vector2(radius * 0.87f, -height * 0.5f), new Vector2(radius, -height * 0.3f), new Vector2(radius, height * 0.3f), new Vector2(radius * 0.87f, height * 0.5f) }, material, sides);
        part.localPosition = position;
        return part;
    }

    private static Transform Rod(string name, Vector3 from, Vector3 to, float radius, Material material)
    {
        var rod = Cylinder(name, (from + to) * 0.5f, radius, Vector3.Distance(from, to), material, 8);
        rod.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
        return rod;
    }

    private static Transform Lathe(string name, Vector2[] profile, Material material, int sides = 24, bool smooth = true, bool refineProfile = true)
    {
        if (smooth)
        {
            sides = Mathf.Max(16, sides);
            if (refineProfile) profile = RoundedProfile(profile);
        }
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int row = 0; row < profile.Length; row++)
            for (int col = 0; col < sides; col++)
            {
                float angle = col * Mathf.PI * 2 / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * profile[row].x, profile[row].y, Mathf.Sin(angle) * profile[row].x));
            }
        JoinRings(triangles, profile.Length, sides);
        Cap(triangles, vertices, 0, sides, true);
        Cap(triangles, vertices, (profile.Length - 1) * sides, sides, false);
        return MeshPart(name, vertices, triangles, material, null, !smooth);
    }

    private static Vector2[] RoundedProfile(Vector2[] source)
    {
        var result = new List<Vector2>();
        const int subdivisions = 3;
        for (int segment = 0; segment < source.Length - 1; segment++)
        {
            Vector2 before = source[Mathf.Max(0, segment - 1)];
            Vector2 start = source[segment];
            Vector2 end = source[segment + 1];
            Vector2 after = source[Mathf.Min(source.Length - 1, segment + 2)];
            for (int sample = 0; sample < subdivisions; sample++)
            {
                float t = (float)sample / subdivisions;
                float radius = 0.5f * (2f * start.x + (-before.x + end.x) * t +
                    (2f * before.x - 5f * start.x + 4f * end.x - after.x) * t * t +
                    (-before.x + 3f * start.x - 3f * end.x + after.x) * t * t * t);
                radius = Mathf.Clamp(radius, 0.001f, Mathf.Max(start.x, end.x) * 1.02f);
                result.Add(new Vector2(radius, Mathf.Lerp(start.y, end.y, t)));
            }
        }
        result.Add(source[source.Length - 1]);
        return result.ToArray();
    }

    private static Transform RoundedBox(string name, Vector3 position, Vector3 size, float bevel, Material material)
    {
        bevel = Mathf.Clamp(bevel, 0.001f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.49f);
        Vector3 half = size * 0.5f;
        Vector3 core = half - Vector3.one * bevel;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        var directions = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var face in directions)
        {
            Vector3 horizontal = Mathf.Abs(face.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 vertical = Vector3.Cross(face, horizontal);
            float faceExtent = Mathf.Abs(Vector3.Dot(face, half));
            float width = Mathf.Abs(Vector3.Dot(horizontal, half));
            float height = Mathf.Abs(Vector3.Dot(vertical, half));
            float[] columns = RoundedCoordinates(width, bevel);
            float[] rows = RoundedCoordinates(height, bevel);
            int first = vertices.Count;
            for (int row = 0; row < rows.Length; row++)
                for (int column = 0; column < columns.Length; column++)
                {
                    Vector3 point = face * faceExtent + horizontal * columns[column] + vertical * rows[row];
                    Vector3 nearest = new Vector3(Mathf.Clamp(point.x, -core.x, core.x),
                        Mathf.Clamp(point.y, -core.y, core.y), Mathf.Clamp(point.z, -core.z, core.z));
                    Vector3 normal = (point - nearest).normalized;
                    vertices.Add(nearest + normal * bevel);
                    normals.Add(normal);
                }
            for (int row = 0; row < rows.Length - 1; row++)
                for (int column = 0; column < columns.Length - 1; column++)
                {
                    int a = first + row * columns.Length + column;
                    int b = a + 1;
                    int c = a + columns.Length;
                    int d = c + 1;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
        }
        var part = MeshPart(name, vertices, triangles, material, normals);
        part.localPosition = position;
        return part;
    }

    private static float[] RoundedCoordinates(float halfExtent, float radius)
        => new[] { -halfExtent, -halfExtent + radius * 0.5f, -halfExtent + radius,
            halfExtent - radius, halfExtent - radius * 0.5f, halfExtent };

    private static Transform Torus(string name, Vector3 position, float radius, float tubeRadius, Material material, Quaternion rotation)
    {
        var points = new List<Vector3>();
        for (int i = 0; i <= 48; i++)
        {
            float angle = i * Mathf.PI * 2 / 48;
            points.Add(new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
        }
        var part = Tube(name, points, tubeRadius, material);
        part.localPosition = position;
        part.localRotation = rotation;
        return part;
    }

    private static Transform Tube(string name, List<Vector3> path, float radius, Material material)
    {
        const int sides = 10;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        bool closed = (path[0] - path[path.Count - 1]).sqrMagnitude < 0.000001f;
        for (int row = 0; row < path.Count; row++)
        {
            var tangent = path[Mathf.Min(row + 1, path.Count - 1)] - path[Mathf.Max(row - 1, 0)];
            if (closed && (row == 0 || row == path.Count - 1)) tangent = path[1] - path[path.Count - 2];
            var frame = Quaternion.FromToRotation(Vector3.up, tangent.normalized);
            for (int col = 0; col < sides; col++)
            {
                float angle = col * Mathf.PI * 2 / sides;
                vertices.Add(path[row] + frame * new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
            }
        }
        JoinRings(triangles, path.Count, sides);
        if (!closed)
        {
            Cap(triangles, vertices, 0, sides, true);
            Cap(triangles, vertices, (path.Count - 1) * sides, sides, false);
        }
        return MeshPart(name, vertices, triangles, material);
    }

    private static void JoinRings(List<int> triangles, int rows, int sides)
    {
        for (int row = 0; row < rows - 1; row++)
            for (int col = 0; col < sides; col++)
            {
                int next = (col + 1) % sides;
                int a = row * sides + col;
                int b = row * sides + next;
                int c = (row + 1) * sides + col;
                int d = (row + 1) * sides + next;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }
    }

    private static void Cap(List<int> triangles, List<Vector3> vertices, int start, int count, bool bottom)
    {
        Vector3 center = Vector3.zero;
        for (int i = 0; i < count; i++) center += vertices[start + i];
        // Duplicate the rim to retain a flat end face beside the curved side wall.
        int capStart = vertices.Count;
        for (int i = 0; i < count; i++) vertices.Add(vertices[start + i]);
        int middle = vertices.Count;
        vertices.Add(center / count);
        for (int i = 0; i < count; i++)
        {
            int current = capStart + i;
            int next = capStart + (i + 1) % count;
            triangles.AddRange(bottom ? new[] { middle, current, next } : new[] { middle, next, current });
        }
    }

    private static Transform MeshPart(string name, List<Vector3> sharedVertices, List<int> indices, Material material,
        List<Vector3> normals = null, bool flatShading = false)
    {
        var mesh = new Mesh { name = name };
        if (flatShading)
        {
            var vertices = new Vector3[indices.Count];
            var triangles = new int[indices.Count];
            for (int i = 0; i < indices.Count; i++)
            {
                vertices[i] = sharedVertices[indices[i]];
                triangles[i] = i;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
        }
        else
        {
            mesh.SetVertices(sharedVertices);
            mesh.SetTriangles(indices, 0);
        }
        if (normals != null) mesh.SetNormals(normals);
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Root + "/Models/" + itemId + "_" + (meshNumber++).ToString("D3") + ".asset";
        var persistent = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (persistent == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            persistent = mesh;
        }
        else
        {
            // Mesh setters refresh native vertex buffers as well as the saved asset.
            persistent.Clear();
            persistent.name = mesh.name;
            persistent.SetVertices(mesh.vertices);
            persistent.SetTriangles(mesh.triangles, 0);
            persistent.SetNormals(mesh.normals);
            persistent.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(persistent);
        }
        persistent.UploadMeshData(false);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = persistent;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }
}
