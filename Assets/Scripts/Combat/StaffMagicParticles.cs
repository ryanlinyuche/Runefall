using UnityEngine;

public class StaffMagicParticles : MonoBehaviour
{
    [Tooltip("URP 'Particles/Unlit' shader (referenced so it's always included in builds).")]
    [SerializeField] private Shader particleShader;
    [Tooltip("Where the magic comes from. If empty, searches Search Root for Anchor Name.")]
    [SerializeField] private Transform anchor;
    [SerializeField] private string anchorName = "Staff_MagicPoint";
    [Tooltip("Where to look for the anchor. Defaults to this object.")]
    [SerializeField] private Transform searchRoot;

    [Header("Sparkles")]
    [SerializeField] private float sparkleRate = 28f;
    [SerializeField] private Color sparkleColorA = new Color(0.35f, 0.7f, 1f, 1f);
    [SerializeField] private Color sparkleColorB = new Color(0.85f, 0.95f, 1f, 1f);
    [SerializeField] private Vector2 sparkleSize = new Vector2(0.03f, 0.08f);
    [SerializeField] private Vector2 sparkleLifetime = new Vector2(0.6f, 1.4f);
    [Tooltip("Radius around the head the sparkles spawn in.")]
    [SerializeField] private float spawnRadius = 0.17f;
    [Tooltip("How fast the sparkles swirl around the staff.")]
    [SerializeField] private float swirlSpeed = 2.5f;
    [SerializeField] private float riseSpeed = 0.25f;
    [SerializeField] private float noiseStrength = 0.25f;
    [Tooltip("World: sparkles trail behind when the staff moves. Local: they stay glued to it.")]
    [SerializeField] private bool trailInWorld = true;

    [Header("Halo")]
    [SerializeField] private bool halo = true;
    [SerializeField] private Color haloColor = new Color(0.3f, 0.6f, 1f, 0.35f);
    [SerializeField] private float haloSize = 0.45f;

    [Header("Burst")]
    [SerializeField] private int burstCount = 30;
    [SerializeField] private float burstSpeed = 1.6f;

    private ParticleSystem sparkles;
    private ParticleSystem haloSystem;
    private Material material;
    private Texture2D texture;

    private void Start()
    {
        if (anchor == null)
        {
            Transform root = searchRoot != null ? searchRoot : transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == anchorName) { anchor = t; break; }
        }
        if (anchor == null)
        {
            Debug.LogWarning($"{nameof(StaffMagicParticles)}: no '{anchorName}' found under {(searchRoot ? searchRoot.name : name)}.", this);
            enabled = false;
            return;
        }

        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null)
        {
            Debug.LogError($"{nameof(StaffMagicParticles)}: particle shader not found.", this);
            enabled = false;
            return;
        }

        texture = CreateSparkleTexture(64);
        material = CreateAdditiveMaterial(particleShader, texture);
        sparkles = CreateSparkles();
        if (halo) haloSystem = CreateHalo();
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (texture != null) Destroy(texture);
    }

    public void Burst() => Burst(burstCount);

    public void Burst(int count)
    {
        if (sparkles == null) return;
        var p = new ParticleSystem.EmitParams
        {
            applyShapeToPosition = true,
        };
        for (int i = 0; i < count; i++)
        {
            p.velocity = Random.onUnitSphere * burstSpeed * anchor.lossyScale.x;
            sparkles.Emit(p, 1);
        }
    }

    private ParticleSystem CreateSparkles()
    {
        ParticleSystem ps = CreateSystem("Staff Sparkles", 400);
        var main = ps.main;
        main.simulationSpace = trailInWorld ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(sparkleLifetime.x, sparkleLifetime.y);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(sparkleSize.x, sparkleSize.y);
        main.startColor = new ParticleSystem.MinMaxGradient(sparkleColorA, sparkleColorB);

        var emission = ps.emission;
        emission.rateOverTime = sparkleRate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = spawnRadius;
        shape.radiusThickness = 0.4f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.orbitalX = 0f;
        vel.orbitalY = swirlSpeed;
        vel.orbitalZ = 0f;
        vel.radial = 0.05f;
        vel.x = 0f;
        vel.y = riseSpeed;
        vel.z = 0f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = noiseStrength;
        noise.frequency = 1.5f;
        noise.scrollSpeed = 0.5f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.85f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.5f, 0.45f),
                    new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ps.Play();
        return ps;
    }

    private ParticleSystem CreateHalo()
    {
        ParticleSystem ps = CreateSystem("Staff Halo", 8);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = 1.6f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(haloSize * 0.8f, haloSize * 1.2f);
        main.startColor = haloColor;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 2.5f;

        var shape = ps.shape;
        shape.enabled = false;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.2f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ps.Play();
        return ps;
    }

    private ParticleSystem CreateSystem(string systemName, int maxParticles)
    {
        var go = new GameObject(systemName);
        go.transform.SetParent(anchor, false);
        go.layer = anchor.gameObject.layer;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.duration = 5f;
        main.maxParticles = maxParticles;
        main.gravityModifier = 0f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.minParticleSize = 0f;
        return ps;
    }

    private static Material CreateAdditiveMaterial(Shader shader, Texture tex)
    {
        var m = new Material(shader) { name = "Staff Magic (runtime)" };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    private static Texture2D CreateSparkleTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Staff Sparkle",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float glow = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            float core = Mathf.Clamp01(1f - d * 3f);
            float a = Mathf.Clamp01(glow * 0.8f + core);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
