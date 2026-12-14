using UnityEngine;

public static class CropCapture
{
    public const int Size = 224;

    // Call only after WaitForEndOfFrame, with overlay and buttons hidden.
    // Returns null if the checkpoint is off screen or too small.
    public static Texture2D Grab(Camera cam, Checkpoint cp)
    {
        Vector3 c = cam.WorldToScreenPoint(cp.transform.position);
        Vector3 e = cam.WorldToScreenPoint(
            cp.transform.position + cam.transform.right * cp.sizeMetres * 0.5f);
        float half = Vector2.Distance(c, e);
        if (c.z <= 0 || half < 32 || c.x - half < 0 || c.y - half < 0 ||
            c.x + half >= Screen.width || c.y + half >= Screen.height) return null;

        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        float scaleX = (float)shot.width / Screen.width;
        float scaleY = (float)shot.height / Screen.height;

        var crop = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        var px = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float sx = c.x - half + 2 * half * (x + 0.5f) / Size;
                float sy = c.y - half + 2 * half * (y + 0.5f) / Size;
                px[y * Size + x] = shot.GetPixelBilinear(
                    sx * scaleX / shot.width, sy * scaleY / shot.height);
            }
        crop.SetPixels32(px);
        crop.Apply();
        Object.Destroy(shot);
        return crop;
    }
}
