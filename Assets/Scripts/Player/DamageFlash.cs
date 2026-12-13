using UnityEngine;
using UnityEngine.UI;

public class DamageFlash : MonoBehaviour
{
    private static DamageFlash instance;
    private RawImage image;
    private float alpha, fadeSpeed = 1.6f;
    private float danger, dangerShown;

    public static void Show(float strength, bool lowHealth)
    {
        if (instance == null) instance = Build();
        instance.alpha = Mathf.Max(instance.alpha, Mathf.Clamp01(strength + (lowHealth ? 0.15f : 0f)));
        instance.fadeSpeed = lowHealth ? 0.9f : 1.6f;
        instance.enabled = true;
    }

    public static void SetDanger(float level)
    {
        level = Mathf.Clamp01(level);
        if (instance == null) { if (level <= 0f) return; instance = Build(); }
        instance.danger = level;
        instance.enabled = true;
    }

    private static DamageFlash Build()
    {
        var go = new GameObject("Damage Flash");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;
        var flash = go.AddComponent<DamageFlash>();

        var img = new GameObject("Vignette").AddComponent<RawImage>();
        img.transform.SetParent(go.transform, false);
        img.raycastTarget = false;
        img.texture = VignetteTexture(256);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.color = new Color(1f, 0.08f, 0.05f, 0f);
        flash.image = img;
        return flash;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        alpha = Mathf.MoveTowards(alpha, 0f, fadeSpeed * dt);
        float throb = 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 28f) * alpha;

        dangerShown = Mathf.MoveTowards(dangerShown, danger, dt * 1.5f);
        float beat = 0f;
        if (dangerShown > 0f)
        {
            float bpm = Mathf.Lerp(70f, 140f, dangerShown);
            float p = Mathf.Repeat(Time.unscaledTime * bpm / 60f, 1f);
            beat = Mathf.Max(Pulse(p, 0.0f, 0.12f), 0.7f * Pulse(p, 0.2f, 0.12f));
            beat = dangerShown * (Mathf.Lerp(0.3f, 0.55f, dangerShown) + Mathf.Lerp(0.15f, 0.35f, dangerShown) * beat);
        }

        image.color = new Color(1f, 0.08f, 0.05f, Mathf.Clamp01(Mathf.Max(alpha * throb, beat)));
        if (alpha <= 0f && dangerShown <= 0f && danger <= 0f) enabled = false;
    }

    private static float Pulse(float p, float at, float width)
    {
        float x = (p - at) / width;
        return x < 0f || x > 1f ? 0f : Mathf.Sin(x * Mathf.PI);
    }

    private static Texture2D VignetteTexture(int n)
    {
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = Mathf.Abs(x - c) / c, dy = Mathf.Abs(y - c) / c;
            float d = Mathf.Pow(Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 4f), 0.25f);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.02f, d));
            px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
        }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Damage Vignette", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
