using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ItemPickupPileBuilder_TEMP
{
    private const string ScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity";
    private const int Stock = 50;

    private sealed class Plan
    {
        public WorldItem Item;
        public WorldItem Source;
        public ItemPickupPile_TEMP Pile;
    }

    [MenuItem("NutNut/TEMP/Set Workshop Pickup Piles To 50")]
    public static void Rebuild() => Build();

    public static object Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before placing pickup piles.");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open Sandbox_Items before placing pickup piles.");

        // Validate every reference before touching the scene hierarchy.
        var plans = new List<Plan>();
        var ids = new HashSet<string>();
        var usedPiles = new HashSet<ItemPickupPile_TEMP>();
        foreach (var item in UnityEngine.Object.FindObjectsByType<WorldItem>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.gameObject.scene != scene) continue;
            if (item.Item == null || string.IsNullOrEmpty(item.Item.id) || !ids.Add(item.Item.id))
                throw new InvalidOperationException("Missing/duplicate workshop item ID: " + item.name);
            var sourceObject = PrefabUtility.GetCorrespondingObjectFromOriginalSource(item.gameObject);
            var source = sourceObject != null ? sourceObject.GetComponent<WorldItem>() : null;
            if (source == null || !PrefabUtility.IsPartOfPrefabAsset(source) || source.Item != item.Item)
                throw new InvalidOperationException("Missing matching WorldItem prefab: " + item.name);
            var pile = item.GetComponentInParent<ItemPickupPile_TEMP>();
            if (pile != null && (!usedPiles.Add(pile) || pile.Preview != item))
                throw new InvalidOperationException("Pile contains unexpected preview items: " + pile.name);
            plans.Add(new Plan { Item = item, Source = source, Pile = pile });
        }
        if (plans.Count == 0) throw new InvalidOperationException("No workshop items found.");
        foreach (var pile in UnityEngine.Object.FindObjectsByType<ItemPickupPile_TEMP>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (pile.gameObject.scene == scene && !usedPiles.Contains(pile))
                throw new InvalidOperationException("Pile has no matching preview: " + pile.name);

        PlayerInteractor interactor = null;
        foreach (var candidate in UnityEngine.Object.FindObjectsByType<PlayerInteractor>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene != scene) continue;
            if (interactor != null) throw new InvalidOperationException("Multiple workshop interactors found.");
            interactor = candidate;
        }
        if (interactor == null) throw new InvalidOperationException("Workshop interactor is missing.");

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Place workshop pickup piles");
        foreach (var plan in plans)
        {
            var preview = plan.Item.transform;
            var pile = plan.Pile;
            if (pile == null)
            {
                var wrapper = new GameObject("Pile_" + plan.Item.Item.id + "_TEMP");
                Undo.RegisterCreatedObjectUndo(wrapper, "Create pickup pile");
                wrapper.transform.SetParent(preview.parent, false);
                wrapper.transform.SetPositionAndRotation(preview.position, preview.rotation);
                Undo.SetTransformParent(preview, wrapper.transform, "Group workshop item");
                pile = Undo.AddComponent<ItemPickupPile_TEMP>(wrapper);
                PrefabUtility.RecordPrefabInstancePropertyModifications(preview);
            }
            Undo.RecordObject(pile, "Configure pickup stock");
            var settings = new SerializedObject(pile);
            settings.FindProperty("totalCount").intValue = Stock;
            settings.FindProperty("remaining").intValue = Stock;
            settings.FindProperty("worldPrefab").objectReferenceValue = plan.Source;
            settings.FindProperty("preview").objectReferenceValue = plan.Item;
            settings.FindProperty("interactor").objectReferenceValue = interactor;
            settings.FindProperty("spawnLocalPosition").vector3Value = preview.localPosition;
            settings.FindProperty("spawnLocalRotation").quaternionValue = preview.localRotation;
            settings.FindProperty("spawnLocalScale").vector3Value = preview.localScale;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pile);
        }
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Sandbox_Items.");
        return new { scene = scene.path, piles = plans.Count, countPerPile = Stock, totalStock = plans.Count * Stock };
    }
}
