using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// TEMP: 03_Settlement에 창고 상호작용 지점(InteractPoint_Storage), 창고 화면(StorageCanvas_TEMP + StorageView_TEMP),
// StorageController를 만든다. 화면의 고정 UI는 StorageView_TEMP.BuildLayout이 만든다(UGUI 코드는 뷰 파일에만 둔다).
// 메뉴: NutNut > Town > Setup Storage (TEMP)
// 여러 번 실행해도 결과가 같다(이미 있으면 다시 만들지 않고 참조만 다시 연결한다). 실행 후 씬을 저장한다.
public static class StorageSceneSetup_TEMP
{
    private const string SceneName = "03_Settlement";
    private const string FontPath = "Assets/_Project/Prefabs/UI/Art/Fonts/Jua-Regular.ttf";
    private const string StorageUpgradePath = "Assets/_Project/Data/Nest/NestUpgrade_StorageExpand_TEMP.asset";
    private const float InteractDistance = 1.8f;
    private const float InteractRadius = 1.5f;

    [MenuItem("NutNut/Town/Setup Storage (TEMP)")]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogError($"[StorageSetup_TEMP] {SceneName} 씬을 연 상태에서 실행하세요. (현재: {scene.name})");
            return;
        }

        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[StorageSetup_TEMP] Play 중에는 실행하지 않습니다.");
            return;
        }

        GameObject interior = GameObject.Find("NestInterior_TEMP");
        Transform storage = interior != null ? interior.transform.Find("Storage_TEMP") : null;
        if (storage == null)
        {
            Debug.LogError("[StorageSetup_TEMP] NestInterior_TEMP/Storage_TEMP가 없습니다. Setup Nest Room / Setup Nest Appearance를 먼저 실행하세요.");
            return;
        }

        TownInteractable point = EnsureInteractPoint(storage);
        StorageView_TEMP view = EnsureCanvas();

        GameObject controllerObject = GameObject.Find("StorageController");
        if (controllerObject == null)
        {
            controllerObject = new GameObject("StorageController");
            Undo.RegisterCreatedObjectUndo(controllerObject, "Create StorageController");
        }

        StorageController controller = controllerObject.GetComponent<StorageController>();
        if (controller == null)
        {
            controller = controllerObject.AddComponent<StorageController>();
        }

        var so = new SerializedObject(controller);
        so.FindProperty("storageUpgrade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NestUpgradeData>(StorageUpgradePath);
        so.FindProperty("view").objectReferenceValue = view;
        so.FindProperty("storagePoint").objectReferenceValue = point;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[StorageSetup_TEMP] 완료. 씬을 저장하세요.");
    }

    // Storage_TEMP 루트(크기 1)의 자식. Visuals가 커져도 지점은 커지지 않는다.
    private static TownInteractable EnsureInteractPoint(Transform storage)
    {
        Transform point = storage.Find("InteractPoint_Storage");
        if (point == null)
        {
            var go = new GameObject("InteractPoint_Storage");
            Undo.RegisterCreatedObjectUndo(go, "Create InteractPoint_Storage");
            point = go.transform;
            point.SetParent(storage, false);
            point.localPosition = new Vector3(0f, 0f, InteractDistance); // 창고 정면(forward) 앞
            point.localRotation = Quaternion.identity;
            point.localScale = Vector3.one;
        }

        SphereCollider sphere = point.GetComponent<SphereCollider>();
        if (sphere == null)
        {
            sphere = point.gameObject.AddComponent<SphereCollider>();
        }

        sphere.isTrigger = true;
        sphere.radius = InteractRadius;

        TownInteractable interactable = point.GetComponent<TownInteractable>();
        if (interactable == null)
        {
            interactable = point.gameObject.AddComponent<TownInteractable>();
        }

        var so = new SerializedObject(interactable);
        so.FindProperty("label").stringValue = "Storage";
        so.FindProperty("interactRadius").floatValue = InteractRadius;
        so.ApplyModifiedPropertiesWithoutUndo();
        return interactable;
    }

    private static StorageView_TEMP EnsureCanvas()
    {
        GameObject canvasObject = GameObject.Find("StorageCanvas_TEMP");
        if (canvasObject == null)
        {
            canvasObject = new GameObject("StorageCanvas_TEMP", typeof(RectTransform), typeof(Canvas));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create StorageCanvas_TEMP");
            canvasObject.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 13; // 상점 10, 개조 12, 이정표 15, 인벤토리 20, 디버그 100, 취침 200
        }

        StorageView_TEMP view = canvasObject.GetComponent<StorageView_TEMP>();
        if (view == null)
        {
            view = canvasObject.AddComponent<StorageView_TEMP>();
        }

        view.BuildLayout(AssetDatabase.LoadAssetAtPath<Font>(FontPath));
        EditorUtility.SetDirty(view);
        return view;
    }
}
