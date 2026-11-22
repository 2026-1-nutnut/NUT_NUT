using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Artwork-space coordinates keep the cutscene registered with the title image
// when its aspect ratio fitter crops the edges of the viewport.
internal sealed class TitleCinematicView
{
    private const float ArtworkAspect = 1672f / 941f;
    private const float RunStart = .22f;
    private const float ReachStart = 1.88f;
    private const float DoorStart = 2.14f;
    private const float DipStart = 2.57f;
    private const float Duration = 3.09f;
    private const float HingeX = .687f;
    private const float SillY = .4f;
    private static readonly Rect ApproximateActorBounds = new Rect(.630f, .057f, .355f, .554f);
    private static readonly Vector2 ActorPivot = new Vector2(.37f, 0f);

    private static readonly Vector2[] DoorOutline =
    {
        new Vector2(.588f, .394f), new Vector2(.687f, .399f), new Vector2(.687f, .705f),
        new Vector2(.686f, .746f), new Vector2(.681f, .771f), new Vector2(.671f, .789f),
        new Vector2(.658f, .798f), new Vector2(.644f, .798f), new Vector2(.628f, .787f),
        new Vector2(.614f, .768f), new Vector2(.602f, .743f), new Vector2(.593f, .718f),
        new Vector2(.588f, .692f)
    };

    private readonly RectTransform artwork;
    private readonly Sprite still;
    private RectTransform layers;
    private CanvasGroup blend;
    private TitleCinematicGraphic actor;
    private TitleCinematicGraphic shadow;
    private TitleCinematicGraphic doorway;
    private TitleCinematicGraphic door;
    private ArtRegion idleActor;
    private ArtRegion[] runFrames;
    private Rect actorBounds;
    private float elapsed;
    private float doorAngle;
    private float runnerMotion;
    private float runnerPhase;
    private float reachAmount;
    private int displayedPose = -2;

    internal TitleCinematicView(RectTransform parent, Sprite titleArtwork)
    {
        artwork = parent;
        still = titleArtwork;
    }

    internal IEnumerator Play(Action<float> setBlackOpacity)
    {
        BuildLayers();
        if (layers != null) layers.gameObject.SetActive(true);

        double started = Time.unscaledTimeAsDouble;
        do
        {
            elapsed = Mathf.Min(Duration, (float)(Time.unscaledTimeAsDouble - started));
            UpdatePose();
            setBlackOpacity?.Invoke(Ease(DipStart, Duration, elapsed));
            if (elapsed < Duration) yield return null;
        } while (elapsed < Duration);
    }

    internal void Reset()
    {
        if (layers != null) layers.gameObject.SetActive(false);
    }

    private void BuildLayers()
    {
        if (artwork == null || layers != null) return;

        layers = MakeRect("Title Cinematic", artwork);
        Stretch(layers);
        blend = layers.gameObject.AddComponent<CanvasGroup>();
        blend.blocksRaycasts = false;
        blend.interactable = false;

        var plate = Resources.Load<Sprite>("NutNutTitleCinematicPlate");
        var squirrel = Resources.Load<Sprite>("NutNutTitleCinematicSquirrel");
        if (plate != null && squirrel != null)
        {
            actorBounds = ApproximateActorBounds;
            idleActor = CreateActorRegion(squirrel, ref actorBounds);
        }
        if (idleActor.Texture != null)
        {
            var backdrop = MakeRect("Clean Title Plate", layers);
            Stretch(backdrop);
            var image = backdrop.gameObject.AddComponent<Image>();
            image.sprite = plate;
            image.raycastTarget = false;

            runFrames = ReadRunFrames(Resources.Load<Texture2D>("NutNutTitleCinematicRunCycle"));
            BuildShadow();
            actor = MakeGraphic("Running Squirrel", layers);
            actor.raycastTarget = false;
            actor.rectTransform.pivot = ActorPivot;
            BuildActorMesh();
        }

        var doorSource = plate != null && actor != null ? plate : still;
        if (doorSource != null) BuildDoor(doorSource);
        layers.gameObject.SetActive(false);
    }

    private void BuildShadow()
    {
        shadow = MakeGraphic("Squirrel Contact Shadow", layers);
        shadow.raycastTarget = false;
        const int segments = 20;
        var vertices = new Vector2[segments + 1];
        var colors = new Color[vertices.Length];
        var triangles = new int[segments * 3];
        vertices[0] = Vector2.one * .5f;
        colors[0] = new Color(.085f, .058f, .09f, .62f);
        for (int index = 0; index < segments; index++)
        {
            float angle = 2f * Mathf.PI * index / segments;
            vertices[index + 1] = new Vector2(.5f + .5f * Mathf.Cos(angle), .5f + .5f * Mathf.Sin(angle));
            colors[index + 1] = new Color(.085f, .058f, .09f, 0f);
            int triangle = index * 3;
            triangles[triangle] = 0;
            triangles[triangle + 1] = (index + 1) % segments + 1;
            triangles[triangle + 2] = index + 1;
        }
        shadow.SetMesh(vertices, vertices, triangles, colors);
    }

    private void BuildActorMesh()
    {
        const int columns = 16;
        const int rows = 20;
        var vertices = new Vector2[(columns + 1) * (rows + 1)];
        var triangles = new int[columns * rows * 6];
        int index = 0;
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= columns; x++)
        {
            int vertex = y * (columns + 1) + x;
            vertices[vertex] = new Vector2((float)x / columns, (float)y / rows);
            if (x == columns || y == rows) continue;
            int nextRow = vertex + columns + 1;
            triangles[index++] = vertex;
            triangles[index++] = nextRow;
            triangles[index++] = nextRow + 1;
            triangles[index++] = vertex;
            triangles[index++] = nextRow + 1;
            triangles[index++] = vertex + 1;
        }
        actor.SetMesh(vertices, vertices, triangles, deform: DeformRunner);
        actor.SetSource(idleActor.Texture, idleActor.Uv);
    }

    private void BuildDoor(Sprite source)
    {
        doorway = MakeGraphic("Open Doorway", layers);
        door = MakeGraphic("Hinged Door", layers);
        foreach (var surface in new[] { doorway, door })
        {
            Stretch(surface.rectTransform);
            surface.raycastTarget = false;
            surface.gameObject.SetActive(false);
        }
        if (shadow != null)
        {
            doorway.transform.SetSiblingIndex(shadow.transform.GetSiblingIndex());
            door.transform.SetSiblingIndex(shadow.transform.GetSiblingIndex());
        }

        var aperture = Resources.Load<Sprite>("NutNutTitleCinematicDoorway");
        if (aperture != null)
        {
            var coordinates = DoorOutline;
            if (!IsFullFrame(aperture.rect.width, aperture.rect.height))
            {
                coordinates = new Vector2[DoorOutline.Length];
                for (int index = 0; index < coordinates.Length; index++)
                {
                    Vector2 point = DoorOutline[index];
                    coordinates[index] = new Vector2(Mathf.InverseLerp(.588f, .687f, point.x),
                        Mathf.InverseLerp(.394f, .798f, point.y));
                }
            }
            doorway.SetMesh(DoorOutline, coordinates, CreateFan(DoorOutline.Length));
            doorway.SetSource(aperture.texture, SpriteUv(aperture));
        }
        else
        {
            var tones = new Color[DoorOutline.Length];
            for (int index = 0; index < tones.Length; index++)
                tones[index] = Color.Lerp(new Color(.72f, .36f, .12f), new Color(.17f, .09f, .12f),
                    Mathf.InverseLerp(.394f, .69f, DoorOutline[index].y));
            doorway.SetMesh(DoorOutline, DoorOutline, CreateFan(DoorOutline.Length), tones);
        }

        door.SetMesh(DoorOutline, DoorOutline, CreateFan(DoorOutline.Length), deform: DeformDoor);
        door.SetSource(source.texture, SpriteUv(source));
    }

    private static int[] CreateFan(int vertices)
    {
        var triangles = new int[(vertices - 2) * 3];
        for (int index = 0; index < vertices - 2; index++)
        {
            triangles[index * 3] = 0;
            triangles[index * 3 + 1] = index + 2;
            triangles[index * 3 + 2] = index + 1;
        }
        return triangles;
    }

    private void UpdatePose()
    {
        if (layers == null) return;
        blend.alpha = Ease(0f, RunStart, elapsed);
        if (actor != null) UpdateRunner();

        if (door == null) return;
        bool opening = elapsed >= DoorStart;
        doorway.gameObject.SetActive(opening);
        door.gameObject.SetActive(opening);
        if (!opening) return;

        doorAngle = 84f * Mathf.Deg2Rad * Ease(DoorStart, Duration - .05f, elapsed);
        door.SetVerticesDirty();
    }

    private void UpdateRunner()
    {
        Vector2 origin = new Vector2(actorBounds.xMin + ActorPivot.x * actorBounds.width, actorBounds.yMin);
        Vector2 position;
        float lift;
        if (elapsed < .76f)
        {
            float landing = Mathf.InverseLerp(RunStart, .76f, elapsed);
            position = Vector2.Lerp(origin, new Vector2(.575f, .166f), landing);
            lift = Arc(landing, .061f);
        }
        else if (elapsed < 1.14f)
        {
            MoveStep(.76f, 1.14f, new Vector2(.575f, .166f), new Vector2(.582f, .225f), out position, out lift);
        }
        else if (elapsed < 1.46f)
        {
            MoveStep(1.14f, 1.46f, new Vector2(.582f, .225f), new Vector2(.61f, .29f), out position, out lift);
        }
        else if (elapsed < ReachStart)
        {
            MoveStep(1.46f, ReachStart, new Vector2(.61f, .29f), new Vector2(.666f, .398f), out position, out lift);
        }
        else
        {
            position = new Vector2(.666f, .398f);
            lift = 0f;
        }

        runnerMotion = Ease(RunStart, .47f, elapsed) * (1f - Ease(1.62f, ReachStart, elapsed));
        runnerPhase = (elapsed - RunStart) * 2f * Mathf.PI * 5.5f;
        reachAmount = Ease(ReachStart, DoorStart, elapsed) * (1f - Ease(2.34f, 2.65f, elapsed));
        float stride = Mathf.Sin(runnerPhase);
        if (elapsed < ReachStart) lift += Mathf.Abs(stride) * .014f * runnerMotion;
        float approach = Ease(RunStart, ReachStart, elapsed);
        float scale = Mathf.Lerp(1f, .405f, approach);

        int pose = runFrames != null && elapsed >= .33f && elapsed < ReachStart
            ? Mathf.FloorToInt((elapsed - .33f) * 14f) % runFrames.Length
            : -1;
        var region = pose < 0 ? idleActor : runFrames[pose];
        if (pose != displayedPose)
        {
            actor.SetSource(region.Texture, region.Uv);
            displayedPose = pose;
        }

        float frameWidth = pose < 0 ? actorBounds.width : actorBounds.height * region.Aspect / ArtworkAspect;
        var rect = actor.rectTransform;
        rect.anchorMin = rect.anchorMax = position + Vector2.up * lift;
        rect.anchoredPosition = Vector2.zero;
        Vector2 dimensions = layers.rect.size;
        rect.sizeDelta = Vector2.Scale(dimensions, new Vector2(frameWidth, actorBounds.height)) * scale;
        float tilt = 6f * stride * runnerMotion - 9f * reachAmount;
        rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
        rect.localScale = new Vector3(1f + .025f * stride * runnerMotion, 1f - .055f * stride * runnerMotion, 1f);
        actor.SetVerticesDirty();

        var shadowRect = shadow.rectTransform;
        shadowRect.anchorMin = shadowRect.anchorMax = position;
        shadowRect.anchoredPosition = Vector2.zero;
        shadowRect.sizeDelta = Vector2.Scale(dimensions, new Vector2(.128f, .027f)) * scale;
        shadow.color = new Color(1f, 1f, 1f, Ease(RunStart, .57f, elapsed) * (1f - 4f * lift));
    }

    private void MoveStep(float begin, float end, Vector2 start, Vector2 destination, out Vector2 position, out float lift)
    {
        float step = Mathf.InverseLerp(begin, end, elapsed);
        position = Vector2.Lerp(start, destination, Mathf.SmoothStep(0f, 1f, step));
        lift = Arc(step, .027f);
    }

    private Vector2 DeformRunner(Vector2 point)
    {
        float tail = Mathf.InverseLerp(.53f, 1f, point.x) * Mathf.InverseLerp(.15f, .42f, point.y);
        point.y += tail * Mathf.Sin(runnerPhase * .73f - tail * 1.6f) * .037f * runnerMotion;
        if (displayedPose < 0)
        {
            float ankle = (1f - Mathf.InverseLerp(.04f, .29f, point.y)) * (1f - Mathf.InverseLerp(.55f, .72f, point.x));
            float swing = Mathf.Sin(runnerPhase + (point.x < .38f ? 0f : Mathf.PI));
            point.x += ankle * swing * .087f * runnerMotion;
            point.y += ankle * Mathf.Max(0f, swing) * .093f * runnerMotion;
        }

        float forepaw = (1f - Mathf.InverseLerp(.05f, .30f, point.x)) *
            Mathf.InverseLerp(.13f, .33f, point.y) * (1f - Mathf.InverseLerp(.42f, .58f, point.y));
        point.x -= .115f * reachAmount * forepaw;
        point.y += .24f * reachAmount * forepaw;
        return point;
    }

    private Vector2 DeformDoor(Vector2 point)
    {
        float hingeOffset = point.x - HingeX;
        float perspective = 1f + Mathf.Abs(hingeOffset) * Mathf.Sin(doorAngle) * 3.1f;
        return new Vector2(HingeX + hingeOffset * Mathf.Cos(doorAngle) / perspective,
            SillY + (point.y - SillY) / perspective + (.009f * (perspective - 1f)));
    }

    private static float Arc(float progress, float height) => 4f * progress * (1f - progress) * height;

    private static float Ease(float start, float end, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

    private static ArtRegion CreateActorRegion(Sprite sprite, ref Rect placement)
    {
        Rect uv = SpriteUv(sprite);
        if (IsFullFrame(sprite.rect.width, sprite.rect.height))
        {
            Rect spritePixels = sprite.rect;
            RectInt pixels = new RectInt(Mathf.RoundToInt(spritePixels.x), Mathf.RoundToInt(spritePixels.y),
                Mathf.RoundToInt(spritePixels.width), Mathf.RoundToInt(spritePixels.height));
            if (sprite.texture.isReadable)
            {
                if (!TryTrim(sprite.texture.GetPixels32(), sprite.texture.width, pixels, out var alpha)) return default;
                if (alpha.width > pixels.width * .94f && alpha.height > pixels.height * .94f) return default;
                var trimmed = new Rect((float)(alpha.x - pixels.x) / pixels.width, (float)(alpha.y - pixels.y) / pixels.height,
                    (float)alpha.width / pixels.width, (float)alpha.height / pixels.height);
                // A centered, cropped export can still be widescreen. Only treat
                // it as registered plate coordinates when its pose is on the rock.
                if (trimmed.xMin > .46f && trimmed.yMin < .24f && trimmed.width < .58f) placement = trimmed;
                else return new ArtRegion(sprite.texture, PixelsToUv(alpha, sprite.texture), (float)alpha.width / alpha.height);
            }
            uv = new Rect(uv.x + uv.width * placement.x, uv.y + uv.height * placement.y,
                uv.width * placement.width, uv.height * placement.height);
        }

        return new ArtRegion(sprite.texture, uv, uv.width * sprite.texture.width / (uv.height * sprite.texture.height));
    }

    private static ArtRegion[] ReadRunFrames(Texture2D atlas)
    {
        if (atlas == null || !atlas.isReadable || atlas.width < 4 || atlas.height < 4) return null;
        var pixels = atlas.GetPixels32();
        var poses = new ArtRegion[4];
        int cellWidth = atlas.width / 2;
        int cellHeight = atlas.height / 2;
        for (int index = 0; index < poses.Length; index++)
        {
            var cell = new RectInt((index % 2) * cellWidth, (1 - index / 2) * cellHeight, cellWidth, cellHeight);
            if (!TryTrim(pixels, atlas.width, cell, out var cutout)) return null;
            if (cutout.width >= cell.width && cutout.height >= cell.height) return null;
            poses[index] = new ArtRegion(atlas, PixelsToUv(cutout, atlas), (float)cutout.width / cutout.height);
        }
        return poses;
    }

    private static bool TryTrim(Color32[] pixels, int stride, RectInt region, out RectInt cutout)
    {
        int left = region.xMax, right = region.xMin, bottom = region.yMax, top = region.yMin;
        for (int y = region.yMin; y < region.yMax; y++)
        for (int x = region.xMin; x < region.xMax; x++)
        {
            if (pixels[y * stride + x].a < 64) continue;
            left = Mathf.Min(left, x);
            right = Mathf.Max(right, x + 1);
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y + 1);
        }
        bool hasPixels = right - left > 2 && top - bottom > 2;
        left = Mathf.Max(region.xMin, left - 2);
        right = Mathf.Min(region.xMax, right + 2);
        bottom = Mathf.Max(region.yMin, bottom - 2);
        top = Mathf.Min(region.yMax, top + 2);
        cutout = new RectInt(left, bottom, right - left, top - bottom);
        return hasPixels;
    }

    private static bool IsFullFrame(float width, float height) =>
        height > 0 && Mathf.Abs(width / height - ArtworkAspect) < .06f;

    private static Rect SpriteUv(Sprite sprite)
    {
        Rect pixels = sprite.rect;
        return new Rect(pixels.x / sprite.texture.width, pixels.y / sprite.texture.height,
            pixels.width / sprite.texture.width, pixels.height / sprite.texture.height);
    }

    private static Rect PixelsToUv(RectInt pixels, Texture2D texture) => new Rect(
        (float)pixels.x / texture.width, (float)pixels.y / texture.height,
        (float)pixels.width / texture.width, (float)pixels.height / texture.height);

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static TitleCinematicGraphic MakeGraphic(string name, Transform parent)
    {
        var rect = MakeRect(name, parent);
        rect.gameObject.AddComponent<CanvasRenderer>();
        return rect.gameObject.AddComponent<TitleCinematicGraphic>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private readonly struct ArtRegion
    {
        internal readonly Texture2D Texture;
        internal readonly Rect Uv;
        internal readonly float Aspect;

        internal ArtRegion(Texture2D texture, Rect uv, float aspect)
        {
            Texture = texture;
            Uv = uv;
            Aspect = aspect;
        }
    }
}

internal sealed class TitleCinematicGraphic : MaskableGraphic
{
    private Texture source;
    private Rect uvRegion = new Rect(0f, 0f, 1f, 1f);
    private Vector2[] positions;
    private Vector2[] coordinates;
    private int[] triangles;
    private Color[] tints;
    private Func<Vector2, Vector2> deform;

    public override Texture mainTexture => source != null ? source : Texture2D.whiteTexture;

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
    }

    internal void SetMesh(Vector2[] points, Vector2[] uv, int[] indices, Color[] colors = null,
        Func<Vector2, Vector2> deform = null)
    {
        positions = points;
        coordinates = uv;
        triangles = indices;
        tints = colors;
        this.deform = deform;
        SetVerticesDirty();
    }

    internal void SetSource(Texture texture, Rect uv)
    {
        bool textureChanged = source != texture;
        source = texture;
        uvRegion = uv;
        if (textureChanged) SetMaterialDirty();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if (positions == null) return;
        Rect rect = GetPixelAdjustedRect();
        for (int index = 0; index < positions.Length; index++)
        {
            Vector2 point = deform != null ? deform(positions[index]) : positions[index];
            Vector2 pointUv = coordinates[index];
            var vertex = new Vector3(rect.xMin + point.x * rect.width, rect.yMin + point.y * rect.height);
            var uv = new Vector2(uvRegion.x + pointUv.x * uvRegion.width, uvRegion.y + pointUv.y * uvRegion.height);
            helper.AddVert(vertex, tints == null ? color : color * tints[index], uv);
        }
        for (int index = 0; index < triangles.Length; index += 3)
            helper.AddTriangle(triangles[index], triangles[index + 1], triangles[index + 2]);
    }
}
