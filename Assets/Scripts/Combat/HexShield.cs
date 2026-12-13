using System.Collections.Generic;
using UnityEngine;

public class HexShield : MonoBehaviour
{
    private const float RingDelay = 0.05f, CellPopTime = 0.14f;
    private const float ShatterTime = 0.7f, FadeTime = 0.35f;

    private class Cell
    {
        public Transform t;
        public MeshRenderer r;
        public Vector3 home;
        public int ring;
        public float phase;
        public Vector3 velocity, spin;
    }

    private static Material cellMaterial;
    private readonly List<Cell> cells = new List<Cell>();
    private MaterialPropertyBlock block;
    private BoxCollider box;
    private Light glow;
    private Color color;
    private float cellScale, born, expireAt, endedAt = -1f;
    private int rings;
    private bool shattered;
    private Shader shader;

    public bool IsUp => endedAt < 0f;
    public Collider Collider => box;

    public static HexShield Create(Transform parent, Vector3 localPosition, float cellRadius, int rings,
                                   Color color, float lifetime, Shader shader)
    {
        var go = new GameObject("Hex Shield");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        var s = go.AddComponent<HexShield>();
        s.Build(cellRadius, rings, color, lifetime, shader);
        return s;
    }

    private void Build(float cellRadius, int ringCount, Color c, float lifetime, Shader sh)
    {
        color = c;
        rings = ringCount;
        shader = sh;
        born = Time.time;
        expireAt = Time.time + lifetime;
        block = new MaterialPropertyBlock();
        cellScale = cellRadius * 2f * 0.97f;
        if (cellMaterial == null) cellMaterial = MakeMaterial(sh);

        float sqrt3 = Mathf.Sqrt(3f);
        for (int q = -rings; q <= rings; q++)
        for (int r = -rings; r <= rings; r++)
        {
            int s = -q - r;
            if (Mathf.Abs(s) > rings) continue;
            var cell = new Cell
            {
                home = new Vector3(cellRadius * sqrt3 * (q + r * 0.5f), cellRadius * 1.5f * r, 0f),
                ring = Mathf.Max(Mathf.Abs(q), Mathf.Max(Mathf.Abs(r), Mathf.Abs(s))),
                phase = Random.value * 10f,
            };
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Cell";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = cell.home;
            quad.transform.localScale = Vector3.zero;
            cell.t = quad.transform;
            cell.r = quad.GetComponent<MeshRenderer>();
            cell.r.sharedMaterial = cellMaterial;
            cell.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cell.r.receiveShadows = false;
            cells.Add(cell);
        }

        float width = cellRadius * sqrt3 * (rings * 2 + 1);
        float height = cellRadius * (rings * 3 + 2);
        box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(width, height, 0.3f);

        var lightGo = new GameObject("Shield Light");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0f, 0.3f);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = color / Mathf.Max(color.maxColorComponent, 1f);
        glow.range = 5f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
    }

    public void Shatter()
    {
        if (!IsUp) return;
        endedAt = Time.time;
        shattered = true;
        Sfx.Play("shield_break");
        box.enabled = false;
        transform.SetParent(null, true);
        Vector3 away = transform.forward;
        foreach (Cell c in cells)
        {
            Vector3 outward = c.t.localPosition.sqrMagnitude > 0.0001f ? transform.TransformDirection(c.t.localPosition.normalized) : Random.onUnitSphere;
            c.velocity = outward * Random.Range(1.5f, 4f) + away * Random.Range(1f, 3.5f) + Random.insideUnitSphere * 0.8f;
            c.spin = Random.insideUnitSphere * 540f;
        }
        MagicFx.Burst(transform.position, color, 40, 6f, 0.2f, 0.6f, shader);
    }

    public void Fade()
    {
        if (!IsUp) return;
        endedAt = Time.time;
        box.enabled = false;
    }

    private void LateUpdate()
    {
        float now = Time.time;
        if (IsUp && now >= expireAt) Fade();
        float age = now - born;

        if (shattered)
        {
            float k = (now - endedAt) / ShatterTime;
            if (k >= 1f) { Destroy(gameObject); return; }
            float flash = Mathf.Clamp01(1f - (now - endedAt) / 0.08f);
            foreach (Cell c in cells)
            {
                c.velocity += Physics.gravity * 0.25f * Time.deltaTime;
                c.velocity *= 1f - 1.5f * Time.deltaTime;
                c.t.position += c.velocity * Time.deltaTime;
                c.t.Rotate(c.spin * Time.deltaTime, Space.Self);
                c.t.localScale = Vector3.one * cellScale * (1f - k * 0.6f);
                Tint(c, Color.Lerp(color, Color.white * color.maxColorComponent, flash) * (1f - k));
            }
            glow.intensity = 6f * (1f - k);
            return;
        }

        float fadeK = endedAt >= 0f ? (now - endedAt) / FadeTime : 0f;
        if (fadeK >= 1f) { Destroy(gameObject); return; }

        float rippleRing = Mathf.Repeat(age * 6f, rings + 4f) - 1f;
        foreach (Cell c in cells)
        {
            float pop = Mathf.Clamp01((age - c.ring * RingDelay) / CellPopTime);
            float size = pop * (1f + 0.3f * Mathf.Sin(pop * Mathf.PI));
            if (endedAt >= 0f)
            {
                float order = rings > 0 ? 1f - (float)c.ring / rings : 0f;
                size *= 1f - Mathf.Clamp01((fadeK - order * 0.5f) / 0.5f);
            }
            c.t.localScale = Vector3.one * cellScale * size;
            c.t.localPosition = c.home;

            float shimmer = 0.8f + 0.2f * Mathf.Sin(now * 5f + c.phase);
            float ripple = Mathf.Clamp01(1f - Mathf.Abs(c.ring - rippleRing)) * 0.6f;
            float birthFlash = Mathf.Clamp01(1f - (age - c.ring * RingDelay) / 0.25f) * pop;
            Tint(c, color * (shimmer + ripple + birthFlash));
        }
        glow.intensity = 2.5f * Mathf.Clamp01(age / 0.2f) * (1f - fadeK);
    }

    private void Tint(Cell c, Color col)
    {
        col.a = 1f;
        block.SetColor("_BaseColor", col);
        c.r.SetPropertyBlock(block);
    }

    private static Material MakeMaterial(Shader shader)
    {
        Material glowMat = MagicFx.GlowMaterial(shader);
        if (glowMat == null) return null;

        const int n = 128;
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        const float apothem = 0.8660254f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float ax = Mathf.Abs((x - c) / c), ay = Mathf.Abs((y - c) / c);
            float k = Mathf.Max(ax, 0.5f * ax + apothem * ay) / apothem;
            float edge = 0.86f;
            float line = Mathf.Clamp01(1f - Mathf.Abs(k - edge) / 0.045f);
            float halo = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(k - edge) / 0.16f), 2f) * 0.45f;
            float fill = k < edge ? 0.07f + 0.08f * k : 0f;
            float a = Mathf.Clamp01(line + halo + fill) * (k < 1f ? 1f : 0f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Hex Cell", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(true, true);

        var m = new Material(glowMat) { name = "Hex Shield (runtime)" };
        m.SetTexture("_BaseMap", tex);
        return m;
    }
}
