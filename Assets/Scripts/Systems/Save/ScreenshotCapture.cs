using UnityEngine;

/// <summary>
/// Small save-slot picture of the game camera, without any UI: the camera is rendered once into
/// its own image, and overlay canvases and OnGUI (HUD, pause menu, loading screen) are never
/// part of a camera render. Post-processing is included.
/// </summary>
public static class ScreenshotCapture
{
    public const int Width = 320;
    public const int Height = 180;
    public const int JpgQuality = 75;

    /// <summary>JPG bytes of what <paramref name="camera"/> sees (Camera.main if null), or null.</summary>
    public static byte[] CaptureJpg(Camera camera = null)
    {
        if (camera == null)
        {
            camera = Camera.main;
        }
        if (camera == null)
        {
            Debug.LogWarning("ScreenshotCapture: no camera to capture; saving without a picture.");
            return null;
        }

        // sRGB target: the project renders in linear space; this gives the colours seen on screen.
        RenderTexture target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.Default, RenderTextureReadWrite.sRGB);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply(false);
            return picture.EncodeToJPG(JpgQuality);
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(picture);
        }
    }
}
