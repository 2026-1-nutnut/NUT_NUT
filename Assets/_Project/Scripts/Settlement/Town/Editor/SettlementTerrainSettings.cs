using System;
using System.Collections.Generic;
using UnityEngine;

// 03_Settlement 지형·둘레 숲 자동 생성 도구(SettlementTerrainGenerator)의 설정. Editor 폴더라 빌드에 들어가지 않는다.
// 값을 바꾼 뒤 인스펙터의 [생성 / 재생성] 버튼을 누르면 다시 만든다.
[CreateAssetMenu(fileName = "SettlementTerrainSettings", menuName = "NutNut/Settlement/Terrain Settings")]
public class SettlementTerrainSettings : ScriptableObject
{
    [Serializable]
    public class FlatZone
    {
        [Tooltip("이 이름의 루트 오브젝트의 Renderer 범위(XZ)를 평지로 둔다.")]
        public string rootName = "NestInterior_TEMP";
        [Tooltip("범위 바깥으로 더 넓히는 여유(m).")]
        public float padding = 3f;
        [Tooltip("평지 높이(월드 y). 둥지 내부 바닥(-0.2~0)과 겹쳐 깜빡이지 않게 그보다 낮게 둔다.")]
        public float height = -0.25f;
    }

    [Header("대상")]
    [Tooltip("이 이름의 Terrain을 쓴다. 없으면 씬의 다른 Terrain을 재사용(이 이름으로 바꿈)하고, 그것도 없으면 새로 만든다.")]
    public string terrainName = "Settlement_Terrain";
    [Tooltip("생성할 때 비활성화하는 기존 바닥 Plane 이름(지우지 않는다). 초기화하면 다시 켠다.")]
    public List<string> groundPlaneNames = new List<string> { "Ground_TEMP" };
    [Tooltip("생성 에셋(TerrainData, TerrainLayer, 텍스처)을 저장할 폴더.")]
    public string outputFolder = "Assets/_Project/Scenes/03_Settlement";

    [Header("마을 영역 계산")]
    [Tooltip("이 폴더의 프리팹 인스턴스(루트)를 건물·구조물로 본다.")]
    public List<string> structurePrefabFolders = new List<string> { "Assets/_Project/Prefabs/Environment/Town/" };
    [Tooltip("프리팹이 아니어도 건물·구조물로 볼 루트 오브젝트 이름.")]
    public List<string> extraStructureRoots = new List<string> { "RaidSignpost_TEMP", "RedSquirrel" };
    [Tooltip("마을 영역에 포함하고 나무를 피할 스폰 지점 이름. TownInteractable 지점은 자동으로 포함한다.")]
    public List<string> spawnPointNames = new List<string> { "PlazaSpawn", "BridgeSpawn", "PlayerSpawn", "NestReturnPoint" };
    [Tooltip("계산에서 빼는 루트 오브젝트 이름.")]
    public List<string> excludedRoots = new List<string> { "Greybox_Parked_TEMP", "NestInterior_TEMP" };
    [Tooltip("마을 영역 바깥 여유(m). 이 안은 완전 평지다.")]
    [Min(0f)] public float villageMargin = 8f;

    [Header("크기·높이")]
    [Tooltip("마을 영역 바깥 숲 띠의 두께(m). Terrain 크기 = 마을 영역 + 양쪽 숲 두께.")]
    [Min(5f)] public float forestThickness = 30f;
    [Tooltip("마을 바닥 아래로 남겨 두는 깊이(m). Terrain Y를 이만큼 내려 마을 바닥이 y=0이 된다(나중에 강을 팔 수 있는 깊이).")]
    [Min(0.5f)] public float baseDepth = 5f;
    [Tooltip("언덕 최대 높이(m, 마을 바닥 기준). 카메라 반대쪽 가장자리 기준.")]
    [Min(0f)] public float hillHeight = 12f;
    [Tooltip("마을 영역 끝에서 언덕 최대 높이까지 올라가는 거리(m).")]
    [Min(1f)] public float slopeWidth = 15f;
    [Tooltip("카메라 쪽(화면 아래) 가장자리 언덕 높이 비율(0~1). 낮을수록 화면 아래쪽 언덕이 낮다.")]
    [Range(0f, 1f)] public float cameraSideHeightRatio = 0.2f;
    [Tooltip("언덕 노이즈 높이(m).")]
    [Min(0f)] public float noiseAmplitude = 1.5f;
    [Tooltip("노이즈 촘촘함. 클수록 잔 굴곡.")]
    [Min(0.001f)] public float noiseScale = 0.05f;
    [Tooltip("높이맵 해상도(2^n+1).")]
    public int heightmapResolution = 257;
    [Tooltip("평지 유지 구역(둥지 내부 등). 이 안은 지정 높이로 평평하고 나무를 놓지 않는다.")]
    public List<FlatZone> flatZones = new List<FlatZone> { new FlatZone() };

    [Header("바닥 색")]
    public Color villageFloorColor = new Color(0.62f, 0.40f, 0.23f, 1f);
    public Color hillColor = new Color(0.36f, 0.52f, 0.24f, 1f);
    [Tooltip("로우폴리 메시에서 가파른 면의 색.")]
    public Color slopeColor = new Color(0.47f, 0.38f, 0.28f, 1f);

    [Header("로우폴리 메시")]
    [Tooltip("켜면 Terrain 높이맵으로 면이 각진 메시를 만들어 보여 주고 Terrain 바닥 그리기와 TerrainCollider는 끈다. 충돌은 이 메시의 MeshCollider가, 나무 충돌은 LowPolySurface/TreeColliders가 맡고, 나무 높이는 메시에 맞춘다. 브러시는 Terrain 높이맵에 쓰고 [로우폴리 메시 다시 만들기]로 반영한다.")]
    public bool lowPolyMesh = true;
    [Tooltip("메시 한 칸 크기(m). 클수록 면이 크고 각진다.")]
    [Min(0.5f)] public float lowPolyCellSize = 2.5f;
    [Tooltip("언덕 쪽 꼭짓점을 가로로 흔드는 비율(칸 크기 대비). 격자 느낌을 줄인다. 마을 바닥은 흔들지 않는다.")]
    [Range(0f, 0.45f)] public float lowPolyJitter = 0.3f;
    [Tooltip("이 각도(도)보다 가파른 면은 경사면 색으로 칠한다.")]
    [Range(5f, 80f)] public float slopeAngle = 28f;

    [Header("나무")]
    [Tooltip("Terrain 트리 프로토타입으로 쓸 프리팹. 루트에 MeshRenderer 하나(또는 LODGroup)인 프리팹만 쓰고 나머지는 건너뛴다.")]
    public List<GameObject> treePrefabs = new List<GameObject>();
    [Tooltip("숲 띠 100㎡당 나무 수.")]
    [Min(0f)] public float treeDensity = 3f;
    [Tooltip("나무끼리 최소 간격(m).")]
    [Min(0.5f)] public float treeMinSpacing = 3.5f;
    [Tooltip("마을 영역(margin 포함) 바깥으로 나무를 띄우는 거리(m).")]
    [Min(0f)] public float treeInnerGap = 3f;
    [Tooltip("건물·구조물 Renderer 범위 주변 나무 제외 반경(m).")]
    [Min(0f)] public float structureClearance = 4f;
    [Tooltip("스폰·상호작용 지점 주변 나무 제외 반경(m).")]
    [Min(0f)] public float pointClearance = 6f;
    public Vector2 treeScaleRange = new Vector2(0.8f, 1.3f);
    [Tooltip("켜면 나무마다 충돌체를 만든다(로우폴리: LowPolySurface/TreeColliders, 원본 Terrain: Enable Tree Colliders). 끄면 나무를 통과한다.")]
    public bool treeColliders = false;

    [Header("랜덤")]
    public int seed = 12345;
}
