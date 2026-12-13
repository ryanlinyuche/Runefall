using UnityEngine;

public class MagicOrb : MonoBehaviour
{
    private Color color;
    private Shader shader;
    private float radius;
    private Transform glow, core;
    private TrailRenderer trail;
    private Light glowLight;
    private MaterialPropertyBlock block;

    private bool launched, done;
    private Vector3 velocity;
    private Transform homingTarget;
    private float homingTurn, homingUntil;
    private int damage;
    private Vector2 knockback;
    private Transform owner;
    private Vector3 launchPoint;
    private float maxDistance;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    public System.Action<PlayerHealth> HitPlayer;
    public float SplashRadius;
    public float ImpactShake;
    private readonly Collider[] splash = new Collider[16];

    public static MagicOrb Create(Vector3 position, Color color, Shader shader)
    {
        var go = new GameObject("Magic Orb");
        go.transform.position = position;
        var orb = go.AddComponent<MagicOrb>();
        orb.Build(color, shader);
        return orb;
    }

    private void Build(Color c, Shader s)
    {
        color = c;
        shader = s;
        Material mat = MagicFx.GlowMaterial(shader);
        block = new MaterialPropertyBlock();

        glow = MakeQuad("Glow", mat, color * 0.9f);
        core = MakeQuad("Core", mat, Color.Lerp(color, Color.white * color.maxColorComponent, 0.7f));

        trail = gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = mat;
        trail.time = 0.25f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                  new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;

        glowLight = gameObject.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = color / Mathf.Max(color.maxColorComponent, 1f);
        glowLight.shadows = LightShadows.None;
        glowLight.intensity = 0f;
        SetSize(0f);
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
        block.SetColor("_BaseColor", tint);
        r.SetPropertyBlock(block);
        return q.transform;
    }

    public void SetSize(float r)
    {
        radius = r;
        glow.localScale = Vector3.one * r * 4.5f;
        core.localScale = Vector3.one * r * 1.6f;
        if (trail != null) trail.widthMultiplier = r * 1.6f;
        if (glowLight != null) { glowLight.range = 2f + r * 14f; glowLight.intensity = r * 12f; }
    }

    public void Launch(Vector3 vel, Transform target, float turnDegPerSec, float homingTime,
                       int dmg, Vector2 kb, Transform from, float maxDist)
    {
        velocity = vel;
        homingTarget = target;
        homingTurn = turnDegPerSec;
        homingUntil = Time.time + homingTime;
        damage = dmg;
        knockback = kb;
        owner = from;
        maxDistance = maxDist;
        launchPoint = transform.position;
        launched = true;
        if (vel.sqrMagnitude > 0.01f) Sfx.PlayAt("orb_cast", transform.position, 1f, Mathf.Lerp(1.2f, 0.7f, Mathf.InverseLerp(0.2f, 2f, radius)));
        trail.Clear();
        trail.emitting = true;
    }

    private void Update()
    {
        if (!launched || done) return;
        float dt = Time.deltaTime;

        if (homingTarget != null && Time.time < homingUntil)
        {
            var cc = homingTarget.GetComponentInParent<CharacterController>();
            Vector3 aim = cc != null ? cc.bounds.center : homingTarget.position;
            Vector3 want = (aim - transform.position).normalized * velocity.magnitude;
            velocity = Vector3.RotateTowards(velocity, want, homingTurn * Mathf.Deg2Rad * dt, 0f);
        }

        Vector3 step = velocity * dt;
        float dist = step.magnitude;
        if (dist > 0f)
        {
            Vector3 dir = step / dist;
            int count = Physics.SphereCastNonAlloc(transform.position, radius * 0.8f, dir, hits, dist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                Transform t = hits[i].collider.transform;
                if (owner != null && t.IsChildOf(owner)) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best >= 0)
            {
                RaycastHit hit = hits[best];
                transform.position += dir * hit.distance;
                if (ImpactShake > 0f) CameraShake.AddAt(transform.position, ImpactShake, 35f);
                Sfx.PlayAt("orb_burst", transform.position, Mathf.Lerp(0.5f, 1f, ImpactShake), Mathf.Lerp(1.2f, 0.75f, Mathf.InverseLerp(0.2f, 2f, radius)));
                PlayerHealth health = hit.collider.GetComponentInParent<PlayerHealth>();
                if (health == null && SplashRadius > 0f)
                {
                    int n = Physics.OverlapSphereNonAlloc(transform.position, SplashRadius, splash,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        PlayerHealth near = splash[i].GetComponentInParent<PlayerHealth>();
                        if (near == null) continue;
                        ApplySplash(near, splash[i], dir);
                        HitPlayer?.Invoke(near);
                        Pop(1.2f);
                        return;
                    }
                }
                if (health != null && health.TakeDamage(damage, transform.position))
                {
                    var kb = hit.collider.GetComponentInParent<IKnockbackable>();
                    Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                    kb?.ApplyKnockback(flat * knockback.x + Vector3.up * knockback.y);
                }
                if (health != null) HitPlayer?.Invoke(health);
                Pop(1f);
                return;
            }
        }
        transform.position += step;

        if ((transform.position - launchPoint).sqrMagnitude > maxDistance * maxDistance)
            Pop(0.5f);
    }

    private void ApplySplash(PlayerHealth health, Collider col, Vector3 dir)
    {
        if (!health.TakeDamage(damage, transform.position)) return;
        var kb = col.GetComponentInParent<IKnockbackable>();
        Vector3 away = col.bounds.center - transform.position; away.y = 0f;
        Vector3 flat = away.sqrMagnitude > 0.01f ? away.normalized : new Vector3(dir.x, 0f, dir.z).normalized;
        kb?.ApplyKnockback(flat * knockback.x + Vector3.up * knockback.y);
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Quaternion face = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
        float spin = Time.time * 90f;
        glow.rotation = face * Quaternion.Euler(0f, 0f, spin);
        core.rotation = face * Quaternion.Euler(0f, 0f, -spin * 1.7f);
        float pulse = 1f + Mathf.Sin(Time.time * 18f) * 0.08f;
        glow.localScale = Vector3.one * radius * 4.5f * pulse;
    }

    public void Pop(float strength)
    {
        if (done) return;
        done = true;
        MagicFx.Burst(transform.position, color, Mathf.RoundToInt(10 + 20 * strength), 7f * strength + 1f,
                      Mathf.Max(radius, 0.15f) * 1.3f, 0.5f, shader);
        glow.gameObject.SetActive(false);
        core.gameObject.SetActive(false);
        if (glowLight != null) glowLight.enabled = false;
        if (trail != null) { trail.emitting = false; Destroy(gameObject, trail.time + 0.05f); }
        else Destroy(gameObject);
    }
}
