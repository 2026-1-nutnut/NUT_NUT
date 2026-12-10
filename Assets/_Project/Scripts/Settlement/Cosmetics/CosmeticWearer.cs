using System.Collections.Generic;
using UnityEngine;

// 마을 다람쥐(TownPlayer_TEMP)에 붙인다. CosmeticLoadout을 보고 안경·모자를 다람쥐 머리에 붙인다.
// 붙일 자리(기준점)는 처음 한 번 다람쥐 메시에서 머리 부위 정점(Head·얼굴 뼈대에 주로 묶인 정점)을 재서 정한다.
//   안경 기준점: 머리 높이의 eyeHeight 지점(눈 높이)에서 얼굴 앞면 가운데(주둥이 끝).
//   모자 기준점: 머리 꼭대기 가운데(귀는 빼고 잰다).
//   크기 단위(1)는 둘 다 머리 전체 폭이다(로우폴리라 높이별 폭은 들쭉날쭉해서 쓰지 않는다).
// 기준점은 Head 뼈대 자식으로 붙어 애니메이션을 따라간다. 정점을 읽으려면 Squirrel.fbx의 Read/Write가 켜져 있어야 한다.
// 위치가 어긋나 보이면 Play 중에 아래 '보정' 값을 바꾸고 Re-measure(컴포넌트 메뉴)로 다시 붙여 본다.
public class CosmeticWearer : MonoBehaviour
{
    [Tooltip("기본 도형 아이템에 쓰는 재질(URP Lit). 부품 색으로 복제해 쓴다.")]
    [SerializeField] private Material baseMaterial;
    [Tooltip("부품 색의 알파가 1보다 작을 때 쓰는 반투명 재질(안경알 등).")]
    [SerializeField] private Material glassMaterial;
    [SerializeField] private string headBoneName = "Head";
    [Tooltip("머리 부위로 보는 뼈대(정점의 가장 큰 가중치가 이 뼈대면 머리 정점).")]
    [SerializeField] private string[] headRegionBones = { "Head", "FacialBone", "L_Eye", "R_Eye", "L_Eye_end", "R_Eye_end" };

    [Header("측정")]
    [Tooltip("안경 높이: 머리 부위 아래(0)~위(1) 중 비율.")]
    [SerializeField, Range(0f, 1f)] private float eyeHeight = 0.5f;
    [Tooltip("얼굴 폭·앞면을 잴 때 쓰는 높이 띠의 절반(머리 높이 비율).")]
    [SerializeField, Range(0.01f, 0.3f)] private float eyeBand = 0.08f;

    [Header("보정 (기준 폭 단위)")]
    [SerializeField] private Vector3 glassesOffset;
    [SerializeField, Min(0.01f)] private float glassesScale = 1f;
    [SerializeField] private Vector3 hatOffset;
    [SerializeField, Min(0.01f)] private float hatScale = 1f;

    private SkinnedMeshRenderer skin;
    private Transform headBone;
    private Transform glassesAnchor;
    private Transform hatAnchor;
    private bool measured;
    private readonly Dictionary<CosmeticSlot, GameObject> worn = new Dictionary<CosmeticSlot, GameObject>();
    private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

    // 미리보기 레이어(꾸미기 화면이 열린 동안). -1이면 원래 레이어.
    private int layerOverride = -1;
    private readonly Dictionary<GameObject, int> originalLayers = new Dictionary<GameObject, int>();

    public SkinnedMeshRenderer Skin => skin != null ? skin : skin = GetComponentInChildren<SkinnedMeshRenderer>(true);


    internal Bounds PreviewBounds
    {
        get
        {
            Bounds bounds = Skin != null ? Skin.bounds : new Bounds(transform.position, Vector3.one);
            foreach (var renderer in previewAccessories)
            {
                if (renderer != null) bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }
    }

    private readonly List<Renderer> previewAccessories = new List<Renderer>();

    // 이 다람쥐(꾸미기 포함)의 모든 렌더러를 layer로 옮긴다. 원래 레이어는 ClearPreviewLayer로 되돌린다.
    public void SetPreviewLayer(int layer)
    {
        ClearPreviewLayer();
        layerOverride = layer;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            GameObject go = renderer.gameObject;
            if (!originalLayers.ContainsKey(go))
            {
                originalLayers[go] = go.layer;
            }

            go.layer = layer;
        }
    }

    public void ClearPreviewLayer()
    {
        foreach (KeyValuePair<GameObject, int> pair in originalLayers)
        {
            if (pair.Key != null)
            {
                pair.Key.layer = pair.Value;
            }
        }

        originalLayers.Clear();
        layerOverride = -1;
    }

    [ContextMenu("Re-measure (Debug)")]
    public void Remeasure()
    {
        if (glassesAnchor != null)
        {
            Destroy(glassesAnchor.gameObject);
        }

        if (hatAnchor != null)
        {
            Destroy(hatAnchor.gameObject);
        }

        glassesAnchor = hatAnchor = null;
        worn.Clear();
        previewAccessories.Clear();
        measured = false;
        ApplyAll();
    }

    private void OnEnable()
    {
        CosmeticLoadout.OnChanged += HandleChanged;
    }

    private void OnDisable()
    {
        CosmeticLoadout.OnChanged -= HandleChanged;
    }

    private void Start()
    {
        ApplyAll();
    }

    private void OnDestroy()
    {
        foreach (Material material in materials.Values)
        {
            if (material != null)
            {
                Destroy(material);
            }
        }

        materials.Clear();
    }

    private void HandleChanged(CosmeticSlot slot, CosmeticItemData item) => Apply(slot, item);

    private void ApplyAll()
    {
        foreach (CosmeticSlot slot in new[] { CosmeticSlot.Glasses, CosmeticSlot.Hat })
        {
            Apply(slot, CosmeticLoadout.Get(slot));
        }
    }

    private void Apply(CosmeticSlot slot, CosmeticItemData item)
    {
        if (worn.TryGetValue(slot, out GameObject old))
        {
            if (old != null)
            {
                foreach (var renderer in old.GetComponentsInChildren<Renderer>())
                    previewAccessories.Remove(renderer);
                old.SetActive(false);
                Destroy(old);
            }

            worn.Remove(slot);
        }

        if (item == null)
        {
            return;
        }

        Transform anchor = AnchorFor(slot);
        if (anchor == null)
        {
            if (slot == CosmeticSlot.Glasses || slot == CosmeticSlot.Hat)
            {
                Debug.LogWarning($"[Cosmetic] {CosmeticSlotNames.Korean(slot)} 자리를 찾지 못해 '{item.displayName}'을(를) 붙이지 못했습니다.", this);
            }

            return;
        }

        bool glasses = slot == CosmeticSlot.Glasses;
        GameObject visual = Build(item, anchor, glasses ? glassesOffset : hatOffset, glasses ? glassesScale : hatScale);
        previewAccessories.AddRange(visual.GetComponentsInChildren<Renderer>());
        worn[slot] = visual;
    }

    private Transform AnchorFor(CosmeticSlot slot)
    {
        if (!measured)
        {
            measured = true;
            Measure();
        }

        switch (slot)
        {
            case CosmeticSlot.Glasses: return glassesAnchor;
            case CosmeticSlot.Hat: return hatAnchor;
            default: return null; // 다른 부위는 아직 없다
        }
    }

    private GameObject Build(CosmeticItemData item, Transform anchor, Vector3 slotOffset, float slotScale)
    {
        var root = new GameObject("Cosmetic_" + (string.IsNullOrEmpty(item.id) ? item.name : item.id));
        root.transform.SetParent(anchor, false);
        root.transform.localPosition = slotOffset + item.offset;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one * (slotScale * item.scale);

        if (item.prefab != null)
        {
            GameObject model = Instantiate(item.prefab, root.transform, false);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                DestroyImmediate(collider);
            }
        }
        else if (item.parts != null)
        {
            foreach (CosmeticItemData.Part part in item.parts)
            {
                GameObject piece = GameObject.CreatePrimitive(part.shape);
                // 충돌체가 다람쥐(CharacterController)를 밀지 않게 바로 지운다.
                DestroyImmediate(piece.GetComponent<Collider>());
                piece.name = part.shape.ToString();
                piece.transform.SetParent(root.transform, false);
                piece.transform.localPosition = part.position;
                piece.transform.localRotation = Quaternion.Euler(part.rotation);
                piece.transform.localScale = part.scale;
                var pieceRenderer = piece.GetComponent<Renderer>();
                pieceRenderer.sharedMaterial = MaterialFor(part.color);
                if (part.color.a < 0.99f)
                {
                    pieceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        int layer = layerOverride >= 0 ? layerOverride : gameObject.layer;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (layerOverride >= 0 && child.GetComponent<Renderer>() != null && !originalLayers.ContainsKey(child.gameObject))
            {
                originalLayers[child.gameObject] = gameObject.layer;
            }

            child.gameObject.layer = layer;
        }

        return root;
    }

    private Material MaterialFor(Color color)
    {
        if (materials.TryGetValue(color, out Material material) && material != null)
        {
            return material;
        }

        Material template = color.a < 0.99f && glassMaterial != null ? glassMaterial : baseMaterial;
        material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "Cosmetic " + ColorUtility.ToHtmlStringRGB(color);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }

        materials[color] = material;
        return material;
    }

    // 머리 부위 정점을 재서 안경·모자 기준점을 만든다. 축: 앞 = 다람쥐가 보는 방향, 위 = 월드 위.
    private void Measure()
    {
        SkinnedMeshRenderer renderer = Skin;
        if (renderer == null || renderer.sharedMesh == null)
        {
            Debug.LogWarning("[Cosmetic] 다람쥐 SkinnedMeshRenderer를 찾지 못했습니다.", this);
            return;
        }

        Transform[] bones = renderer.bones;
        Transform leftEye = null;
        Transform rightEye = null;
        var headSet = new HashSet<int>();
        var regionNames = new HashSet<string>(headRegionBones);
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null)
            {
                continue;
            }

            if (bones[i].name == headBoneName)
            {
                headBone = bones[i];
            }

            if (bones[i].name == "L_Eye") leftEye = bones[i];
            if (bones[i].name == "R_Eye") rightEye = bones[i];

            if (regionNames.Contains(bones[i].name))
            {
                headSet.Add(i);
            }
        }

        if (headBone == null)
        {
            Debug.LogWarning($"[Cosmetic] '{headBoneName}' 뼈대를 찾지 못했습니다.", this);
            return;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, forward);
        // Fit across both eyes even when first equipped during a tilted pose.
        if (leftEye != null && rightEye != null)
        {
            Vector3 across = (rightEye.position - leftEye.position).normalized;
            if (Vector3.Dot(across, right) < 0f) across = -across;
            Vector3 faceUp = Vector3.Cross(forward, across);
            if (faceUp.sqrMagnitude > 0.0001f)
            {
                right = across;
                up = faceUp.normalized;
                forward = Vector3.Cross(right, up);
            }
        }
        Vector3 origin = headBone.position;

        Mesh mesh = renderer.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogWarning("[Cosmetic] Squirrel 메시의 Read/Write가 꺼져 있어 뼈대 위치로 대강 맞춥니다.", this);
            float bodyHeight = renderer.bounds.size.y;
            glassesAnchor = CreateAnchor("Cosmetic_GlassesAnchor", origin + up * (bodyHeight * 0.1f) + forward * (bodyHeight * 0.25f), forward, up, bodyHeight * 0.45f);
            hatAnchor = CreateAnchor("Cosmetic_HatAnchor", origin + up * (bodyHeight * 0.33f), forward, up, bodyHeight * 0.35f);
            return;
        }

        // 지금 자세의 월드 위치를 뼈대 행렬로 직접 계산한다(스키닝과 같은 계산).
        BoneWeight[] weights = mesh.boneWeights;
        Vector3[] vertices = mesh.vertices;
        Matrix4x4[] bindposes = mesh.bindposes;
        var skinning = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            skinning[i] = bones[i] != null && i < bindposes.Length
                ? bones[i].localToWorldMatrix * bindposes[i]
                : renderer.transform.localToWorldMatrix;
        }

        var points = new List<Vector3>();
        int count = Mathf.Min(vertices.Length, weights.Length);
        for (int i = 0; i < count; i++)
        {
            BoneWeight w = weights[i];
            if (!headSet.Contains(w.boneIndex0))
            {
                continue;
            }

            Vector3 v = vertices[i];
            Vector3 world = skinning[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                + skinning[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                + skinning[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                + skinning[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
            float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            if (total > 0.0001f)
            {
                world /= total;
            }

            Vector3 delta = world - origin;
            points.Add(new Vector3(Vector3.Dot(delta, right), Vector3.Dot(delta, up), Vector3.Dot(delta, forward)));
        }

        if (points.Count < 8)
        {
            Debug.LogWarning($"[Cosmetic] 머리 정점이 너무 적습니다({points.Count}).", this);
            return;
        }

        float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue;
        foreach (Vector3 p in points)
        {
            minR = Mathf.Min(minR, p.x);
            maxR = Mathf.Max(maxR, p.x);
            minU = Mathf.Min(minU, p.y);
            maxU = Mathf.Max(maxU, p.y);
        }

        float width = maxR - minR;
        float height = maxU - minU;
        float centerR = (minR + maxR) * 0.5f;

        // 안경: 눈 높이 띠에서 얼굴 앞면(가운데 쪽 정점의 가장 앞)과 얼굴 폭.
        float eyeU = minU + height * eyeHeight;
        float band = height * eyeBand;
        float faceFront = float.MinValue;
        float faceHalf = 0f;
        foreach (Vector3 p in points)
        {
            if (Mathf.Abs(p.y - eyeU) > band)
            {
                continue;
            }

            float side = Mathf.Abs(p.x - centerR);
            faceHalf = Mathf.Max(faceHalf, side);
            if (side < width * 0.3f)
            {
                faceFront = Mathf.Max(faceFront, p.z);
            }
        }

        if (faceFront == float.MinValue)
        {
            faceFront = 0f;
            faceHalf = width * 0.5f;
        }

        // 모자: 가운데 줄기에서 가장 높은 점(귀는 양옆이라 빠진다), 그 근처 띠의 폭과 앞뒤 중심.
        float topU = float.MinValue;
        foreach (Vector3 p in points)
        {
            if (Mathf.Abs(p.x - centerR) < width * 0.15f)
            {
                topU = Mathf.Max(topU, p.y);
            }
        }

        if (topU == float.MinValue)
        {
            topU = maxU;
        }

        float topHalf = 0f;
        float topF = 0f;
        int topCount = 0;
        foreach (Vector3 p in points)
        {
            if (p.y < topU - height * 0.2f)
            {
                continue;
            }

            topHalf = Mathf.Max(topHalf, Mathf.Abs(p.x - centerR));
            topF += p.z;
            topCount++;
        }

        topF = topCount > 0 ? topF / topCount : 0f;
        if (topHalf <= 0f)
        {
            topHalf = width * 0.3f;
        }

        Vector3 glassesPoint = origin + right * centerR + up * eyeU + forward * faceFront;
        Vector3 hatPoint = origin + right * centerR + up * topU + forward * topF;
        glassesAnchor = CreateAnchor("Cosmetic_GlassesAnchor", glassesPoint, forward, up, width);
        hatAnchor = CreateAnchor("Cosmetic_HatAnchor", hatPoint, forward, up, width);
        Debug.Log($"[Cosmetic] 머리 측정: 정점 {points.Count}, 머리 폭 {width:0.###}, 눈 높이 띠 얼굴 폭 {faceHalf * 2f:0.###}, 머리 윗폭 {topHalf * 2f:0.###}", this);
    }

    private Transform CreateAnchor(string anchorName, Vector3 point, Vector3 forward, Vector3 up, float width)
    {
        var anchor = new GameObject(anchorName).transform;
        anchor.SetPositionAndRotation(point, Quaternion.LookRotation(forward, up));
        anchor.SetParent(headBone, true);
        anchor.localScale = anchor.localScale * Mathf.Max(0.0001f, width);
        return anchor;
    }
}
