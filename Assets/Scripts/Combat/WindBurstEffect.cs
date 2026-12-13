using UnityEngine;

[RequireComponent(typeof(PlayerWindBurst))]
public class WindBurstEffect : MonoBehaviour
{
    [Tooltip("URP 'Particles/Unlit' shader (referenced so it's always included in builds).")]
    [SerializeField] private Shader particleShader;

    [Header("Placement (relative to the camera)")]
    [SerializeField] private Vector3 localOffset = new Vector3(0f, -0.2f, 0.6f);

    [Header("Streaks")]
    [SerializeField] private int streakCount = 70;
    [SerializeField] private Color streakColor = new Color(0.88f, 0.97f, 1f, 0.7f);
    [SerializeField] private Vector2 streakSize = new Vector2(0.03f, 0.09f);
    [Tooltip("How long a streak is, relative to its speed.")]
    [SerializeField] private float streakStretch = 0.035f;

    [Header("Gust puffs")]
    [SerializeField] private int puffCount = 14;
    [SerializeField] private Color puffColor = new Color(0.9f, 0.97f, 1f, 0.22f);
    [SerializeField] private Vector2 puffSize = new Vector2(0.5f, 1.3f);

    private PlayerWindBurst burst;
    private ParticleSystem streaks;
    private ParticleSystem puffs;
    private Material material;
    private Texture2D softTexture;

    private void Awake()
    {
        burst = GetComponent<PlayerWindBurst>();
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null)
        {
            Debug.LogError($"{nameof(WindBurstEffect)}: particle shader not found.", this);
            enabled = false;
            return;
        }

        softTexture = CreateSoftDot(64);
        material = CreateMaterial(particleShader, softTexture);

        Transform parent = burst.Aim != null ? burst.Aim : transform;
        float range = burst.Range;
        float halfCone = Mathf.Clamp(burst.ConeAngle * 0.5f, 1f, 89f);

        streaks = CreateSystem("WindBurst Streaks", parent);
        {
            var main = streaks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            float speed = range / 0.3f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.75f, speed * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(streakSize.x, streakSize.y);
            main.startColor = streakColor;

            var shape = streaks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = halfCone * 0.85f;
            shape.radius = 0.25f;

            var renderer = streaks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = streakStretch;
            renderer.lengthScale = 2f;

            SetFade(streaks, 0.1f, 0.6f);
        }

        puffs = CreateSystem("WindBurst Puffs", parent);
        {
            var main = puffs.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(range * 1.2f, range * 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(puffSize.x, puffSize.y);
            main.startColor = puffColor;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var shape = puffs.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = halfCone * 0.7f;
            shape.radius = 0.3f;

            var size = puffs.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

            var limit = puffs.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 4f;
            limit.multiplyDragByParticleSize = false;

            SetFade(puffs, 0.15f, 0.4f);
        }

        burst.Fired += Play;
    }

    private void OnDestroy()
    {
        if (burst != null) burst.Fired -= Play;
        if (material != null) Destroy(material);
        if (softTexture != null) Destroy(softTexture);
    }

    public void Play()
    {
        streaks.Emit(streakCount);
        puffs.Emit(puffCount);
    }

    private ParticleSystem CreateSystem(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localOffset;
        go.transform.localRotation = Quaternion.identity;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;

        var emission = ps.emission;
        emission.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingFudge = -10f;
        return ps;
    }

    private static void SetFade(ParticleSystem ps, float fadeIn, float fadeOutStart)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    private static Material CreateMaterial(Shader shader, Texture tex)
    {
        var m = new Material(shader) { name = "WindBurst (runtime)" };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    private static Texture2D CreateSoftDot(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "WindBurst Soft Dot",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
