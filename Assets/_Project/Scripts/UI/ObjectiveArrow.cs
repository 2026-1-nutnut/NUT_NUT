using System;
using UnityEngine;
using UnityEngine.UI;

// Screen-space marker. Its canvas follows the lifetime of the current scene's objective provider.
[RequireComponent(typeof(CanvasRenderer))]
[DefaultExecutionOrder(1000)]
public sealed class ObjectiveArrow : MaskableGraphic
{
    private Transform player;
    private Func<Vector3?> resolve;
    private Canvas overlay;
    private static readonly Vector2[] Arrowhead =
    {
        new Vector2(19, 0), new Vector2(-16, 17), new Vector2(-7, 0), new Vector2(-16, -17)
    };

    internal static void Create(Transform owner, Transform player, Func<Vector3?> resolve)
    {
        var root = new GameObject("Objective guide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(owner, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var marker = new GameObject("Direction", typeof(RectTransform), typeof(CanvasRenderer), typeof(ObjectiveArrow));
        marker.transform.SetParent(root.transform, false);
        var arrow = marker.GetComponent<ObjectiveArrow>();
        arrow.overlay = canvas;
        arrow.player = player;
        arrow.resolve = resolve;
        arrow.rectTransform.sizeDelta = new Vector2(80, 80);
        arrow.rectTransform.localScale = Vector3.one * .70f;
        arrow.raycastTarget = false;
        arrow.canvasRenderer.SetAlpha(0);
    }

    private void LateUpdate()
    {
        var camera = Camera.main;
        bool canGuide = player != null && camera != null && Time.timeScale > 0 &&
            !SceneLoadingScreen.IsVisible && !TitleScreenFade.IsActive &&
            !SettingsController.IsOpen && !TownInputLock.IsLocked;
        Vector3? target = canGuide ? resolve?.Invoke() : null;
        if (!target.HasValue)
        {
            canvasRenderer.SetAlpha(0);
            return;
        }

        Vector3 anchor = camera.WorldToScreenPoint(player.position);
        if (anchor.z <= 0f)
        {
            canvasRenderer.SetAlpha(0);
            return;
        }

        Vector3 delta = target.Value - player.position;
        Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        Vector2 bearing = new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, forward)).normalized;
        if (bearing == Vector2.zero) bearing = Vector2.up;

        float phase = Mathf.Repeat(Time.time, 1.55f);
        float bounce = Hop(phase, .32f) + .4f * Hop(phase - .32f, .24f);
        var parent = (RectTransform)overlay.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, anchor, null, out var center);
        rectTransform.anchoredPosition = center + bearing * (124f + 5f * bounce);
        rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(bearing.y, bearing.x) * Mathf.Rad2Deg);
        canvasRenderer.SetAlpha(1);
    }

    private static float Hop(float elapsed, float duration)
    {
        float wave = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / duration));
        return wave * wave;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        foreach (Vector2 point in Arrowhead)
            mesh.AddVert(point, Color.white, Vector2.zero);
        mesh.AddTriangle(0, 1, 2);
        mesh.AddTriangle(0, 2, 3);

        // Offset each edge along its outward normal. Their intersections preserve the V-shaped notch.
        const int rings = 16;
        int count = Arrowhead.Length;
        for (int ring = 1; ring <= rings; ring++)
        {
            float distance = ring * .5f;
            float alpha = .46f * Mathf.Exp(-distance * distance / 15f) * (1f - distance / 8f);
            for (int i = 0; i < count; i++)
            {
                Vector2 point = Arrowhead[i];
                Vector2 incoming = (point - Arrowhead[(i + count - 1) % count]).normalized;
                Vector2 outgoing = (Arrowhead[(i + 1) % count] - point).normalized;
                Vector2 sum = incoming + outgoing;
                Vector2 offset = new Vector2(sum.y, -sum.x) / (1f + Vector2.Dot(incoming, outgoing));
                mesh.AddVert(point + distance * offset, new Color(1, 1, 1, alpha), Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int a = (ring - 1) * count + i;
                int b = (ring - 1) * count + (i + 1) % count;
                mesh.AddTriangle(a, a + count, b);
                mesh.AddTriangle(b, a + count, b + count);
            }
        }
    }
}
