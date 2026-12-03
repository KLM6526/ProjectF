using System.IO;
using UnityEngine;
using UnityEngine.UI;

// The hidden Windows player has no presentable backbuffer. Render its real UI canvases with the world camera.
public static class GuardianUiCapture
{
    public static void Save(Camera camera, string path)
    {
        if (!camera) { Debug.LogError("QA screenshot needs a world camera"); return; }
        int width = Mathf.Max(32, Screen.width), height = Mathf.Max(32, Screen.height);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            int overlays=Read(camera,pixels);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Debug.Log($"[QA] UI shot saved {path} ({width} x {height}, {overlays} active canvases)");
        }
        finally { Object.Destroy(pixels); }
    }

    public static int Read(Camera camera,Texture2D pixels)
    {
        int width=pixels.width,height=pixels.height;
        var world = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        var all = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        var overlays = new System.Collections.Generic.List<(Canvas canvas, Camera savedCamera, float distance, int order)>();
        var uiCamera = new GameObject("QA overlay camera").AddComponent<Camera>();
        uiCamera.enabled = false;
        uiCamera.transform.position = Vector3.down * 800;
        uiCamera.nearClipPlane = .1f; uiCamera.farClipPlane = 5;
        uiCamera.clearFlags = CameraClearFlags.SolidColor;
        uiCamera.backgroundColor = Color.black;
        uiCamera.allowHDR = false;
        uiCamera.targetTexture = target;
        var background = new GameObject("QA world plate", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        background.renderMode = RenderMode.ScreenSpaceCamera;
        background.worldCamera = uiCamera;
        background.planeDistance = 3.5f;
        background.sortingOrder = -1200;
        var plate = new GameObject("World", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        plate.transform.SetParent(background.transform, false);
        plate.rectTransform.anchorMin = Vector2.zero;
        plate.rectTransform.anchorMax = Vector2.one;
        plate.rectTransform.offsetMin = plate.rectTransform.offsetMax = Vector2.zero;
        plate.texture = world;
        plate.raycastTarget = false;
        try
        {
            camera.targetTexture = world;
            camera.Render();
            // Compose all screen overlays against a flat world image. Geometry near the gameplay
            // camera must never occlude a HUD rendered in ScreenSpaceOverlay during normal play.
            foreach (var canvas in all)
            {
                if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                int order = canvas.sortingOrder;
                overlays.Add((canvas, canvas.worldCamera, canvas.planeDistance, order));
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1.3f + Mathf.Max(0, 15 - order) * .02f;
                canvas.sortingOrder = order;
            }
            Canvas.ForceUpdateCanvases();
            uiCamera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            return overlays.Count;
        }
        finally
        {
            foreach (var saved in overlays)
            {
                saved.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                saved.canvas.worldCamera = saved.savedCamera;
                saved.canvas.planeDistance = saved.distance;
                saved.canvas.sortingOrder = saved.order;
            }
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            uiCamera.targetTexture = null;
            background.gameObject.SetActive(false);
            Object.Destroy(background.gameObject);
            Object.Destroy(uiCamera.gameObject);
            Canvas.ForceUpdateCanvases();
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(world);
        }
    }
}
