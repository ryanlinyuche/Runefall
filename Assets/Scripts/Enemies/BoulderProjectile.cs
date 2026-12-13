using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoulderProjectile : MonoBehaviour
{
    [SerializeField] private float chunkLifetime = 2.5f;
    [SerializeField] private float chunkFadeTime = 0.6f;
    [SerializeField] private float chunkBurstSpeed = 5f;

    private Transform whole;
    private Transform chunksRoot;
    private Shader particleShader;
    private float radius;
    private bool launched, cracked;
    private Vector3 velocity, launchPoint, spinAxis;
    private float maxDistance;
    private int damage;
    private Vector2 knockback;
    private Transform owner;
    private readonly RaycastHit[] hits = new RaycastHit[12];

    public bool Launched => launched;

    public static BoulderProjectile Create(GameObject model, Vector3 position, Quaternion rotation, Shader particleShader)
    {
        GameObject go = Instantiate(model, position, rotation);
        go.name = "Boulder";
        var b = go.AddComponent<BoulderProjectile>();
        b.particleShader = particleShader;
        b.whole = go.transform.Find("Boulder");
        b.chunksRoot = go.transform.Find("Boulder_Chunks");
        if (b.chunksRoot != null) b.chunksRoot.gameObject.SetActive(false);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return b;
    }

    public void SetSize(float r)
    {
        radius = r;
        transform.localScale = Vector3.one * Mathf.Max(r, 0.0001f);
    }

    public void Launch(Vector3 velocity, int damage, Vector2 knockback, Transform owner, float maxDistance)
    {
        this.velocity = velocity;
        this.damage = damage;
        this.knockback = knockback;
        this.owner = owner;
        this.maxDistance = maxDistance;
        launchPoint = transform.position;
        spinAxis = Vector3.Cross(Vector3.up, velocity).normalized;
        if (spinAxis.sqrMagnitude < 0.01f) spinAxis = Vector3.right;
        launched = true;
    }

    private void Update()
    {
        if (!launched || cracked) return;

        Vector3 step = velocity * Time.deltaTime;
        float dist = step.magnitude;
        if (dist > 0f)
        {
            Vector3 dir = step / dist;
            int count = Physics.SphereCastNonAlloc(transform.position, radius * 0.85f, dir, hits, dist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                Transform t = hits[i].collider.transform;
                if (t.IsChildOf(transform) || (owner != null && t.IsChildOf(owner))) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best >= 0)
            {
                RaycastHit hit = hits[best];
                Vector3 at = transform.position + dir * hit.distance;
                PlayerHealth health = hit.collider.GetComponentInParent<PlayerHealth>();
                if (health != null && health.TakeDamage(damage, transform.position))
                {
                    var kb = hit.collider.GetComponentInParent<IKnockbackable>();
                    Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                    kb?.ApplyKnockback(flat * knockback.x + Vector3.up * knockback.y);
                }
                Crack(at, hit.normal);
                Sfx.PlayAt("boulder_hit", at);
                return;
            }
        }

        transform.position += step;
        transform.Rotate(spinAxis, 540f * Time.deltaTime, Space.World);

        if ((transform.position - launchPoint).sqrMagnitude > maxDistance * maxDistance)
            Destroy(gameObject);
    }

    public void Crack(Vector3 at, Vector3 surfaceNormal)
    {
        if (cracked) return;
        cracked = true;
        transform.position = at;
        if (whole != null) whole.gameObject.SetActive(false);
        SpawnDust(at);

        var pieces = new List<Transform>();
        if (chunksRoot != null && radius > 0.05f)
        {
            chunksRoot.gameObject.SetActive(true);
            Vector3 inherit = velocity * 0.15f + surfaceNormal * 2f;
            foreach (Transform c in chunksRoot) pieces.Add(c);
            foreach (Transform c in pieces)
            {
                c.SetParent(null, true);
                var mf = c.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var col = c.gameObject.AddComponent<MeshCollider>();
                    col.sharedMesh = mf.sharedMesh;
                    col.convex = true;
                }
                var rb = c.gameObject.AddComponent<Rigidbody>();
                rb.mass = 15f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                Vector3 outward = (c.position - at).normalized;
                rb.linearVelocity = inherit + (outward + Vector3.up * 0.4f) * chunkBurstSpeed * Random.Range(0.6f, 1.2f);
                rb.angularVelocity = Random.insideUnitSphere * 8f;
            }
        }
        StartCoroutine(FadeAndDestroy(pieces));
    }

    private IEnumerator FadeAndDestroy(List<Transform> pieces)
    {
        yield return new WaitForSeconds(chunkLifetime);
        var start = new Dictionary<Transform, Vector3>();
        foreach (Transform p in pieces) if (p != null) start[p] = p.localScale;
        for (float t = 0f; t < chunkFadeTime; t += Time.deltaTime)
        {
            float k = 1f - t / chunkFadeTime;
            foreach (var kv in start) if (kv.Key != null) kv.Key.localScale = kv.Value * k;
            yield return null;
        }
        foreach (Transform p in pieces) if (p != null) Destroy(p.gameObject);
        Destroy(gameObject);
    }

    private static Material dustMaterial;

    private void SpawnDust(Vector3 at)
    {
        if (particleShader == null) return;
        if (dustMaterial == null) dustMaterial = CreateDustMaterial(particleShader);

        var go = new GameObject("Boulder Dust");
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.8f, radius * 1.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.5f, 0.45f, 0.7f), new Color(0.7f, 0.65f, 0.58f, 0.5f));
        main.gravityModifier = -0.05f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius * 0.6f;
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.5f;
        limit.dampen = 0.15f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = dustMaterial;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
    }

    private static Material CreateDustMaterial(Shader shader)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Boulder Dust", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float lump = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
            float a = Mathf.Clamp01(1f - d / lump);
            a = a * a * (3f - 2f * a);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        var m = new Material(shader) { name = "Boulder Dust (runtime)" };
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
}
