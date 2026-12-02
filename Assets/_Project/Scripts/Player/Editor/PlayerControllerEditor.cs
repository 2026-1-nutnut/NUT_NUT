using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerController))]
public class PlayerControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.TextField("Current State", ((PlayerController)target).CurrentStateName);

        if (Application.isPlaying)
            Repaint();
    }
}
