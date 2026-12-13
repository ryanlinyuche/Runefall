using System.Collections.Generic;
using UnityEngine;

public class ArrowRain : MonoBehaviour
{
    private struct Arrow
    {
        public Transform t;
        public Vector3 velocity;
        public bool stuck;
        public float stuckAt;
        public int marker;
    }

    private Vector3 centre;
    private float radius, telegraph, rainTime, skyHeight, startTime;
    private int arrowCount, damage, spawned;
    private Color color;
    private Shader shader;
    private Transform owner;
    private MagicCircle groundCircle, skyCircle;
    private readonly List<Vector3> lands = new List<Vector3>();
    private readonly List<Transform> markers = new List<Transform>();
    private readonly List<Renderer> markerRenderers = new List<Renderer>();
    private readonly List<float> markerAppear = new List<float>();
    private MaterialPropertyBlock discBlock;
    private readonly List<Arrow> arrows = new List<Arrow>();
    private readonly RaycastHit[] hits = new RaycastHit[8];

    private static Material arrowMat, discMat;
    private static Mesh arrowMesh;

    private const float ArrowSpeed = 42f;
    private const float StickTime = 1.4f;

    public static ArrowRain Create(Vector3 groundCentre, float radius, float telegraph, int arrows, float rainTime,
                                   int damage, float skyHeight, Color color, Shader shader, Transform owner)
    {
        var go = new GameObject("Arrow Rain");
        go.transform.position = groundCentre;
        var r = go.AddComponent<ArrowRain>();
        r.centre = groundCentre; r.radius = radius; r.telegraph = telegraph; r.arrowCount = arrows;
        r.rainTime = rainTime; r.damage = damage; r.skyHeight = skyHeight; r.color = color; r.shader = shader;
        r.owner = owner;
        r.Build();
        return r;
    }

    private void Build()
    {
        startTime = Time.time;
        groundCircle = MagicCircle.Create(radius * 2f, color * 0.9f, shader);
        groundCircle.SetPose(centre + Vector3.up * 0.08f, Vector3.down);
        skyCircle = MagicCircle.Create(radius * 2.2f, color * 1.3f, shader);
        skyCircle.SetPose(centre + Vector3.up * skyHeight, Vector3.up);

        groundCircle.CloseAfter(telegraph + rainTime + 1.5f);
        skyCircle.CloseAfter(telegraph + rainTime + 1.5f);

        if (discMat == null)
        {
            Material glow = MagicFx.GlowMaterial(shader);
            if (glow != null) { discMat = new Material(glow) { name = "Arrow Rain Marker" }; discMat.SetTexture("_BaseMap", DiscTexture(64)); }
        }
        discBlock = new MaterialPropertyBlock();
        for (int i = 0; i < arrowCount; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 p = centre + new Vector3(r.x, 0f, r.y);
            Vector3 normal = Vector3.up;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<IDamageable>() == null && hit.collider.GetComponentInParent<PlayerHealth>() == null)
            { p = hit.point; normal = hit.normal; }
            lands.Add(p);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Arrow Marker";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.SetPositionAndRotation(p + normal * 0.05f, Quaternion.LookRotation(-normal));
            q.transform.localScale = Vector3.zero;
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = discMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            markers.Add(q.transform);
            markerRenderers.Add(mr);
            markerAppear.Add(Random.Range(0f, telegraph * 0.55f));
        }

        MagicFx.Burst(centre + Vector3.up * skyHeight, color, 50, 10f, 0.8f, 0.8f, shader);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        float t = Time.time - startTime;

        for (int i = 0; i < markers.Count; i++)
        {
            Transform m = markers[i];
            if (m == null) continue;
            float age = t - markerAppear[i];
            if (age < 0f) continue;
            bool falling = i < spawned;
            float grow = Mathf.SmoothStep(0f, 1f, age / 0.18f);
            float pulse = falling ? 0.75f + 0.25f * Mathf.Sin(t * 40f) : 0.6f + 0.15f * Mathf.Sin(t * 9f + i);
            m.localScale = Vector3.one * (MarkerSize * grow * (falling ? 1.15f : 1f));
            discBlock.SetColor("_BaseColor", new Color(2.4f, 0.22f, 0.15f, 1f) * pulse);
            markerRenderers[i].SetPropertyBlock(discBlock);
        }

        if (t >= telegraph)
        {
            int want = Mathf.Min(arrowCount, Mathf.CeilToInt((t - telegraph) / Mathf.Max(rainTime, 0.01f) * arrowCount));
            while (spawned < want) { SpawnArrow(spawned); spawned++; }
        }

        for (int i = arrows.Count - 1; i >= 0; i--)
        {
            Arrow a = arrows[i];
            if (a.t == null) { arrows.RemoveAt(i); continue; }
            if (a.stuck)
            {
                float k = (Time.time - a.stuckAt) / StickTime;
                if (k >= 1f) { Destroy(a.t.gameObject); arrows.RemoveAt(i); continue; }
                a.t.localScale = ArrowScale * (1f - k * k);
                continue;
            }
            Vector3 step = a.velocity * dt;
            float len = step.magnitude;
            int n = Physics.SphereCastNonAlloc(a.t.position, 0.22f, step / len, hits, len,
                                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; int bi = -1;
            for (int h = 0; h < n; h++)
            {
                Collider c = hits[h].collider;
                if (owner != null && c.transform.IsChildOf(owner)) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                if (hits[h].distance < best) { best = hits[h].distance; bi = h; }
            }
            if (bi >= 0)
            {
                Collider c = hits[bi].collider;
                PlayerHealth ph = c.GetComponentInParent<PlayerHealth>();
                if (ph != null)
                {
                    ph.TakeDamage(damage, a.t.position - a.velocity.normalized * 3f);
                    MagicFx.Burst(a.t.position, color, 14, 4f, 0.2f, 0.3f, shader);
                    RemoveMarker(a.marker);
                    Destroy(a.t.gameObject);
                    arrows.RemoveAt(i);
                    continue;
                }
                a.t.position += step.normalized * Mathf.Max(0f, hits[bi].distance - 0.25f);
                a.stuck = true;
                a.stuckAt = Time.time;
                RemoveMarker(a.marker);
                var trail = a.t.GetComponent<TrailRenderer>();
                if (trail != null) trail.emitting = false;
                MagicFx.Burst(a.t.position, color * 0.7f, 6, 2.5f, 0.15f, 0.3f, shader);
                arrows[i] = a;
                continue;
            }
            a.t.position += step;
            arrows[i] = a;
        }

        bool rainDone = spawned >= arrowCount && t >= telegraph + rainTime;
        if (rainDone && groundCircle != null)
        {
            groundCircle.Close(); skyCircle.Close();
            groundCircle = null; skyCircle = null;
        }
        if (rainDone && arrows.Count == 0) Destroy(gameObject);
    }

    private static readonly Vector3 ArrowScale = new Vector3(0.09f, 0.09f, 1.6f);

    private const float MarkerSize = 1.1f;

    private void RemoveMarker(int i)
    {
        if (i < 0 || i >= markers.Count || markers[i] == null) return;
        Destroy(markers[i].gameObject);
        markers[i] = null;
    }

    private void SpawnArrow(int index)
    {
        Vector3 land = lands[index];
        Vector3 from = land + Vector3.up * skyHeight + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
        Vector3 vel = (land - from).normalized * ArrowSpeed * Random.Range(0.9f, 1.1f);

        if (arrowMesh == null) arrowMesh = BuildArrowMesh();
        if (arrowMat == null) arrowMat = MagicFx.GlowMaterial(shader);
        var go = new GameObject("Light Arrow");
        go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(vel));
        go.transform.localScale = ArrowScale;
        go.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = arrowMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        mr.SetPropertyBlock(block);

        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = arrowMat;
        trail.time = 0.12f;
        trail.widthMultiplier = 0.18f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                  new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        arrows.Add(new Arrow { t = go.transform, velocity = vel, marker = index });
    }

    private static Mesh BuildArrowMesh()
    {
        float[,] rings = { { -0.5f, 0.6f }, { -0.38f, 0.25f }, { 0.28f, 0.25f }, { 0.3f, 1.4f }, { 0.5f, 0f } };
        var v = new List<Vector3>();
        var tri = new List<int>();
        int ringCount = rings.GetLength(0);
        for (int i = 0; i < ringCount; i++)
        {
            float z = rings[i, 0], w = rings[i, 1];
            v.Add(new Vector3(w, 0f, z)); v.Add(new Vector3(0f, w, z)); v.Add(new Vector3(-w, 0f, z)); v.Add(new Vector3(0f, -w, z));
        }
        for (int i = 0; i < ringCount - 1; i++)
            for (int k = 0; k < 4; k++)
            {
                int a = i * 4 + k, b = i * 4 + (k + 1) % 4, c = a + 4, d = b + 4;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
        var m = new Mesh { name = "Light Arrow" };
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    internal static Texture2D DiscTexture(int n)
    {
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float a = r > 1f ? 0f : 0.28f + 0.72f * Mathf.Clamp01(1f - Mathf.Abs(r - 0.94f) / 0.06f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
        }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Danger Disc", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    private void OnDestroy()
    {
        foreach (Arrow a in arrows) if (a.t != null) Destroy(a.t.gameObject);
        if (groundCircle != null) groundCircle.Close();
        if (skyCircle != null) skyCircle.Close();
    }
}
