using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ElfBoss : MonoBehaviour, IKnockbackable, IDamageable, IHasteable
{
    [Tooltip("What to throw at. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;
    [Tooltip("URP 'Particles/Unlit' shader (trails, sparks, snow).")]
    [SerializeField] private Shader particleShader;

    [Header("Model")]
    [SerializeField] private Transform model;
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string frostThrowState = "Frost_Throw";
    [SerializeField] private string crimsonThrowState = "Crimson_Throw";
    [SerializeField] private string doubleThrowState = "Double_Throw";
    [Tooltip("Looping move states: forward, backward, strafe left, strafe right.")]
    [SerializeField] private string walkForwardState = "Walk_Fwd";
    [SerializeField] private string walkBackState = "Walk_Back";
    [SerializeField] private string strafeLeftState = "Strafe_L";
    [SerializeField] private string strafeRightState = "Strafe_R";
    [Tooltip("Ground speed (m/s) each move clip matches at normal playback: forward, back, strafe. The clips speed up or slow down to match how fast the elf really moves.")]
    [SerializeField] private Vector3 clipSpeeds = new Vector3(2.85f, 2.65f, 2.4f);
    [Tooltip("Below this speed the elf stands in Idle.")]
    [SerializeField] private float idleBelowSpeed = 0.6f;
    [SerializeField] private string frostDaggerName = "Dagger_Frost_R";
    [SerializeField] private string crimsonDaggerName = "Dagger_Crimson_L";
    [SerializeField] private string displayName = "The Frost Elf";

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4.5f;
    [SerializeField] private float strafeSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 360f;
    [SerializeField] private float minDistance = 7f;
    [SerializeField] private float maxDistance = 15f;
    [SerializeField] private Vector2 strafeSwitchTime = new Vector2(1f, 2.5f);
    [SerializeField] private float gravity = -25f;
    [SerializeField] private bool avoidLedges = true;

    [Header("Throwing")]
    [SerializeField] private float attackRange = 30f;
    [SerializeField] private float firstThrowDelay = 2f;
    [Tooltip("Pause after both daggers are back before the next throw.")]
    [SerializeField] private float throwCooldown = 1.4f;
    [Tooltip("When the dagger leaves the hand, in seconds into the throw animation.")]
    [SerializeField] private float releaseTime = 0.69f;
    [SerializeField] private float throwAnimLength = 1f;
    [Tooltip("Relative chance of the frost, crimson and double throws.")]
    [SerializeField] private Vector3 throwWeights = new Vector3(1f, 1f, 0.8f);
    [SerializeField] private float throwSpeed = 26f;
    [Tooltip("Gravity on a thrown dagger (gives the throw a slight arc).")]
    [SerializeField] private float daggerGravity = 9f;
    [Tooltip("Degrees per second the dagger spins end over end.")]
    [SerializeField] private float spinSpeed = 1080f;
    [SerializeField] private int daggerDamage = 1;
    [SerializeField] private Vector2 daggerKnockback = new Vector2(8f, 3f);
    [Tooltip("How long a dagger stays in the ground before it flies back.")]
    [SerializeField] private float groundedTime = 0.6f;
    [SerializeField] private float returnSpeed = 30f;
    [Tooltip("A dagger that hasn't hit anything after this long comes back anyway.")]
    [SerializeField] private float maxFlightTime = 3.5f;
    [ColorUsage(false, true)] [SerializeField] private Color frostGlow = new Color(0.6f, 1.4f, 3.2f, 1f);
    [ColorUsage(false, true)] [SerializeField] private Color crimsonGlow = new Color(3.2f, 0.35f, 0.3f, 1f);

    [Header("Snow parry")]
    [Tooltip("The first hit after this cooldown is dodged by turning into snow.")]
    [SerializeField] private float parryCooldown = 60f;
    [SerializeField] private float snowTime = 1.1f;
    [Tooltip("Re-forms this far from the player (random in the range).")]
    [SerializeField] private Vector2 dodgeDistance = new Vector2(8f, 12f);
    [SerializeField] private Color snowColor = new Color(0.9f, 0.95f, 1f, 1f);

    [Header("Health")]
    [SerializeField] private int maxHealth = 24;
    [Range(0f, 1f)] [SerializeField] private float knockbackResistance = 0.5f;
    [SerializeField] private float knockbackDrag = 10f;
    [SerializeField] private float killHeight = -15f;

    public event System.Action<ElfBoss> Died;
    public bool IsDead { get; private set; }
    public bool InSnow { get; private set; }
    public float KillHeight { get => killHeight; set => killHeight = value; }
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;

    private CharacterController controller;
    private CharacterController targetController;
    private PlayerHealth targetHealth;
    private Transform frostHand, crimsonHand;
    private readonly List<Renderer> bodyRenderers = new List<Renderer>();
    private Renderer frostRenderer, crimsonRenderer;
    private bool frostHome = true, crimsonHome = true;
    private Vector3 modelRestScale;

    private float verticalVelocity;
    private Vector3 knockback;
    private float strafeSign = 1f, nextStrafeSwitch, nextThrowTime, nextParryTime;
    private bool throwing;
    private Coroutine throwRoutine;
    private string locoState;
    private float locoSwitchTime;
    private readonly List<ThrownDagger> flying = new List<ThrownDagger>();

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = maxHealth;
        if (model == null)
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) model = smr.transform.parent;
        }
        if (model != null) modelRestScale = model.localScale;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == frostDaggerName) frostHand = t;
            else if (t.name == crimsonDaggerName) crimsonHand = t;
        }
        if (frostHand != null) frostRenderer = frostHand.GetComponent<Renderer>();
        if (crimsonHand != null) crimsonRenderer = crimsonHand.GetComponent<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r != frostRenderer && r != crimsonRenderer) bodyRenderers.Add(r);
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animatorController != null) animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.Play(idleState, 0, Random.value);
        }
        locoState = idleState;
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
        nextThrowTime = Time.time + firstThrowDelay;
        nextParryTime = Time.time;
    }

    private void Start()
    {
        if (target == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) target = p.transform;
        }
        if (target != null)
        {
            targetController = target.GetComponentInParent<CharacterController>();
            targetHealth = target.GetComponentInParent<PlayerHealth>();
        }
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        BossHealthBar.Show(this, displayName, new Color(0.35f, 0.75f, 1f, 1f));
    }

    public Vector3 AimPoint()
    {
        if (targetController != null) return targetController.bounds.center;
        return target != null ? target.position : transform.position + transform.forward * 10f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector3 move = Vector3.zero;

        if (target != null && !InSnow)
        {
            Vector3 to = target.position - transform.position; to.y = 0f;
            float distance = to.magnitude;
            Vector3 dir = distance > 0.01f ? to / distance : transform.forward;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);

            if (Time.time >= nextStrafeSwitch)
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
            }
            float radial = distance < minDistance ? -1f : distance > maxDistance ? 1f : 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            move = (dir * (radial * moveSpeed) + right * (strafeSign * strafeSpeed)) * (throwing ? 0.2f : 1f);

            if (avoidLedges && controller.isGrounded && move.sqrMagnitude > 0.01f && !GroundAt(transform.position + move.normalized * (controller.radius + 0.8f)))
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
                move = Vector3.zero;
            }

            if (!throwing && frostHome && crimsonHome && Time.time >= nextThrowTime && distance <= attackRange &&
                targetHealth != null && controller.isGrounded && knockback.magnitude < 1f)
                throwRoutine = StartCoroutine(Throw());
        }

        move *= 1f - Mathf.Clamp01(knockback.magnitude / Mathf.Max(moveSpeed, 0.01f));
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        if (controller.enabled) controller.Move((move + knockback + Vector3.up * verticalVelocity) * dt);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, knockbackDrag * dt);
        UpdateLocomotion(move);

        if (transform.position.y < killHeight) Die();
    }

    private void UpdateLocomotion(Vector3 move)
    {
        if (animator == null || IsDead) return;
        if (throwing || InSnow) { animator.speed = 1f; return; }

        Vector3 local = transform.InverseTransformDirection(new Vector3(move.x, 0f, move.z));
        float speed = local.magnitude;
        string want;
        float clipSpeed;
        if (speed < idleBelowSpeed) { want = idleState; clipSpeed = 0f; }
        else if (Mathf.Abs(local.z) >= Mathf.Abs(local.x) * 0.8f)
        {
            bool fwd = local.z > 0f;
            want = fwd ? walkForwardState : walkBackState;
            clipSpeed = fwd ? clipSpeeds.x : clipSpeeds.y;
        }
        else
        {
            want = local.x > 0f ? strafeRightState : strafeLeftState;
            clipSpeed = clipSpeeds.z;
        }

        if (want != locoState && Time.time - locoSwitchTime > 0.2f)
        {
            animator.CrossFadeInFixedTime(want, 0.25f);
            locoState = want;
            locoSwitchTime = Time.time;
        }
        float target = clipSpeed > 0f ? Mathf.Clamp(speed / clipSpeed, 0.6f, 1.8f) : 1f;
        animator.speed = Mathf.MoveTowards(animator.speed, target, 4f * Time.deltaTime);
    }

    private bool GroundAt(Vector3 p)
    {
        return Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, controller.height + 2.5f,
                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private IEnumerator Throw()
    {
        throwing = true;
        float total = throwWeights.x + throwWeights.y + throwWeights.z;
        float r = Random.value * total;
        bool frost = r < throwWeights.x || r >= throwWeights.x + throwWeights.y;
        bool crimson = r >= throwWeights.x;
        string state = frost && crimson ? doubleThrowState : frost ? frostThrowState : crimsonThrowState;
        if (animator != null) { animator.speed = 1f; animator.CrossFadeInFixedTime(state, 0.08f, 0, 0f); }

        for (float t = 0f; t < releaseTime; t += Time.deltaTime)
        {
            if (InSnow || IsDead) { EndThrow(); yield break; }
            yield return null;
        }
        if (frost) Release(true, frost && crimson ? -3f : 0f);
        if (crimson) Release(false, frost && crimson ? 3f : 0f);

        for (float t = releaseTime; t < throwAnimLength; t += Time.deltaTime)
        {
            if (IsDead) yield break;
            yield return null;
        }
        EndThrow();
    }

    private void EndThrow()
    {
        throwing = false;
        throwRoutine = null;
        if (animator != null && !IsDead) animator.CrossFadeInFixedTime(idleState, 0.2f);
        locoState = idleState;
        locoSwitchTime = Time.time;
    }

    private void Release(bool frost, float yawOffset)
    {
        Transform hand = frost ? frostHand : crimsonHand;
        if (hand == null) return;
        Vector3 from = hand.position;
        Vector3 aim = AimPoint();
        var mover = target != null ? target.GetComponentInParent<FirstPersonController>() : null;
        float flight = Vector3.Distance(from, aim) / throwSpeed;
        if (mover != null) aim += new Vector3(mover.Velocity.x, 0f, mover.Velocity.z) * flight * 0.5f;
        flight = Vector3.Distance(from, aim) / throwSpeed;
        Vector3 v = (aim - from) / Mathf.Max(flight, 0.05f) + Vector3.up * (0.5f * daggerGravity * flight);
        v = Quaternion.AngleAxis(yawOffset, Vector3.up) * v;

        ThrownDagger d = ThrownDagger.Throw(this, hand, v, frost ? frostGlow : crimsonGlow, particleShader);
        flying.Add(d);
        SetHome(frost, false);
    }

    private void SetHome(bool frost, bool home)
    {
        if (frost) frostHome = home; else crimsonHome = home;
        Renderer r = frost ? frostRenderer : crimsonRenderer;
        if (r != null) r.enabled = home && !InSnow;
    }

    public void Catch(ThrownDagger d, bool frost)
    {
        flying.Remove(d);
        SetHome(frost, true);
        Transform hand = frost ? frostHand : crimsonHand;
        if (hand != null) MagicFx.Burst(hand.position, frost ? frostGlow : crimsonGlow, 12, 2.5f, 0.25f, 0.35f, particleShader);
        if (frostHome && crimsonHome) nextThrowTime = Mathf.Max(nextThrowTime, Time.time + throwCooldown * Random.Range(0.8f, 1.3f));
    }

    public float SpinSpeed => spinSpeed;
    public float DaggerGravity => daggerGravity;
    public int DaggerDamage => daggerDamage;
    public Vector2 DaggerKnockback => daggerKnockback;
    public float GroundedTime => groundedTime;
    public float ReturnSpeed => returnSpeed;
    public float MaxFlightTime => maxFlightTime;

    private IEnumerator SnowDodge()
    {
        InSnow = true;
        nextParryTime = Time.time + parryCooldown;
        if (throwRoutine != null) { StopCoroutine(throwRoutine); EndThrow(); }
        knockback = Vector3.zero;

        Vector3 feet = transform.position + controller.center - Vector3.up * (controller.height * 0.5f);
        SetVisible(false);
        MagicFx.Burst(feet + Vector3.up * 1.2f, new Color(1.3f, 1.4f, 1.6f, 1f), 60, 6f, 0.35f, 1f, particleShader);
        GameObject pile = SnowPile.Make(feet, 1f, snowColor);

        Vector3 spot = FindDodgeSpot();
        yield return new WaitForSeconds(snowTime * 0.5f);

        Vector3 spotFeet = spot + controller.center - Vector3.up * (controller.height * 0.5f);
        SnowPile.Melt(pile, 0.4f);
        float slide = snowTime * 0.3f, nextPuff = 0f;
        for (float t = 0f; t < slide; t += Time.deltaTime)
        {
            if (t >= nextPuff)
            {
                nextPuff = t + 0.03f;
                MagicFx.Burst(Vector3.Lerp(feet, spotFeet, t / slide) + Vector3.up * 0.3f, new Color(1.2f, 1.3f, 1.6f, 1f), 6, 1.5f, 0.3f, 0.5f, particleShader);
            }
            yield return null;
        }
        GameObject pile2 = SnowPile.Make(spotFeet, 1f, snowColor);
        yield return new WaitForSeconds(snowTime * 0.2f);

        controller.enabled = false;
        transform.position = spot;
        Vector3 look = AimPoint() - spot; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        controller.enabled = true;
        verticalVelocity = 0f;
        MagicFx.Burst(spotFeet + Vector3.up * 1.2f, new Color(1.3f, 1.4f, 1.6f, 1f), 50, 5f, 0.3f, 0.9f, particleShader);
        SnowPile.Melt(pile2, 0.5f);
        InSnow = false;
        SetVisible(true);
        for (float t = 0f; t < 0.25f && model != null; t += Time.deltaTime)
        {
            float k = t / 0.25f;
            model.localScale = modelRestScale * (Mathf.SmoothStep(0.3f, 1f, k) + 0.1f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (model != null) model.localScale = modelRestScale;
        nextThrowTime = Mathf.Max(nextThrowTime, Time.time + 0.6f);
    }

    private void SetVisible(bool on)
    {
        foreach (Renderer r in bodyRenderers) if (r != null) r.enabled = on;
        if (frostRenderer != null) frostRenderer.enabled = on && frostHome;
        if (crimsonRenderer != null) crimsonRenderer.enabled = on && crimsonHome;
    }

    private Vector3 FindDodgeSpot()
    {
        Vector3 centre = target != null ? target.position : transform.position;
        Vector3 away = transform.position - centre; away.y = 0f;
        float baseAngle = Mathf.Atan2(away.z, away.x);
        for (int i = 0; i < 20; i++)
        {
            float angle = baseAngle + Random.Range(0.6f, 1.6f) * (Random.value < 0.5f ? -1f : 1f);
            float r = Random.Range(dodgeDistance.x, dodgeDistance.y);
            Vector3 p = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
            if (!Physics.Raycast(new Vector3(p.x, centre.y + 15f, p.z), Vector3.down, out RaycastHit hit, 40f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (Mathf.Abs(hit.point.y - transform.position.y) > 6f) continue;
            FallingTile tile = hit.collider.GetComponentInParent<FallingTile>();
            if (tile != null && !tile.IsIdle) continue;
            p.y = hit.point.y + controller.height * 0.5f - controller.center.y + 0.05f;
            Vector3 c = p + controller.center;
            Vector3 a = c + Vector3.up * (controller.height * 0.5f - controller.radius);
            Vector3 b = c - Vector3.up * (controller.height * 0.5f - controller.radius - 0.1f);
            if (Physics.CheckCapsule(a, b, controller.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            return p;
        }
        return transform.position;
    }

    public bool TakeHit(int amount, Vector3 point)
    {
        if (IsDead || amount <= 0 || InSnow) return false;
        if (Time.time >= nextParryTime)
        {
            StartCoroutine(SnowDodge());
            return false;
        }
        Health -= amount;
        MagicFx.Burst(point, new Color(2f, 2.2f, 2.6f, 1f), 14, 4f, 0.2f, 0.3f, null);
        if (Health <= 0) Die();
        return true;
    }

    private bool hasted;

    public void ApplyHaste(float multiplier)
    {
        if (hasted || multiplier <= 0f) return;
        hasted = true;
        moveSpeed *= multiplier; strafeSpeed *= multiplier; throwCooldown /= multiplier;
    }

    public bool Heal(int amount)
    {
        if (IsDead || amount <= 0 || Health >= maxHealth) return false;
        Health = Mathf.Min(maxHealth, Health + amount);
        return true;
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        if (InSnow) return;
        knockback += new Vector3(impulse.x, 0f, impulse.z) * knockbackResistance;
        if (impulse.y > 0f) verticalVelocity = Mathf.Max(verticalVelocity, impulse.y * knockbackResistance);
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        StopAllCoroutines();
        foreach (ThrownDagger d in flying) if (d != null) d.Shatter();
        flying.Clear();
        Vector3 c = transform.position + controller.center;
        MagicFx.Burst(c, new Color(1.3f, 1.5f, 2f, 1f), 80, 8f, 0.6f, 1.3f, particleShader);
        MagicFx.Burst(c, frostGlow, 30, 6f, 0.4f, 1f, particleShader);
        SnowPile.Melt(SnowPile.Make(c - Vector3.up * (controller.height * 0.5f), 1.3f, snowColor), 2.5f);
        Sfx.PlayAt("enemy_die", transform.position, 1f, 0.7f);
        HeartPickup.TryDrop(transform.position);
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 0.8f, 1f);
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.DrawWireSphere(transform.position, maxDistance);
    }
}

public class ThrownDagger : MonoBehaviour
{
    private enum Phase { Flying, Grounded, Returning }

    private ElfBoss owner;
    private Transform home;
    private bool frost;
    private Color glow;
    private Shader shader;
    private Phase phase;
    private Vector3 velocity, spinAxis;
    private float phaseStart, returnSpeedNow;
    private bool hitPlayer;
    private TrailRenderer trail;
    private LineRenderer tether;
    private Light lamp;
    private readonly RaycastHit[] hits = new RaycastHit[12];
    private const float Radius = 0.35f;

    public static ThrownDagger Throw(ElfBoss owner, Transform hand, Vector3 velocity, Color glow, Shader shader)
    {
        GameObject go = Instantiate(hand.gameObject, hand.position, hand.rotation);
        go.name = hand.name + " (thrown)";
        go.transform.localScale = hand.lossyScale;
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        go.GetComponent<Renderer>().enabled = true;
        var d = go.AddComponent<ThrownDagger>();
        d.owner = owner; d.home = hand; d.velocity = velocity; d.glow = glow; d.shader = shader;
        d.frost = hand.name.Contains("Frost");
        d.Build();
        return d;
    }

    private void Build()
    {
        phase = Phase.Flying;
        phaseStart = Time.time;
        spinAxis = Vector3.Cross(velocity, Vector3.up).normalized;
        if (spinAxis.sqrMagnitude < 0.01f) spinAxis = Vector3.right;

        Material mat = MagicFx.GlowMaterial(shader);
        trail = gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = mat;
        trail.time = 0.22f;
        trail.widthMultiplier = 0.5f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(glow, 0f), new GradientColorKey(glow, 1f) },
                  new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        tether = gameObject.AddComponent<LineRenderer>();
        tether.sharedMaterial = MagicFx.BeamMaterial(shader);
        tether.positionCount = 2;
        tether.widthMultiplier = 0.08f;
        tether.startColor = tether.endColor = glow * 0.6f;
        tether.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tether.enabled = false;

        lamp = gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = glow / Mathf.Max(glow.maxColorComponent, 1f);
        lamp.range = 5f;
        lamp.intensity = 2.5f;
        lamp.shadows = LightShadows.None;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (owner == null || owner.IsDead || home == null) { Shatter(); return; }
        float spin = owner.SpinSpeed;

        switch (phase)
        {
            case Phase.Flying:
            {
                velocity += Vector3.down * owner.DaggerGravity * dt;
                Vector3 step = velocity * dt;
                if (Sweep(step, true, out RaycastHit hit))
                {
                    transform.position = hit.point + hit.normal * 0.15f;
                    Land();
                }
                else transform.position += step;
                if (Time.time - phaseStart > owner.MaxFlightTime) StartReturn();
                break;
            }
            case Phase.Grounded:
                spin *= 0.5f;
                if (Time.time - phaseStart >= owner.GroundedTime) StartReturn();
                break;
            case Phase.Returning:
            {
                Vector3 to = home.position - transform.position;
                float dist = to.magnitude;
                returnSpeedNow = Mathf.MoveTowards(returnSpeedNow, owner.ReturnSpeed, owner.ReturnSpeed * 2.5f * dt);
                Vector3 step = to.normalized * Mathf.Min(dist, returnSpeedNow * dt);
                if (!hitPlayer) Sweep(step, false, out _);
                transform.position += step;
                tether.SetPosition(0, transform.position);
                tether.SetPosition(1, home.position);
                tether.widthMultiplier = 0.05f + 0.04f * Mathf.Sin(Time.time * 40f);
                spin *= 1.4f;
                if (dist < 0.6f) { owner.Catch(this, frost); Destroy(gameObject); return; }
                break;
            }
        }
        transform.Rotate(spinAxis, spin * dt, Space.World);
    }

    private bool Sweep(Vector3 step, bool stopOnGround, out RaycastHit ground)
    {
        ground = default;
        float len = step.magnitude;
        if (len < 1e-5f) return false;
        int n = Physics.SphereCastNonAlloc(transform.position, Radius, step / len, hits, len,
                                           Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(owner.transform)) continue;
            if (c.GetComponentInParent<IDamageable>() != null) continue;
            PlayerHealth ph = c.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                if (!hitPlayer)
                {
                    hitPlayer = true;
                    if (ph.TakeDamage(owner.DaggerDamage, transform.position))
                    {
                        Vector3 flat = new Vector3(step.x, 0f, step.z).normalized;
                        c.GetComponentInParent<IKnockbackable>()?.ApplyKnockback(flat * owner.DaggerKnockback.x + Vector3.up * owner.DaggerKnockback.y);
                    }
                    MagicFx.Burst(transform.position, glow, 16, 4f, 0.25f, 0.35f, shader);
                    if (phase == Phase.Flying) velocity = -velocity * 0.15f + Vector3.up * 3f;
                }
                continue;
            }
            if (stopOnGround && hits[i].distance < best && hits[i].distance > 0f) { best = hits[i].distance; ground = hits[i]; found = true; }
        }
        return found;
    }

    private void Land()
    {
        phase = Phase.Grounded;
        phaseStart = Time.time;
        velocity = Vector3.zero;
        MagicFx.Burst(transform.position, glow, 24, 5f, 0.3f, 0.5f, shader);
        MagicFx.Burst(transform.position, new Color(1.2f, 1.25f, 1.4f, 1f), 10, 3f, 0.2f, 0.6f, shader);
    }

    private void StartReturn()
    {
        phase = Phase.Returning;
        phaseStart = Time.time;
        hitPlayer = false;
        returnSpeedNow = 3f;
        tether.enabled = true;
        MagicFx.Burst(transform.position, glow, 14, 3f, 0.25f, 0.4f, shader);
    }

    public void Shatter()
    {
        if (this == null) return;
        MagicFx.Burst(transform.position, glow, 20, 4f, 0.25f, 0.5f, shader);
        Destroy(gameObject);
    }
}

public static class SnowPile
{
    private static Material material;

    public static GameObject Make(Vector3 feet, float size, Color color)
    {
        if (material == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(lit != null ? lit : Shader.Find("Standard"));
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", 0.35f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.12f, 0.16f, 0.25f, 1f));
        }
        var root = new GameObject("Snow Pile");
        root.transform.position = feet;
        var heap = root.AddComponent<SnowHeap>();
        int lumps = 7;
        for (int i = 0; i < lumps; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(root.transform, false);
            float a = i * Mathf.PI * 2f / (lumps - 1);
            bool centre = i == lumps - 1;
            float r = centre ? 0f : Random.Range(0.35f, 0.6f) * size;
            s.transform.localPosition = new Vector3(Mathf.Cos(a) * r, centre ? 0.15f * size : 0.05f, Mathf.Sin(a) * r);
            float w = (centre ? 1.6f : Random.Range(0.7f, 1f)) * size;
            s.transform.localScale = new Vector3(w, w * (centre ? 0.75f : 0.45f), w);
            s.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var mr = s.GetComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        heap.Grow(0.15f);
        return root;
    }

    public static void Melt(GameObject pile, float time)
    {
        if (pile != null) pile.GetComponent<SnowHeap>().Melt(time);
    }

    private class SnowHeap : MonoBehaviour
    {
        private float growTime = 0.15f, meltTime = -1f, meltStart, start;
        public void Grow(float t) { growTime = t; start = Time.time; transform.localScale = new Vector3(1f, 0.01f, 1f); }
        public void Melt(float t) { meltTime = t; meltStart = Time.time; }
        private void Update()
        {
            float y = Mathf.Clamp01((Time.time - start) / Mathf.Max(growTime, 0.01f));
            float xz = 1f;
            if (meltTime >= 0f)
            {
                float m = Mathf.Clamp01((Time.time - meltStart) / Mathf.Max(meltTime, 0.01f));
                y *= 1f - m;
                xz = 1f + 0.3f * m;
                if (m >= 1f) { Destroy(gameObject); return; }
            }
            transform.localScale = new Vector3(xz, Mathf.Max(y, 0.01f), xz);
        }
    }
}
