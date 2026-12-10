using UnityEngine;

// 마을 강물 설정. 물 메시는 에디터(인스펙터의 [물 메시 다시 만들기] 또는 메뉴 NutNut > Town > Create River Water)에서
// Terrain 높이맵 기준으로 만든다: 높이가 waterLevel보다 낮은 곳(작은 웅덩이 제외)을 물 수면으로 덮는다.
// 강을 다시 파면 버튼을 다시 누른다. 실행 중에는 아무것도 하지 않는다(데이터만 들고 있다).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class TownRiverWater : MonoBehaviour
{
    [Tooltip("높이를 읽을 Terrain(마을 Settlement_Terrain).")]
    public Terrain terrain;
    [Tooltip("수면 높이(월드 y). 마을 바닥은 0이다. 이보다 낮게 판 곳이 물로 찬다.")]
    public float waterLevel = -0.6f;
    [Tooltip("물가 쪽으로 수면을 더 넓히는 칸 수(높이맵 한 칸 약 0.46m). 넓힌 부분은 강둑 아래로 숨어 물가 틈을 없앤다.")]
    [Min(0)] public int edgeExpand = 2;
    [Tooltip("이보다 작은 웅덩이(높이맵 칸 수)는 물을 채우지 않는다.")]
    [Min(1)] public int minRegionCells = 40;

    private MeshCollider riverbed;

    private void Awake()
    {
        if (terrain != null)
            riverbed = terrain.transform.Find("LowPolySurface")?.GetComponent<MeshCollider>();
    }

    internal bool HasDepth(Vector3 surface, float depth)
    {
        if (riverbed != null && riverbed.enabled)
        {
            // The visible low-poly banks can sit higher than the source heightmap.
            var ray = new Ray(new Vector3(surface.x, riverbed.bounds.max.y + 1f, surface.z), Vector3.down);
            if (riverbed.Raycast(ray, out var hit, Mathf.Infinity))
                return hit.point.y <= surface.y - depth;
        }
        return terrain.SampleHeight(surface) + terrain.transform.position.y <= surface.y - depth;
    }
}
