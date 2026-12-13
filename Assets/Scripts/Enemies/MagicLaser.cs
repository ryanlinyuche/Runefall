using UnityEngine;

[DefaultExecutionOrder(100)]
public class MagicLaser : MonoBehaviour
{
    private const float GrowTime = 0.08f, FadeTime = 0.18f;

    private LineRenderer glowLine, coreLine;
    private Light hitLight;
    private ParticleSystem sparks;
    private Color color;
    private Shader shader;
    private float radius, range, damageInterval;
    private int damage;
    private Vector2 knockback;
    private Transform owner;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private Vector3 origin, direction;
    private float startTime, stopTime = -1f, nextDamageTime;

    public bool Stopped => stopTime >= 0f;

    public bool HitsEnemies { get; set; }
    private readonly System.Collections.Generic.Dictionary<IDamageable, float> nextHit = new System.Collections.Generic.Dictionary<IDamageable, float>();

    public static MagicLaser Create(Vector3 origin, Vector3 direction, float radius, float range, Color color,
                                    int damage, Vector2 knockback, float damageInterval, Transform owner, Shader shader)
    {
        var go = new GameObject("Magic Laser");
        var laser = go.AddComponent<MagicLaser>();
        laser.Init(radius, range, color, damage, knockback, damageInterval, owner, shader);
        laser.Aim(origin, direction);
        return laser;
    }

    private void Init(float rad, float rng, Color col, int dmg, Vector2 kb, float interval, Transform own, Shader sh)
    {
        radius = rad; range = rng; color = col; damage = dmg; knockback = kb; damageInterval = interval; owner = own; shader = sh;
        startTime = Time.time;

        Material mat = MagicFx.BeamMaterial(shader);
        glowLine = MakeLine("Glow", mat, color * 0.8f);
        coreLine = MakeLine("Core", mat, Color.Lerp(color, Color.white * color.maxColorComponent, 0.75f));

        var lightGo = new GameObject("Hit Light");
        lightGo.transform.SetParent(transform, false);
        hitLight = lightGo.AddComponent<Light>();
        hitLight.type = LightType.Point;
        hitLight.color = color / Mathf.Max(color.maxColorComponent, 1f);
        hitLight.range = 5f;
        hitLight.shadows = LightShadows.None;

        sparks = MakeSparks();
    }

    private LineRenderer MakeLine(string name, Material mat, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.textureMode = LineTextureMode.Stretch;
        lr.alignment = LineAlignment.View;
        lr.numCapVertices = 4;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.05f, 1f), new Keyframe(1f, 1f));
        lr.startColor = lr.endColor = c;
        lr.positionCount = 2;
        return lr;
    }

    private ParticleSystem MakeSparks()
    {
        var go = new GameObject("Hit Sparks");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.6f, radius * 1.4f);
        main.startColor = color;
        main.gravityModifier = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 70f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = radius * 0.5f;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = MagicFx.GlowMaterial(shader);
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
        return ps;
    }

    public void Aim(Vector3 from, Vector3 dir)
    {
        origin = from;
        if (dir.sqrMagnitude > 1e-6f) direction = dir.normalized;
    }

    public void Stop()
    {
        if (Stopped) return;
        stopTime = Time.time;
        var em = sparks.emission;
        em.enabled = false;
    }

    private void LateUpdate()
    {
        float grow = Mathf.Clamp01((Time.time - startTime) / GrowTime);
        float fade = Stopped ? 1f - Mathf.Clamp01((Time.time - stopTime) / FadeTime) : 1f;
        if (Stopped && fade <= 0f) { Destroy(gameObject); return; }

        float length = range * grow;
        bool hitSomething = false;
        RaycastHit hit = default;
        if (!Stopped || fade > 0.5f)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (owner != null && hits[i].collider.transform.IsChildOf(owner)) continue;
                if (hits[i].distance <= 0f && hits[i].point == Vector3.zero) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best >= 0)
            {
                hit = hits[best];
                hitSomething = true;
                length = hit.distance;
                if (!Stopped) TryDamage(hit);
            }
        }

        Vector3 end = origin + direction * length;
        float flicker = 1f + Mathf.Sin(Time.time * 47f) * 0.08f + Mathf.Sin(Time.time * 31f) * 0.06f;
        glowLine.widthMultiplier = radius * 2.8f * fade * flicker;
        coreLine.widthMultiplier = radius * 0.8f * fade;
        glowLine.SetPosition(0, origin); glowLine.SetPosition(1, end);
        coreLine.SetPosition(0, origin); coreLine.SetPosition(1, end);

        hitLight.transform.position = end - direction * 0.3f;
        hitLight.intensity = (hitSomething ? 7f : 2.5f) * fade;
        sparks.transform.SetPositionAndRotation(end, Quaternion.LookRotation(hitSomething ? hit.normal : -direction));
        var em = sparks.emission;
        em.enabled = hitSomething && !Stopped;
    }

    private void TryDamage(RaycastHit hit)
    {
        if (HitsEnemies)
        {
            IDamageable d = hit.collider.GetComponentInParent<IDamageable>();
            if (d == null) return;
            if (nextHit.TryGetValue(d, out float t) && Time.time < t) return;
            nextHit[d] = Time.time + damageInterval;
            Vector3 push = new Vector3(direction.x, 0f, direction.z).normalized;
            hit.collider.GetComponentInParent<IKnockbackable>()?.ApplyKnockback(push * knockback.x + Vector3.up * knockback.y);
            d.TakeHit(damage, hit.point);
            return;
        }
        if (Time.time < nextDamageTime) return;
        PlayerHealth health = hit.collider.GetComponentInParent<PlayerHealth>();
        if (health == null) return;
        nextDamageTime = Time.time + damageInterval;
        if (health.TakeDamage(damage, origin))
        {
            var kb = hit.collider.GetComponentInParent<IKnockbackable>();
            Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;
            kb?.ApplyKnockback(flat * knockback.x + Vector3.up * knockback.y);
        }
    }
}
