using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// TEMP: 03_Settlement 씬에 마을 기반(캡슐 플레이어, 쿼터뷰 카메라, 상호작용 지점, 안내 문구)을 한 번에 배치한다.
// 메뉴: NutNut > Town > Setup Town Foundation (TEMP)
// 여러 번 실행해도 이미 있는 것은 다시 만들지 않는다. 실행 후 씬을 저장(Ctrl+S)하고 커밋한다.
// Step 3이 안정화되면 지워도 된다.
public static class TownSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string PlayerName = "TownPlayer_TEMP";
    private const string HudName = "TownPromptHud_TEMP";

    private static readonly string[][] InteractPoints =
    {
        new[] { "InteractPoint_Shop", "Shop" },
        new[] { "InteractPoint_Nest", "Nest" },
        new[] { "InteractPoint_Rent", "Rent" },
    };

    [MenuItem("NutNut/Town/Setup Town Foundation (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("Town Setup", $"{SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})", "확인");
            return;
        }

        GameObject spawn = GameObject.Find("PlayerSpawn");
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            // MainCamera 태그가 없는 경우를 대비해 이름으로도 찾는다.
            GameObject cameraObject = GameObject.Find("Main Camera");
            if (cameraObject != null)
            {
                mainCamera = cameraObject.GetComponent<Camera>();
            }
        }

        if (spawn == null || mainCamera == null)
        {
            EditorUtility.DisplayDialog("Town Setup", "PlayerSpawn 또는 Main Camera를 찾지 못했습니다.", "확인");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        GameObject player = GameObject.Find(PlayerName);
        if (player == null)
        {
            player = CreatePlayer(spawn.transform.position);
        }

        var interactor = EnsureComponent<TownInteractor>(player);
        var pickup = new SerializedObject(EnsureComponent<PlayerInteractor>(player));
        pickup.FindProperty("externalInput").boolValue = true;
        pickup.FindProperty("interactRadius").floatValue = 2f;
        pickup.FindProperty("showDebugPrompt").boolValue = false;
        pickup.ApplyModifiedProperties();
        SetReference(interactor, "itemPickup", pickup.targetObject);

        var movement = EnsureComponent<TownPlayerTemp>(player);
        SetReference(movement, "cameraTransform", mainCamera.transform);

        var townCamera = EnsureComponent<TownCamera>(mainCamera.gameObject);
        SetReference(townCamera, "target", player.transform);

        foreach (string[] point in InteractPoints)
        {
            GameObject pointObject = GameObject.Find(point[0]);
            if (pointObject == null)
            {
                Debug.LogWarning($"[TownSetup] {point[0]} 오브젝트를 찾지 못했습니다.");
                continue;
            }

            var interactable = EnsureComponent<TownInteractable>(pointObject);
            var serialized = new SerializedObject(interactable);
            serialized.FindProperty("label").stringValue = point[1];
            serialized.ApplyModifiedProperties();
        }

        GameObject hud = GameObject.Find(HudName);
        if (hud == null)
        {
            hud = new GameObject(HudName);
            Undo.RegisterCreatedObjectUndo(hud, "Create " + HudName);
        }

        var hudComponent = EnsureComponent<TownPromptHud_TEMP>(hud);
        SetReference(hudComponent, "interactor", interactor);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[TownSetup] 마을 기반 배치를 마쳤습니다. 씬을 저장(Ctrl+S)한 뒤 Play로 확인하세요.");
    }

    private static GameObject CreatePlayer(Vector3 spawnPosition)
    {
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = PlayerName;
        Undo.RegisterCreatedObjectUndo(player, "Create " + PlayerName);

        // 기본 CapsuleCollider는 CharacterController와 겹치므로 제거한다.
        Collider capsuleCollider = player.GetComponent<Collider>();
        if (capsuleCollider != null)
        {
            Object.DestroyImmediate(capsuleCollider);
        }

        var controller = player.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.5f;
        controller.center = Vector3.zero;

        // 바닥에 박히지 않도록 살짝 위에서 시작한다.
        player.transform.position = spawnPosition + Vector3.up * 1.05f;
        return player;
    }

    private static T EnsureComponent<T>(GameObject target) where T : Component
    {
        var existing = target.GetComponent<T>();
        return existing != null ? existing : Undo.AddComponent<T>(target);
    }

    private static void SetReference(Object component, string fieldName, Object value)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogWarning($"[TownSetup] {component.GetType().Name}.{fieldName} 필드를 찾지 못했습니다.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }
}
