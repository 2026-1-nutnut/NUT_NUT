using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// TEMP: W2-3 둥지 외형 변화 준비.
// - 계층 정리(부모만 변경, 이름·컴포넌트·참조 유지): HouseShell_TEMP, Storage_TEMP/Visuals, Bed_TEMP 아래 InteractPoint_Bed·NestSpawn
// - 출구 지점 interactRadius 1.5 명시
// - 연기 파티클(HouseSmoke_TEMP, StorageSmoke_TEMP)과 임시 머티리얼
// - NestAppearanceController(참조와 기본 상태 값)
// 메뉴: NutNut > Town > Setup Nest Appearance (TEMP)
// 여러 번 실행해도 결과가 같다. 기본 상태 값은 외형이 레벨 0(크기 1)일 때만 다시 읽는다. 실행 후 씬을 저장한다.
public static class NestAppearanceSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string SmokeMaterialPath = "Assets/_Project/Data/Nest/NestSmoke_TEMP.mat";
    private const string UrpParticleMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    private const float ExitInteractRadius = 1.5f;

    [MenuItem("NutNut/Town/Setup Nest Appearance (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[NestAppearanceSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[NestAppearanceSetup_TEMP] Play 중에는 실행하지 않습니다.");
            return;
        }

        GameObject interiorObject = GameObject.Find("NestInterior_TEMP");
        GameObject workbenchObject = GameObject.Find("Workbench_TEMP");
        GameObject renovationObject = GameObject.Find("RenovationController");
        if (interiorObject == null || workbenchObject == null || renovationObject == null)
        {
            Debug.LogError("[NestAppearanceSetup_TEMP] NestInterior_TEMP, Workbench_TEMP, RenovationController 중 없는 것이 있습니다. Setup Nest Room / Setup Renovation을 먼저 실행하세요.");
            return;
        }

        Transform interior = interiorObject.transform;
        Transform bed = interior.Find("Bed_TEMP");
        Transform storage = interior.Find("Storage_TEMP");
        if (bed == null || storage == null)
        {
            Debug.LogError("[NestAppearanceSetup_TEMP] Bed_TEMP 또는 Storage_TEMP가 없습니다.");
            return;
        }

        // ───────── 계층 정리 ─────────
        Transform shell = EnsureChild(interior, "HouseShell_TEMP");
        foreach (string objectName in new[] { "Visual_Floor_TEMP", "Walls_TEMP", "Visual_ExitDoor_TEMP", "Roof_TEMP", "InteractPoint_NestExit" })
        {
            Reparent(FindDeep(interior, objectName), shell);
        }

        Transform visuals = EnsureChild(storage, "Visuals");
        Reparent(FindDeep(storage, "Visual_Body_TEMP"), visuals);
        Reparent(FindDeep(storage, "Visual_Front_TEMP"), visuals);

        Reparent(FindDeep(interior, "InteractPoint_Bed"), bed);
        Reparent(FindDeep(interior, "NestSpawn"), bed);

        Transform exitPoint = FindDeep(interior, "InteractPoint_NestExit");
        if (exitPoint != null)
        {
            var exitSo = new SerializedObject(exitPoint.GetComponent<TownInteractable>());
            exitSo.FindProperty("interactRadius").floatValue = ExitInteractRadius;
            exitSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────── 연기 ─────────
        Material smokeMaterial = EnsureSmokeMaterial();
        ParticleSystem houseSmoke = EnsureSmoke(interior, "HouseSmoke_TEMP", smokeMaterial, true);
        ParticleSystem storageSmoke = EnsureSmoke(storage, "StorageSmoke_TEMP", smokeMaterial, false);

        // ───────── 컨트롤러 ─────────
        GameObject controllerObject = GameObject.Find("NestAppearanceController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("NestAppearanceController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create NestAppearanceController");
        }

        NestAppearanceController controller = controllerObject.GetComponent<NestAppearanceController>();
        if (controller == null)
        {
            controller = controllerObject.AddComponent<NestAppearanceController>();
        }

        Transform workbench = workbenchObject.transform;
        Transform workbenchPoint = workbench.Find("InteractPoint_Workbench");
        var roofZone = interiorObject.GetComponent<RoofHideZone_TEMP>();
        GameObject playerObject = GameObject.Find("TownPlayer_TEMP");

        var so = new SerializedObject(controller);
        so.FindProperty("houseShell").objectReferenceValue = shell;
        so.FindProperty("bed").objectReferenceValue = bed;
        so.FindProperty("storage").objectReferenceValue = storage;
        so.FindProperty("storageVisuals").objectReferenceValue = visuals;
        so.FindProperty("workbench").objectReferenceValue = workbench;
        so.FindProperty("workbenchPoint").objectReferenceValue = workbenchPoint;
        so.FindProperty("roofHideZone").objectReferenceValue = roofZone;
        so.FindProperty("houseSmoke").objectReferenceValue = houseSmoke;
        so.FindProperty("storageSmoke").objectReferenceValue = storageSmoke;
        so.FindProperty("player").objectReferenceValue = playerObject != null ? playerObject.GetComponent<TownPlayerTemp>() : null;
        so.FindProperty("renovation").objectReferenceValue = renovationObject.GetComponent<RenovationController>();

        bool atBase = Approximately(shell.localScale, Vector3.one) && Approximately(visuals.localScale, Vector3.one);
        if (atBase)
        {
            CaptureBaseline(so, interior, shell, bed, storage, visuals, workbench, roofZone);
        }
        else
        {
            Debug.LogWarning("[NestAppearanceSetup_TEMP] 외형이 기본 크기가 아니어서 기본 상태 값은 다시 읽지 않았습니다.");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[NestAppearanceSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    // 레벨 0 배치에서 벽 간격·가구 크기를 읽는다. NestAppearanceController가 이 값으로 다시 배치한다.
    private static void CaptureBaseline(SerializedObject so, Transform interior, Transform shell, Transform bed, Transform storage,
        Transform visuals, Transform workbench, RoofHideZone_TEMP roofZone)
    {
        // 벽 조각: 로컬 위치가 벽 두께 중심, 로컬 Z가 두께 방향.
        Transform walls = shell.Find("Walls_TEMP");
        Transform wall = walls != null && walls.childCount > 0 ? walls.GetChild(0) : null;
        float innerRadius = wall != null
            ? new Vector2(wall.localPosition.x, wall.localPosition.z).magnitude - wall.localScale.z * 0.5f
            : 6f;

        Vector3 storagePos = storage.localPosition;
        Vector3 dir = new Vector3(storagePos.x, 0f, storagePos.z).normalized;

        Transform bedBody = bed.Find("Visual_Body_TEMP");
        float bedHalfDepth = bedBody != null ? bedBody.localScale.z * 0.5f : 1f;
        float bedDistance = new Vector2(bed.localPosition.x, bed.localPosition.z).magnitude;

        Transform storageBody = visuals.Find("Visual_Body_TEMP");
        Vector3 storageSize = storageBody != null ? storageBody.localScale : new Vector3(1.6f, 1.5f, 1f);
        float storageDistance = new Vector2(storagePos.x, storagePos.z).magnitude;

        Transform benchBody = workbench.Find("Visual_Body_TEMP");
        Vector3 benchSize = benchBody != null ? benchBody.localScale : new Vector3(1.4f, 1f, 0.8f);
        Vector3 benchPos = workbench.localPosition;
        benchPos.y = 0f;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        float sideOffset = Vector3.Dot(benchPos, side);
        float benchBound = new Vector2(benchSize.x, benchSize.z).magnitude * 0.5f;

        so.FindProperty("baseInnerRadius").floatValue = innerRadius;
        so.FindProperty("baseRoofHideRadius").floatValue = roofZone != null ? roofZone.Radius : innerRadius + 0.5f;
        so.FindProperty("storageDirection").vector3Value = dir;
        so.FindProperty("bedWallGap").floatValue = innerRadius - bedDistance - bedHalfDepth;
        so.FindProperty("bedHalfDepth").floatValue = bedHalfDepth;
        so.FindProperty("storageWallGap").floatValue = innerRadius - storageDistance - storageSize.z * 0.5f;
        so.FindProperty("storageHalfDepth").floatValue = storageSize.z * 0.5f;
        so.FindProperty("storageHalfWidth").floatValue = storageSize.x * 0.5f;
        so.FindProperty("storageBodySize").vector3Value = storageSize;
        so.FindProperty("workbenchWallGap").floatValue = innerRadius - benchPos.magnitude - benchSize.z * 0.5f;
        so.FindProperty("workbenchHalfDepth").floatValue = benchSize.z * 0.5f;
        so.FindProperty("workbenchBoundRadius").floatValue = benchBound;
        so.FindProperty("workbenchSideClearance").floatValue = Mathf.Abs(sideOffset) - storageSize.x * 0.5f - benchBound;
        so.FindProperty("workbenchSideSign").floatValue = sideOffset >= 0f ? 1f : -1f;

        GameObject roomObject = GameObject.Find("NestRoomController");
        NestRoomController room = roomObject != null ? roomObject.GetComponent<NestRoomController>() : null;
        if (room != null)
        {
            so.FindProperty("standHeight").floatValue = new SerializedObject(room).FindProperty("standHeight").floatValue;
        }
    }

    // ───────── 연기 ─────────

    private static Material EnsureSmokeMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);
        if (material != null)
        {
            return material;
        }

        // URP 기본 파티클 머티리얼(Particles/Unlit, 알파 블렌드, 내장 파티클 텍스처)을 복사해 임시로 쓴다.
        if (!AssetDatabase.CopyAsset(UrpParticleMaterialPath, SmokeMaterialPath))
        {
            Debug.LogWarning("[NestAppearanceSetup_TEMP] URP ParticlesUnlit 머티리얼을 복사하지 못했습니다.");
            return null;
        }

        material = AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", Color.white);
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static ParticleSystem EnsureSmoke(Transform parent, string objectName, Material material, bool ring)
    {
        Transform existing = parent.Find(objectName);
        GameObject go;
        ParticleSystem system;
        if (existing != null)
        {
            go = existing.gameObject;
            system = go.GetComponent<ParticleSystem>();
            if (system == null)
            {
                system = go.AddComponent<ParticleSystem>();
            }
        }
        else
        {
            go = new GameObject(objectName);
            Undo.RegisterCreatedObjectUndo(go, $"Create {objectName}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            system = go.AddComponent<ParticleSystem>();
        }

        // 이미 있어도 설정을 다시 적용한다(여러 번 실행해도 결과가 같다).
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        main.startColor = new Color(0.93f, 0.93f, 0.9f, 0.8f);
        main.gravityModifier = 0f;
        main.maxParticles = 100;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.stopAction = ParticleSystemStopAction.None;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.randomDirectionAmount = 0.3f;
        if (ring)
        {
            // 집 가장자리 링: 원 테두리(두께 0)에서 발생. 원을 XZ 평면에 눕힌다.
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5.4f;
            shape.radiusThickness = 0f;
            shape.rotation = new Vector3(90f, 0f, 0f);
        }
        else
        {
            // 창고를 감싸는 상자.
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2f, 1.5f, 1.4f);
            shape.position = new Vector3(0f, 0.75f, 0f);
        }

        // 천천히 위로 떠오른다.
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        // x, y, z 곡선은 같은 모드(두 상수 사이 무작위)여야 한다.
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // 커지며 점점 투명해진다.
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 1.6f));

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        return system;
    }

    // ───────── 헬퍼 ─────────

    private static Transform EnsureChild(Transform parent, string objectName)
    {
        Transform child = parent.Find(objectName);
        if (child != null)
        {
            return child;
        }

        var go = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(go, $"Create {objectName}");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    // 월드 위치·방향을 유지한 채 부모만 바꾼다.
    private static void Reparent(Transform child, Transform parent)
    {
        if (child == null || parent == null)
        {
            return;
        }

        if (child.parent != parent)
        {
            Undo.SetTransformParent(child, parent, true, $"Reparent {child.name}");
        }

        Snap(child);
    }

    // 부모를 바꾸며 생긴 부동소수 오차(1.6000001, -0 등)를 정리한다. 위치·크기 0.0001, 회전 0.01도 단위.
    private static void Snap(Transform t)
    {
        t.localPosition = Round(t.localPosition, 10000f);
        t.localScale = Round(t.localScale, 10000f);
        Vector3 euler = Round(t.localRotation.eulerAngles, 100f);
        t.localRotation = Quaternion.Euler(Wrap(euler.x), Wrap(euler.y), Wrap(euler.z));
    }

    private static float Wrap(float angle) => angle >= 360f ? angle - 360f : angle;

    private static Vector3 Round(Vector3 v, float precision)
    {
        return new Vector3(
            Mathf.Round(v.x * precision) / precision + 0f,
            Mathf.Round(v.y * precision) / precision + 0f,
            Mathf.Round(v.z * precision) / precision + 0f);
    }

    private static Transform FindDeep(Transform parent, string objectName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child != parent && child.name == objectName)
            {
                return child;
            }
        }

        return null;
    }

    private static bool Approximately(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-6f;
}
