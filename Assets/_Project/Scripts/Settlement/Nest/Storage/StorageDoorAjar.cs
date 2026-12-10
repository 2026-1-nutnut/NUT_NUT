using UnityEngine;

// 창고(상자) 뚜껑을 조금 열어 둔 모습으로 바꾼다(밤사이 도난 뒤). Storage 메시 오브젝트에 붙인다.
// Nest_Final.fbx의 Storage는 뚜껑이 따로 없는 한 덩어리라서 미리 만든 메시 두 개를 바꿔 끼운다.
//   openBodyMesh: 뚜껑만 떼어 낸 몸통(상자 윗면은 그대로라 속이 보이지 않는다).
//                 서브메시가 2개면 두 번째를 안쪽(어둡게)으로 칠한다.
//   lidMesh: 뚜껑 + 밑면. 경첩(hingeLocal, 뒤쪽 윗모서리) 기준 좌표라 그 자리에서 hingeAxis로 돌리면 열린다.
// 두 메시와 경첩 값은 Storage 메시 공간 기준이다. 충돌체(MeshCollider)는 원래 메시 그대로 둔다.
public class StorageDoorAjar : MonoBehaviour
{
    [SerializeField] private MeshFilter body;
    [SerializeField] private Mesh openBodyMesh;
    [SerializeField] private Mesh lidMesh;
    [Tooltip("Storage 메시 공간의 경첩 위치(뚜껑 뒤쪽 아래 모서리).")]
    [SerializeField] private Vector3 hingeLocal = new Vector3(2.71f, 0.51f, 0f);
    [Tooltip("경첩 축(Storage 메시 공간).")]
    [SerializeField] private Vector3 hingeAxis = Vector3.forward;
    [Tooltip("뚜껑을 연 각도(도). 음수가 위로 들리는 쪽이다.")]
    [SerializeField] private float ajarAngle = -15f;
    [Tooltip("openBodyMesh에 안쪽 서브메시가 있을 때 그 색.")]
    [SerializeField] private Color insideColor = new Color(0.045f, 0.03f, 0.02f, 1f);

    private Mesh closedMesh;
    private Material[] closedMaterials;
    private Material insideMaterial;
    private GameObject lid;
    private bool isAjar;

    public bool IsAjar => isAjar;

    public void SetAjar(bool ajar)
    {
        if (ajar == isAjar || body == null || openBodyMesh == null || lidMesh == null)
        {
            return;
        }

        var renderer = body.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            return;
        }

        if (ajar)
        {
            closedMesh = body.sharedMesh;
            closedMaterials = renderer.sharedMaterials;
            Material surface = closedMaterials.Length > 0 ? closedMaterials[0] : null;
            body.sharedMesh = openBodyMesh;
            // 서브메시가 하나면 재질도 하나만 둔다(남는 재질은 마지막 서브메시에 덧그려진다).
            renderer.sharedMaterials = openBodyMesh.subMeshCount > 1
                ? new[] { surface, GetInsideMaterial(surface) }
                : new[] { surface };
            EnsureLid(surface, renderer);
            lid.SetActive(true);
        }
        else
        {
            body.sharedMesh = closedMesh;
            renderer.sharedMaterials = closedMaterials;
            if (lid != null)
            {
                lid.SetActive(false);
            }
        }

        isAjar = ajar;
    }

    [ContextMenu("Toggle Ajar (Debug)")]
    private void ToggleFromInspector()
    {
        SetAjar(!isAjar);
    }

    private void Reset()
    {
        body = GetComponent<MeshFilter>();
    }

    private void OnDestroy()
    {
        if (insideMaterial != null)
        {
            Destroy(insideMaterial);
        }
    }

    private void EnsureLid(Material surface, MeshRenderer source)
    {
        if (lid != null)
        {
            return;
        }

        lid = new GameObject("StorageLid_Ajar");
        lid.transform.SetParent(body.transform, false);
        lid.transform.localPosition = hingeLocal;
        lid.transform.localRotation = Quaternion.AngleAxis(ajarAngle, hingeAxis);
        lid.transform.localScale = Vector3.one;
        lid.layer = body.gameObject.layer;
        lid.AddComponent<MeshFilter>().sharedMesh = lidMesh;
        var lidRenderer = lid.AddComponent<MeshRenderer>();
        lidRenderer.sharedMaterial = surface;
        lidRenderer.shadowCastingMode = source.shadowCastingMode;
        lidRenderer.receiveShadows = source.receiveShadows;
    }

    private Material GetInsideMaterial(Material surface)
    {
        if (insideMaterial != null)
        {
            return insideMaterial;
        }

        insideMaterial = surface != null ? new Material(surface) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        insideMaterial.name = "StorageInside (runtime)";
        if (insideMaterial.HasProperty("_BaseMap"))
        {
            insideMaterial.SetTexture("_BaseMap", null);
        }

        if (insideMaterial.HasProperty("_MainTex"))
        {
            insideMaterial.SetTexture("_MainTex", null);
        }

        if (insideMaterial.HasProperty("_BaseColor"))
        {
            insideMaterial.SetColor("_BaseColor", insideColor);
        }

        if (insideMaterial.HasProperty("_Color"))
        {
            insideMaterial.SetColor("_Color", insideColor);
        }

        if (insideMaterial.HasProperty("_Smoothness"))
        {
            insideMaterial.SetFloat("_Smoothness", 0f);
        }

        return insideMaterial;
    }
}
