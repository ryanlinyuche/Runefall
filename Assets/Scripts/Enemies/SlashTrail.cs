using System.Collections.Generic;
using UnityEngine;

public class SlashTrail : MonoBehaviour
{
    [Tooltip("URP 'Particles/Unlit' shader (referenced so it's always included in builds).")]
    [SerializeField] private Shader particleShader;
    [Tooltip("Attack events come from here. Found on this object if empty.")]
    [SerializeField] private EnemyFollow attacker;
    [SerializeField] private string bladeBaseName = "Sword_Base";
    [SerializeField] private string bladeTipName = "Sword_Tip";

    [Header("Timing (seconds after the attack starts)")]
    [Tooltip("The arc is drawn while the blade is between these times (the chop, not the wind-up).")]
    [SerializeField] private Vector2 slashWindow = new Vector2(0.2f, 0.48f);
    [Tooltip("How long each part of the arc lingers before fading out.")]
    [SerializeField] private float fadeTime = 0.16f;

    [Header("Look")]
    [ColorUsage(false, true)] [SerializeField] private Color color = new Color(2.6f, 1.1f, 0.35f, 1f);
    [Tooltip("0 = arc covers the whole blade, 0.5 = only the outer half.")]
    [Range(0f, 0.9f)] [SerializeField] private float innerStart = 0.25f;
    [Tooltip("Extra smoothing points between samples (makes the arc round at low frame rates).")]
    [Range(0, 6)] [SerializeField] private int subdivisions = 3;

    private struct Sample { public Vector3 a, b; public float time; }

    private Transform bladeBase, bladeTip;
    private readonly List<Sample> samples = new List<Sample>();
    private float attackTime = -999f;
    private Mesh mesh;
    private GameObject ribbon;
    private Material material;
    private Texture2D texture;
    private readonly List<Vector3> verts = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> tris = new List<int>();

    private void Awake()
    {
        if (attacker == null) attacker = GetComponent<EnemyFollow>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == bladeBaseName) bladeBase = t;
            else if (t.name == bladeTipName) bladeTip = t;
        }
        if (attacker == null && (bladeBase == null || bladeTip == null)) return;
        if (bladeBase == null || bladeTip == null)
        {
            Debug.LogWarning($"{nameof(SlashTrail)}: no '{bladeBaseName}' / '{bladeTipName}' under {name}.", this);
            enabled = false;
            return;
        }
        Init();
    }

    public void Setup(Transform blBase, Transform blTip, Vector2 window, Color col, float fade, Shader shader)
    {
        bladeBase = blBase; bladeTip = blTip; slashWindow = window; color = col; fadeTime = fade;
        if (shader != null) particleShader = shader;
        if (mesh == null) Init();
    }

    public void Trigger() => OnAttack();

    private void Init()
    {
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null) { enabled = false; return; }

        texture = CreateTexture(64);
        material = CreateMaterial(particleShader, texture, color);
        mesh = new Mesh { name = "Slash Arc" };
        mesh.MarkDynamic();

        ribbon = new GameObject($"{name} Slash Arc");
        ribbon.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = ribbon.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private void OnEnable() { if (attacker != null) attacker.AttackStarted += OnAttack; }
    private void OnDisable()
    {
        if (attacker != null) attacker.AttackStarted -= OnAttack;
        samples.Clear();
        if (mesh != null) mesh.Clear();
    }

    private void OnDestroy()
    {
        if (ribbon != null) Destroy(ribbon);
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
        if (texture != null) Destroy(texture);
    }

    private void OnAttack()
    {
        attackTime = Time.time;
        samples.Clear();
    }

    private void LateUpdate()
    {
        if (mesh == null || bladeBase == null || bladeTip == null) return;
        float now = Time.time;
        float t = now - attackTime;
        if (t >= slashWindow.x && t <= slashWindow.y)
        {
            Vector3 tip = bladeTip.position;
            Vector3 a = Vector3.Lerp(bladeBase.position, tip, innerStart);
            samples.Add(new Sample { a = a, b = tip, time = now });
        }
        samples.RemoveAll(s => now - s.time > fadeTime);
        Build(now);
    }

    private void Build(float now)
    {
        mesh.Clear();
        if (samples.Count < 2) return;

        verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear();
        int n = samples.Count;
        int steps = subdivisions + 1;
        int rows = 0;
        for (int i = 0; i < n - 1; i++)
        {
            for (int s = 0; s < steps; s++)
            {
                float u = s / (float)steps;
                AddRow(i, u, now);
                rows++;
            }
        }
        AddRow(n - 2, 1f, now);
        rows++;

        for (int r = 0; r < rows - 1; r++)
        {
            int i0 = r * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    private void AddRow(int i, float u, float now)
    {
        Sample p0 = samples[Mathf.Max(i - 1, 0)], p1 = samples[i], p2 = samples[i + 1], p3 = samples[Mathf.Min(i + 2, samples.Count - 1)];
        Vector3 a = CatmullRom(p0.a, p1.a, p2.a, p3.a, u);
        Vector3 b = CatmullRom(p0.b, p1.b, p2.b, p3.b, u);
        float time = Mathf.Lerp(p1.time, p2.time, u);
        float age = Mathf.Clamp01((now - time) / fadeTime);

        float fade = 1f - age;
        fade *= fade;
        var c = new Color(fade, fade, fade, fade);
        verts.Add(a); verts.Add(b);
        uvs.Add(new Vector2(age, 0f)); uvs.Add(new Vector2(age, 1f));
        colors.Add(c); colors.Add(c);
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private static Material CreateMaterial(Shader shader, Texture tex, Color tint)
    {
        var m = new Material(shader) { name = "Slash Arc (runtime)" };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    private static Texture2D CreateTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Slash Arc", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (size - 1f), v = y / (size - 1f);
            float edge = Mathf.Pow(v, 3f);
            float band = Mathf.SmoothStep(0f, 1f, v);
            float tail = 1f - u;
            float a = Mathf.Clamp01(band * 0.55f + edge * 0.9f) * Mathf.Clamp01(tail * 1.2f);
            float white = Mathf.Clamp01(edge * 1.2f - 0.2f);
            byte w = (byte)(Mathf.Lerp(0.75f, 1f, white) * 255);
            px[y * size + x] = new Color32(255, w, w, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
