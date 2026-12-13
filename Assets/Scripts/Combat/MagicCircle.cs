using UnityEngine;

public class MagicCircle : MonoBehaviour
{
    private const float OpenTime = 0.25f, CloseTime = 0.2f;

    private static Material outerMat, innerMat;
    private Transform outer, inner;
    private float size, openedAt, closedAt = -1f;
    private Color color;

    public static MagicCircle Create(float diameter, Color color, Shader shader)
    {
        var go = new GameObject("Magic Circle");
        var c = go.AddComponent<MagicCircle>();
        c.Build(diameter, color, shader);
        return c;
    }

    private void Build(float diameter, Color c, Shader shader)
    {
        size = diameter;
        color = c;
        openedAt = Time.time;
        if (outerMat == null) outerMat = MakeMaterial(shader, OuterTexture(256), "Magic Circle Outer");
        if (innerMat == null) innerMat = MakeMaterial(shader, InnerTexture(256), "Magic Circle Inner");
        outer = MakeQuad("Outer", outerMat, color);
        inner = MakeQuad("Inner", innerMat, color * 1.2f);
        Apply(0f);
    }

    private Transform MakeQuad(string name, Material mat, Color tint)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(transform, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", tint);
        r.SetPropertyBlock(block);
        return q.transform;
    }

    public void SetPose(Vector3 position, Vector3 forward)
    {
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
    }

    public void Close()
    {
        if (closedAt < 0f) closedAt = Time.time;
    }

    private float autoCloseAt = -1f;

    public MagicCircle CloseAfter(float seconds)
    {
        autoCloseAt = Time.time + seconds;
        return this;
    }

    private void LateUpdate()
    {
        if (autoCloseAt >= 0f && Time.time >= autoCloseAt) Close();
        float open = Mathf.SmoothStep(0f, 1f, (Time.time - openedAt) / OpenTime);
        float close = closedAt < 0f ? 1f : 1f - Mathf.Clamp01((Time.time - closedAt) / CloseTime);
        if (close <= 0f) { Destroy(gameObject); return; }
        Apply(open * close);
    }

    private void Apply(float k)
    {
        float pop = 1f + 0.15f * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);
        float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 9f);
        outer.localScale = Vector3.one * size * k * pop * pulse;
        inner.localScale = Vector3.one * size * 0.62f * k * pop;
        outer.localRotation = Quaternion.Euler(0f, 0f, Time.time * 60f);
        inner.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 110f);
    }

    private static Material MakeMaterial(Shader shader, Texture2D tex, string name)
    {
        Material glow = MagicFx.GlowMaterial(shader);
        if (glow == null) return null;
        var m = new Material(glow) { name = name };
        m.SetTexture("_BaseMap", tex);
        return m;
    }

    private static float Line(float d, float width) => Mathf.Clamp01(1f - Mathf.Abs(d) / width);

    private static Texture2D OuterTexture(int n)
    {
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x - c) / c, dy = (y - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            float a = Line(r - 0.95f, 0.025f) + Line(r - 0.78f, 0.02f) + 0.6f * Line(r - 0.70f, 0.012f);
            if (r > 0.80f && r < 0.93f)
            {
                float seg = (ang / (Mathf.PI * 2f) + 0.5f) * 24f;
                int id = Mathf.FloorToInt(seg);
                float u = seg - id;
                float v = (r - 0.80f) / 0.13f;
                int h = (id * 7919) % 5;
                float g = Line(u - 0.5f, 0.06f) * (h != 3 ? 1f : 0f);
                g += Line(u - 0.5f - (v - 0.5f) * (h % 2 == 0 ? 0.6f : -0.6f), 0.06f) * (h > 1 ? 1f : 0f);
                g += Line(v - (h % 3 == 0 ? 0.75f : 0.3f), 0.08f) * Line(u - 0.5f, 0.25f);
                a += Mathf.Clamp01(g) * Line(v - 0.5f, 0.45f);
            }
            a += 0.15f * Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.12f);
            a = Mathf.Clamp01(a) * (r < 1f ? 1f : 0f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        return Finish(px, n, "Magic Circle Outer");
    }

    private static Texture2D InnerTexture(int n)
    {
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        var pts = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float t = Mathf.PI * 2f * i / 6f + Mathf.PI / 2f;
            pts[i] = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 0.92f;
        }
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            var p = new Vector2((x - c) / c, (y - c) / c);
            float r = p.magnitude;
            float a = Line(r - 0.95f, 0.03f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 a0 = pts[i], a1 = pts[(i + 2) % 6];
                a += Line(DistToSegment(p, a0, a1), 0.022f);
            }
            a += Line(r - 0.35f, 0.02f);
            a += 0.6f * Mathf.Pow(Mathf.Clamp01(1f - r / 0.3f), 2f);
            a = Mathf.Clamp01(a) * (r < 1f ? 1f : 0f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        return Finish(px, n, "Magic Circle Inner");
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * t)).magnitude;
    }

    private static Texture2D Finish(Color32[] px, int n, string name)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }
}
