using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHollowPurple : MonoBehaviour
{
    [SerializeField] private float cooldown = 60f;

    [Header("Cast (seconds)")]
    [Tooltip("The red and blue orbs appear and grow.")]
    [SerializeField] private float gatherTime = 1.6f;
    [Tooltip("They spiral into each other.")]
    [SerializeField] private float mergeTime = 0.9f;
    [Tooltip("The purple orb swells in front of you before it fires.")]
    [SerializeField] private float holdTime = 0.6f;

    [Header("Shot")]
    [SerializeField] private float speed = 30f;
    [SerializeField] private float range = 75f;
    [Tooltip("Everything within this distance of the orb's path is hit as it passes.")]
    [SerializeField] private float pathRadius = 4.2f;
    [SerializeField] private int pathDamage = 6;
    [Tooltip("The blast where it ends.")]
    [SerializeField] private float blastRadius = 13f;
    [SerializeField] private int blastDamage = 8;
    [Tooltip("Shove (horizontal, upward).")]
    [SerializeField] private Vector2 knockback = new Vector2(24f, 10f);

    [Header("Colours")]
    [ColorUsage(false, true)] [SerializeField] private Color red = new Color(3.6f, 0.25f, 0.2f, 1f);
    [ColorUsage(false, true)] [SerializeField] private Color blue = new Color(0.3f, 0.8f, 3.8f, 1f);
    [ColorUsage(false, true)] [SerializeField] private Color purple = new Color(2.6f, 0.45f, 3.8f, 1f);
    [SerializeField] private Shader particleShader;

    private InputAction castAction;
    private PlayerStaff staff;
    private Transform aim;
    private float readyAt;

    public bool Unlocked => staff == null || staff.HasAnyWeapon;
    public bool IsCasting { get; private set; }
    public float Cooldown => cooldown;
    public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
    public bool HandsOut => staff == null || (staff.Current == PlayerStaff.Weapon.Hands && !staff.Switching);
    public bool Ready => Unlocked && HandsOut && !IsCasting && CooldownRemaining <= 0f;

    private void Awake()
    {
        staff = GetComponent<PlayerStaff>();
        Camera cam = GetComponentInChildren<Camera>();
        aim = cam != null ? cam.transform : transform;
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        castAction = new InputAction("HollowPurple", InputActionType.Button);
        castAction.AddBinding("<Keyboard>/e");
        castAction.AddBinding("<Gamepad>/rightShoulder");
    }

    private void OnEnable() => castAction.Enable();
    private void OnDisable() => castAction.Disable();
    private void OnDestroy() => castAction.Dispose();

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (castAction.WasPressedThisFrame() && Ready) StartCoroutine(Cast());
    }

    private Vector3 View(Vector3 local) => aim.TransformPoint(local);

    private IEnumerator Cast()
    {
        IsCasting = true;
        readyAt = Time.time + cooldown;
        Vector3 leftRest = new Vector3(-0.8f, -0.1f, 1.7f), rightRest = new Vector3(0.8f, -0.1f, 1.7f);
        Vector3 centre = new Vector3(0f, -0.04f, 2f);

        Sfx.Play("purple_gather", 1f, 0.6f, 0f);
        MagicOrb b = MagicOrb.Create(View(leftRest), blue, particleShader);
        MagicOrb r = MagicOrb.Create(View(rightRest), red, particleShader);
        MagicFx.Burst(View(leftRest), blue, 14, 1.5f, 0.06f, 0.4f, particleShader);
        MagicFx.Burst(View(rightRest), red, 14, 1.5f, 0.06f, 0.4f, particleShader);

        for (float t = 0f; t < gatherTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / gatherTime);
            Vector3 wob = new Vector3(Mathf.Cos(t * 9f), Mathf.Sin(t * 9f), 0f) * 0.04f;
            b.transform.position = View(leftRest + wob);
            r.transform.position = View(rightRest - wob);
            float size = 0.3f * k * (1f + 0.08f * Mathf.Sin(t * 40f));
            b.SetSize(size); r.SetSize(size);
            if (Random.value < 0.25f)
            {
                MagicFx.Burst(b.transform.position, blue, 2, 0.8f, 0.03f, 0.3f, particleShader);
                MagicFx.Burst(r.transform.position, red, 2, 0.8f, 0.03f, 0.3f, particleShader);
            }
            yield return null;
        }

        for (float t = 0f; t < mergeTime; t += Time.deltaTime)
        {
            float k = t / mergeTime; k = k * k;
            float spin = k * Mathf.PI * 1.5f;
            Vector3 swirl = new Vector3(0f, Mathf.Sin(spin) * 0.2f * (1f - k), -Mathf.Cos(spin) * 0.08f * (1f - k));
            b.transform.position = View(Vector3.Lerp(leftRest, centre, k) + swirl);
            r.transform.position = View(Vector3.Lerp(rightRest, centre, k) - swirl);
            b.SetSize(0.3f + 0.08f * k); r.SetSize(0.3f + 0.08f * k);
            yield return null;
        }

        Vector3 at = View(centre);
        b.Pop(0.6f); r.Pop(0.6f);
        MagicFx.Burst(at, purple, 40, 4f, 0.12f, 0.5f, particleShader);
        MagicFx.Burst(at, Color.white * 2.5f, 12, 3f, 0.08f, 0.25f, particleShader);
        CameraShake.Add(0.35f);
        Sfx.Play("purple_merge", 1f, 0.7f);
        MagicOrb p = MagicOrb.Create(at, purple, particleShader);

        for (float t = 0f; t < holdTime; t += Time.deltaTime)
        {
            float k = t / holdTime;
            p.transform.position = View(centre + Vector3.forward * 0.25f * k);
            p.SetSize(Mathf.Lerp(0.42f, 0.75f, k) * (1f + 0.1f * Mathf.Sin(t * 50f)));
            if (Random.value < 0.4f) MagicFx.Burst(p.transform.position, Random.value < 0.5f ? red : blue, 3, 2f, 0.04f, 0.25f, particleShader);
            yield return null;
        }

        p.transform.position = View(centre + Vector3.forward * 0.25f);
        HollowPurpleShot.Launch(p, aim.forward, this);
        Sfx.Play("purple_fire", 1f, 0.55f, 0.02f);
        CameraShake.Add(0.5f);
        IsCasting = false;
    }

    internal float Speed => speed;
    internal float Range => range;
    internal float PathRadius => pathRadius;
    internal int PathDamage => pathDamage;
    internal float BlastRadius => blastRadius;
    internal int BlastDamage => blastDamage;
    internal Vector2 Knockback => knockback;
    internal Color Purple => purple;
    internal Color Red => red;
    internal Color Blue => blue;
    internal Shader ParticleShader => particleShader;
}

public class HollowPurpleShot : MonoBehaviour
{
    private PlayerHollowPurple from;
    private MagicOrb orb;
    private Transform player;
    private Vector3 dir, start;
    private float born;
    private bool done;
    private readonly System.Collections.Generic.HashSet<Object> hitAlready = new System.Collections.Generic.HashSet<Object>();
    private readonly Collider[] overlap = new Collider[128];

    public static void Launch(MagicOrb orb, Vector3 direction, PlayerHollowPurple from)
    {
        var shot = orb.gameObject.AddComponent<HollowPurpleShot>();
        shot.from = from;
        shot.orb = orb;
        shot.player = from.transform;
        shot.dir = direction.normalized;
        shot.start = orb.transform.position;
        shot.born = Time.time;
        orb.Launch(Vector3.zero, null, 0f, 0f, 0, Vector2.zero, from.transform, 1e6f);
    }

    private void Update()
    {
        if (done) return;
        float age = Time.time - born;
        float size = Mathf.Lerp(0.75f, from.PathRadius * 0.7f, Mathf.SmoothStep(0f, 1f, age / 0.45f));
        orb.SetSize(size * (1f + 0.06f * Mathf.Sin(age * 30f)));

        Vector3 pos = transform.position;
        float step = from.Speed * Time.deltaTime;
        float best = float.MaxValue; Vector3 hitPoint = Vector3.zero;
        foreach (RaycastHit h in Physics.SphereCastAll(pos, 0.45f, dir, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(player) || h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.distance > 0f && h.distance < best) { best = h.distance; hitPoint = pos + dir * h.distance; }
        }
        transform.position = best < float.MaxValue ? hitPoint : pos + dir * step;
        HitAround(transform.position, from.PathRadius, from.PathDamage, 0.7f, true);
        if (Random.value < 0.6f)
            MagicFx.Burst(transform.position, Random.value < 0.5f ? from.Red : from.Blue, 4, 4f, 0.25f, 0.4f, from.ParticleShader);

        if (best < float.MaxValue || (transform.position - start).sqrMagnitude > from.Range * from.Range)
            Detonate();
    }

    private void HitAround(Vector3 centre, float radius, int damage, float push, bool onceOnly)
    {
        int n = Physics.OverlapSphereNonAlloc(centre, radius, overlap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var thisTime = new System.Collections.Generic.HashSet<Object>();
        for (int i = 0; i < n; i++)
        {
            Collider c = overlap[i];
            if (c.transform.IsChildOf(player)) continue;
            var mb = c.GetComponentInParent<IDamageable>() as MonoBehaviour;
            if (mb == null || !thisTime.Add(mb)) continue;
            if (onceOnly && !hitAlready.Add(mb)) continue;
            Vector3 away = mb.transform.position - centre; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : new Vector3(dir.x, 0f, dir.z).normalized;
            Vector3 shove = Vector3.Slerp(away, new Vector3(dir.x, 0f, dir.z).normalized, onceOnly ? 0.6f : 0f);
            (mb as IKnockbackable)?.ApplyKnockback(shove * from.Knockback.x * push + Vector3.up * from.Knockback.y * push);
            Vector3 point = c.ClosestPoint(centre);
            ((IDamageable)mb).TakeHit(damage, point);
            if (onceOnly) Sfx.PlayAt("enemy_hit", point, 1f, 0.8f);
            MagicFx.Burst(point, from.Purple, 16, 5f, 0.3f, 0.4f, from.ParticleShader);
        }
    }

    private void Detonate()
    {
        done = true;
        Vector3 at = transform.position;
        HitAround(at, from.BlastRadius, from.BlastDamage, 1f, false);
        BlastFx.Spawn(at, from.BlastRadius, from.Purple, from.ParticleShader);
        MagicFx.Burst(at, from.Red, 60, from.BlastRadius * 2f, 0.6f, 0.8f, from.ParticleShader);
        MagicFx.Burst(at, from.Blue, 60, from.BlastRadius * 2f, 0.6f, 0.8f, from.ParticleShader);
        CameraShake.AddAt(at, 1f, 70f);
        Sfx.PlayAt("purple_blast", at, 1f, 0.7f, 0.03f, 120f);
        Sfx.PlayAt("purple_merge", at, 1f, 0.5f, 0.03f, 120f);
        orb.Pop(3f);
        Destroy(this);
    }
}
