using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CharacterController))]
public class MageBoss : MonoBehaviour, IKnockbackable, IDamageable
{
    public enum Spell { Fireball, Heal, Frost, Arrows }

    [Tooltip("What to cast at. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;
    [Tooltip("URP 'Particles/Unlit' shader (spell orbs and sparks).")]
    [SerializeField] private Shader particleShader;

    [Header("Model")]
    [Tooltip("The boss model (MageBoss.fbx instance). Found from the skinned mesh if empty.")]
    [SerializeField] private Transform model;
    [Tooltip("Animator on the model. Found in children if empty.")]
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string attackState = "Attack";
    [Tooltip("Markers at the fingertips.")]
    [SerializeField] private string leftHandName = "Hand_L";
    [SerializeField] private string rightHandName = "Hand_R";
    [Tooltip("The spell gathers this far above the point between the raised hands (clear of the hood).")]
    [SerializeField] private float castPointLift = 5.6f;

    [Header("Floating")]
    [Tooltip("Gap between the bottom of the robe and the ground.")]
    [SerializeField] private float hoverHeight = 0.8f;
    [SerializeField] private float hoverStiffness = 4f;
    [SerializeField] private float gravity = -25f;
    [Tooltip("Slow up-and-down drift of the model.")]
    [SerializeField] private float bobAmount = 0.5f;
    [SerializeField] private float bobSpeed = 1.1f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.6f;
    [SerializeField] private float strafeSpeed = 1.8f;
    [SerializeField] private float turnSpeed = 60f;
    [Tooltip("Drifts away when the player is closer than this.")]
    [SerializeField] private float minDistance = 18f;
    [Tooltip("Drifts toward the player when they're further than this.")]
    [SerializeField] private float maxDistance = 32f;
    [SerializeField] private Vector2 strafeSwitchTime = new Vector2(2f, 4.5f);
    [Tooltip("Don't float out over edges by itself (it can still be knocked off).")]
    [SerializeField] private bool avoidLedges = true;

    [Header("Casting")]
    [Tooltip("Only casts when the player is within this distance.")]
    [SerializeField] private float attackRange = 60f;
    [SerializeField] private float firstCastDelay = 3f;
    [Tooltip("Time between the end of one spell and the start of the next (randomised a little).")]
    [SerializeField] private float attackCooldown = 2.8f;
    [Tooltip("From raising the arms to the spell going off. The arms are fully up after ~0.55 s.")]
    [SerializeField] private float castTime = 1.1f;
    [Tooltip("Arms stay up this long after the spell goes off, then lower.")]
    [SerializeField] private float recoverTime = 0.5f;
    [Tooltip("Relative chance of red / green / blue. Green is only cast when an enemy (or the boss) is hurt.")]
    [SerializeField] private Vector3 spellWeights = new Vector3(1f, 0.9f, 0.8f);
    [Tooltip("Never casts the same spell more than this many times in a row.")]
    [SerializeField] private int maxRepeats = 2;
    [Tooltip("Size of the glow in each hand while casting.")]
    [SerializeField] private float handGlowRadius = 0.35f;
    [Tooltip("A shove harder than this cancels the spell.")]
    [SerializeField] private float interruptKnockback = 6f;

    [Header("Red: fireball")]
    [ColorUsage(false, true)] [SerializeField] private Color fireColor = new Color(3.5f, 1.0f, 0.25f, 1f);
    [SerializeField] private float fireballRadius = 4.8f;
    [SerializeField] private float fireballSpeed = 33f;
    [Tooltip("How hard it curves after the player (degrees per second), and for how long.")]
    [SerializeField] private float fireballHoming = 70f;
    [SerializeField] private float fireballHomingTime = 1.2f;
    [SerializeField] private int fireballDamage = 1;
    [SerializeField] private Vector2 fireballKnockback = new Vector2(11f, 4f);

    [Header("Green: heal")]
    [ColorUsage(false, true)] [SerializeField] private Color healColor = new Color(0.6f, 3.2f, 0.9f, 1f);
    [Tooltip("Heals enemies within this distance of the boss (the whole court).")]
    [SerializeField] private float healRadius = 60f;
    [SerializeField] private int healAmount = 2;
    [SerializeField] private int selfHealAmount = 3;
    [SerializeField] private float healMoteSpeed = 20f;

    [Header("Blue: frost")]
    [ColorUsage(false, true)] [SerializeField] private Color frostColor = new Color(0.6f, 1.5f, 3.6f, 1f);
    [SerializeField] private float frostRadius = 4.2f;
    [SerializeField] private float frostSpeed = 28f;
    [SerializeField] private float frostHoming = 90f;
    [SerializeField] private float frostHomingTime = 1.6f;
    [Tooltip("The player moves at this fraction of their normal speed while slowed.")]
    [Range(0.05f, 1f)] [SerializeField] private float slowFactor = 0.45f;
    [SerializeField] private float slowDuration = 4.5f;

    [SerializeField] private float spellRange = 90f;

    [Header("White: arrow rain")]
    [ColorUsage(false, true)] [SerializeField] private Color arrowColor = new Color(2.6f, 2.6f, 3f, 1f);
    [Tooltip("Relative chance of the arrow rain (next to the red / green / blue weights).")]
    [SerializeField] private float arrowWeight = 0.9f;
    [Tooltip("Radius of the marked area on the ground.")]
    [SerializeField] private float arrowRadius = 6.5f;
    [Tooltip("How long the danger area shows before the arrows land.")]
    [SerializeField] private float arrowWarning = 1.4f;
    [SerializeField] private int arrowCount = 55;
    [SerializeField] private float arrowRainTime = 1.3f;
    [SerializeField] private int arrowDamage = 1;
    [SerializeField] private float arrowSkyHeight = 20f;

    [Header("Gold: haste (once, at half health)")]
    [ColorUsage(false, true)] [SerializeField] private Color hasteColor = new Color(3.2f, 2.2f, 0.5f, 1f);
    [SerializeField] private float hasteCircleDiameter = 46f;
    [Tooltip("Every other enemy on the court moves (and attacks) this much faster.")]
    [SerializeField] private float hasteMultiplier = 1.5f;

    [Header("Knockback")]
    [Tooltip("Fraction of any shove that actually moves it.")]
    [Range(0f, 1f)] [SerializeField] private float knockbackResistance = 0.25f;
    [SerializeField] private float knockbackDrag = 9f;

    [Header("Health")]
    [SerializeField] private int maxHealth = 30;
    [Tooltip("Name on the boss bar at the top of the screen.")]
    [SerializeField] private string displayName = "The Archmage";

    [Header("Falling")]
    [SerializeField] private float killHeight = -15f;
    [SerializeField] private bool dieOnFall = true;

    public event System.Action<MageBoss> Died;
    public event System.Action<Spell> CastStarted;

    public bool IsDead { get; private set; }
    public bool IsCasting { get; private set; }
    public float KillHeight { get => killHeight; set => killHeight = value; }
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;

    private CharacterController controller;
    private CharacterController targetController;
    private PlayerHealth targetHealth;
    private FirstPersonController targetMover;
    private Transform handL, handR;
    private Vector3 modelRestPos;
    private float bobPhase;

    private float verticalVelocity;
    private Vector3 knockback;
    private bool supported;
    private float strafeSign = 1f;
    private float nextStrafeSwitch;
    private float nextAttackTime;

    private Spell lastSpell;
    private int repeatCount;
    private Coroutine castRoutine;
    private MagicOrb glowL, glowR, spellOrb;
    private float glowSize, spellSize;
    private bool interrupted;
    private MagicCircle crown;
    private Renderer bodyRenderer;
    private float crownY = float.NaN;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = maxHealth;
        if (model == null)
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) model = smr.transform.parent;
        }
        if (model != null) modelRestPos = model.localPosition;
        bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == leftHandName) handL = t;
            else if (t.name == rightHandName) handR = t;
        }
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animatorController != null) animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.Play(idleState, 0, Random.value);
        }
        bobPhase = Random.value * 10f;
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
        nextAttackTime = Time.time + firstCastDelay;
    }

    private void Start()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
        if (target != null)
        {
            targetController = target.GetComponentInParent<CharacterController>();
            targetHealth = target.GetComponentInParent<PlayerHealth>();
            targetMover = target.GetComponentInParent<FirstPersonController>();
        }
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        BossHealthBar.Show(this, displayName);
    }

    private Vector3 AimPoint()
    {
        if (targetController != null) return targetController.bounds.center + Vector3.up * 0.2f;
        return target.position;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector3 move = Vector3.zero;

        if (target != null)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 dir = distance > 0.01f ? toTarget / distance : transform.forward;

            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(dir, Vector3.up), turnSpeed * (IsCasting ? 0.6f : 1f) * dt);

            if (Time.time >= nextStrafeSwitch)
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
            }

            float radial = distance < minDistance ? -1f : distance > maxDistance ? 1f : 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            move = (dir * (radial * moveSpeed) + right * (strafeSign * strafeSpeed)) * (IsCasting ? 0.25f : 1f);

            if (avoidLedges && supported && move.sqrMagnitude > 0.01f &&
                !GroundBelow(transform.position + move.normalized * (controller.radius + 1f), out _))
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
                move = Vector3.zero;
            }

            if (!IsCasting && !hastePending && targetHealth != null && Time.time >= nextAttackTime && distance <= attackRange &&
                supported && knockback.magnitude < 1f)
                castRoutine = StartCoroutine(Cast(ChooseSpell()));
        }

        if (IsCasting && knockback.magnitude > interruptKnockback) interrupted = true;

        float control = 1f - Mathf.Clamp01(knockback.magnitude / Mathf.Max(moveSpeed, 0.01f));
        move *= control;

        supported = GroundBelow(transform.position, out float groundY);
        if (supported)
        {
            float bottomOffset = controller.height * 0.5f - controller.center.y;
            float wantY = groundY + bottomOffset + hoverHeight;
            float spring = (wantY - transform.position.y) * hoverStiffness;
            verticalVelocity = Mathf.MoveTowards(verticalVelocity, spring, 40f * dt);
        }
        else verticalVelocity += gravity * dt;

        controller.Move((move + knockback + Vector3.up * verticalVelocity) * dt);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, knockbackDrag * dt);

        if (transform.position.y < killHeight && dieOnFall) Die();
    }

    private bool GroundBelow(Vector3 point, out float groundY)
    {
        float bottomOffset = controller.height * 0.5f - controller.center.y;
        float reach = bottomOffset + hoverHeight + 4f;
        RaycastHit[] rh = Physics.RaycastAll(point + Vector3.up * 0.2f, Vector3.down, reach + 0.2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        groundY = 0f;
        foreach (RaycastHit h in rh)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || (target != null && t.IsChildOf(target.root))) continue;
            if (h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.distance < best) { best = h.distance; groundY = h.point.y; }
        }
        return best < float.MaxValue;
    }

    private Color SpellColor(Spell s) => s == Spell.Fireball ? fireColor : s == Spell.Heal ? healColor :
                                         s == Spell.Arrows ? arrowColor : frostColor;

    private Spell ChooseSpell()
    {
        float missing = MissingHealthOnCourt();
        float wRed = spellWeights.x;
        float wGreen = missing > 0f ? spellWeights.y * Mathf.Clamp(missing / 4f, 0.5f, 2.5f) : 0f;
        float wBlue = spellWeights.z * (targetMover != null && targetMover.SlowRemaining01 > 0.3f ? 0.25f : 1f);
        float wWhite = arrowWeight * (targetMover != null && targetMover.SlowRemaining01 > 0.3f ? 1.6f : 1f);
        if (repeatCount >= maxRepeats)
        {
            if (lastSpell == Spell.Fireball) wRed = 0f;
            else if (lastSpell == Spell.Heal) wGreen = 0f;
            else if (lastSpell == Spell.Arrows) wWhite = 0f;
            else wBlue = 0f;
        }
        float total = wRed + wGreen + wBlue + wWhite;
        Spell pick;
        if (total <= 0f) pick = Spell.Fireball;
        else
        {
            float r = Random.value * total;
            pick = r < wRed ? Spell.Fireball : r < wRed + wGreen ? Spell.Heal : r < wRed + wGreen + wBlue ? Spell.Frost : Spell.Arrows;
        }
        repeatCount = pick == lastSpell ? repeatCount + 1 : 1;
        lastSpell = pick;
        return pick;
    }

    private float MissingHealthOnCourt()
    {
        float missing = maxHealth - Health;
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>())
        {
            if (mb == this || !(mb is IDamageable d) || d.Health <= 0) continue;
            if ((mb.transform.position - transform.position).sqrMagnitude > healRadius * healRadius) continue;
            missing += d.MaxHealth - d.Health;
        }
        return missing;
    }

    private Vector3 HandPoint(Transform hand, float side)
    {
        if (hand != null) return hand.position;
        return transform.position + Vector3.up * (controller.height * 0.4f) + transform.right * side * 4f;
    }

    private Vector3 CastPoint()
    {
        Vector3 mid = (HandPoint(handL, -1f) + HandPoint(handR, 1f)) * 0.5f;
        return mid + Vector3.up * castPointLift + transform.forward * 0.3f;
    }

    private Vector3 CrownPoint()
    {
        float top = transform.position.y + controller.center.y + controller.height * 0.5f;
        if (bodyRenderer != null) top = Mathf.Max(top, bodyRenderer.bounds.max.y);
        if (spellOrb != null) top = Mathf.Max(top, spellOrb.transform.position.y + spellSize);
        float want = top + 2f;
        crownY = float.IsNaN(crownY) ? want : Mathf.MoveTowards(crownY, Mathf.Max(want, crownY - 0.5f * Time.deltaTime), 12f * Time.deltaTime);
        return new Vector3(transform.position.x, crownY, transform.position.z);
    }

    private void OpenCrown(Color color, float diameter, float maxTime)
    {
        CloseCrown();
        crownY = float.NaN;
        crown = MagicCircle.Create(diameter, color, particleShader).CloseAfter(maxTime);
        crown.SetPose(CrownPoint(), Vector3.up);
    }

    private void CloseCrown()
    {
        if (crown != null) crown.Close();
        crown = null;
    }

    private IEnumerator Cast(Spell spell)
    {
        IsCasting = true;
        interrupted = false;
        Color c = SpellColor(spell);
        OpenCrown(c * 1.1f, 11f, castTime + recoverTime + 1f);
        if (animator != null) animator.CrossFadeInFixedTime(attackState, 0.1f, 0, 0f);
        glowL = MagicOrb.Create(HandPoint(handL, -1f), c, particleShader);
        glowR = MagicOrb.Create(HandPoint(handR, 1f), c, particleShader);
        CastStarted?.Invoke(spell);

        float spellMax = spell == Spell.Fireball ? fireballRadius : spell == Spell.Frost ? frostRadius : 1.2f;
        for (float t = 0f; t < castTime; t += Time.deltaTime)
        {
            if (interrupted || IsDead) { Fizzle(); yield break; }
            float k = t / castTime;
            glowSize = handGlowRadius * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.5f)) * (1f + 0.15f * Mathf.Sin(t * 30f));
            if (k > 0.4f && spellOrb == null)
            {
                spellOrb = MagicOrb.Create(CastPoint(), c, particleShader);
                MagicFx.Burst(CastPoint(), c * 0.6f, 20, 4f, 0.7f, 0.5f, particleShader);
            }
            spellSize = spellMax * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, k));
            yield return null;
        }

        if (glowL != null) { glowL.Pop(0.3f); glowL = null; }
        if (glowR != null) { glowR.Pop(0.3f); glowR = null; }
        MagicOrb orb = spellOrb;
        spellOrb = null;
        Vector3 from = CastPoint();
        if (orb != null) orb.transform.position = from;
        switch (spell)
        {
            case Spell.Fireball: LaunchAtPlayer(orb, fireballSpeed, fireballHoming, fireballHomingTime, fireballDamage, fireballKnockback, null); break;
            case Spell.Frost: LaunchAtPlayer(orb, frostSpeed, frostHoming, frostHomingTime, 0, Vector2.zero, FrostHit); break;
            case Spell.Heal:
                if (orb != null) orb.Pop(1.5f);
                HealCourt(from);
                break;
            case Spell.Arrows:
                if (orb != null) orb.Pop(1.5f);
                CastArrowRain(from);
                break;
        }

        for (float t = 0f; t < recoverTime; t += Time.deltaTime)
        {
            if (IsDead) yield break;
            yield return null;
        }
        EndCast(attackCooldown);
    }

    private void LaunchAtPlayer(MagicOrb orb, float speed, float homing, float homingTime, int damage, Vector2 kb,
                                System.Action<PlayerHealth> onHit)
    {
        if (orb == null) return;
        orb.SetSize(Mathf.Max(spellSize, 0.4f));
        Vector3 dir = (AimPoint() - orb.transform.position).normalized;
        orb.HitPlayer = onHit;
        orb.SplashRadius = spellSize * 1.15f;
        orb.ImpactShake = lastSpell == Spell.Fireball ? 0.8f : 0.6f;
        orb.Launch(dir * speed, target, homing, homingTime, damage, kb, transform, spellRange);
        MagicFx.Burst(orb.transform.position, SpellColor(lastSpell), 30, 8f, 0.7f, 0.5f, particleShader);
    }

    private void CastArrowRain(Vector3 from)
    {
        if (target == null) return;
        Vector3 at = target.position;
        if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            at = hit.point;
        MagicFx.Burst(from, arrowColor, 60, 14f, 0.9f, 0.7f, particleShader);
        ArrowRain.Create(at, arrowRadius, arrowWarning, arrowCount, arrowRainTime, arrowDamage, arrowSkyHeight,
                         arrowColor, particleShader, transform);
    }

    private bool hasteDone, hastePending;

    private IEnumerator HasteCircle()
    {
        while (IsCasting && !IsDead) yield return null;
        if (IsDead) yield break;
        hastePending = false;
        IsCasting = true;
        interrupted = false;
        if (animator != null) animator.CrossFadeInFixedTime(attackState, 0.1f, 0, 0f);
        glowL = MagicOrb.Create(HandPoint(handL, -1f), hasteColor, particleShader);
        glowR = MagicOrb.Create(HandPoint(handR, 1f), hasteColor, particleShader);
        if (RuneStoneProgress.Instance != null) RuneStoneProgress.Instance.Banner("The Archmage hastens its allies!", 3f);

        Vector3 feet = transform.position + controller.center - Vector3.up * (controller.height * 0.5f + hoverHeight);
        if (GroundBelow(transform.position, out float gy)) feet.y = gy;
        MagicCircle ground = MagicCircle.Create(hasteCircleDiameter, hasteColor, particleShader).CloseAfter(castTime * 1.4f + 1.6f);
        ground.SetPose(feet + Vector3.up * 0.1f, Vector3.down);
        OpenCrown(hasteColor * 1.2f, hasteCircleDiameter * 0.35f, castTime * 1.4f + recoverTime + 0.8f);

        for (float t = 0f; t < castTime * 1.4f; t += Time.deltaTime)
        {
            if (IsDead) { ground.Close(); CloseCrown(); yield break; }
            glowSize = handGlowRadius * 1.6f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.5f));
            if (Random.value < 0.3f)
                MagicFx.Burst(feet + Random.insideUnitSphere.normalized * hasteCircleDiameter * 0.45f * Random.value + Vector3.up * 0.3f,
                              hasteColor * 0.6f, 4, 3f, 0.4f, 0.7f, particleShader);
            yield return null;
        }

        if (glowL != null) { glowL.Pop(0.6f); glowL = null; }
        if (glowR != null) { glowR.Pop(0.6f); glowR = null; }
        Vector3 from = CastPoint();
        MagicFx.Burst(from, hasteColor, 90, 16f, 1.4f, 1f, particleShader);
        MagicFx.Burst(feet + Vector3.up * 0.5f, hasteColor * 0.8f, 120, 20f, 1.2f, 1.1f, particleShader);
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>())
        {
            if (mb == this || !(mb is IHasteable) || !(mb is IDamageable d) || d.Health <= 0) continue;
            StartCoroutine(Mote(from, mb, hasteColor, () =>
            {
                ((IHasteable)mb).ApplyHaste(hasteMultiplier);
                if (mb.GetComponent<HasteAura>() == null) mb.gameObject.AddComponent<HasteAura>().Setup(hasteColor, particleShader);
            }));
        }

        for (float t = 0f; t < recoverTime + 0.4f; t += Time.deltaTime)
        {
            if (IsDead) break;
            yield return null;
        }
        CloseCrown();
        if (!IsDead) EndCast(attackCooldown);
    }

    private IEnumerator Mote(Vector3 from, MonoBehaviour enemy, Color color, System.Action onArrive)
    {
        MagicOrb mote = MagicOrb.Create(from, color, particleShader);
        mote.SetSize(0.35f);
        mote.Launch(Vector3.zero, null, 0f, 0f, 0, Vector2.zero, transform, 1e5f);
        float t = 0f;
        while (true)
        {
            if (enemy == null) { if (mote != null) mote.Pop(0.3f); yield break; }
            Vector3 end = EnemyCentre(enemy);
            float duration = Mathf.Max(0.35f, Vector3.Distance(from, end) / healMoteSpeed);
            t += Time.deltaTime / duration;
            float k = Mathf.Clamp01(t);
            if (mote != null) mote.transform.position = Vector3.Lerp(from, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 6f);
            if (k >= 1f) break;
            yield return null;
        }
        if (mote != null) mote.Pop(0.7f);
        onArrive?.Invoke();
        MagicFx.Burst(EnemyCentre(enemy), color, 24, 3f, 0.35f, 0.7f, particleShader);
    }

    private void FrostHit(PlayerHealth player)
    {
        if (player == null || targetMover == null) return;
        PlayerShield shield = player.GetComponent<PlayerShield>();
        Vector3 from = CastPoint();
        if (shield != null && shield.TryBlock(from)) return;
        if (PlayerSword.Active != null && PlayerSword.Active.TryBlock(from)) return;
        targetMover.ApplySlow(slowFactor, slowDuration);
        FrostOverlay.Show(targetMover, frostColor);
        MagicFx.Burst(AimPoint(), frostColor, 30, 3f, 0.35f, 0.8f, particleShader);
    }

    private void HealCourt(Vector3 from)
    {
        MagicFx.Burst(from, healColor, 70, 12f, 1.4f, 1f, particleShader);
        MagicFx.Burst(transform.position + Vector3.up * (controller.center.y - controller.height * 0.4f), healColor * 0.7f, 60, 12f, 1.2f, 0.9f, particleShader);
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>())
        {
            if (mb == this || !(mb is IDamageable d) || d.Health <= 0) continue;
            if ((mb.transform.position - transform.position).sqrMagnitude > healRadius * healRadius) continue;
            StartCoroutine(HealMote(from, mb, d, healAmount));
        }
        StartCoroutine(HealMote(from, this, this, selfHealAmount));
    }

    private IEnumerator HealMote(Vector3 from, MonoBehaviour enemy, IDamageable d, int amount)
    {
        MagicOrb mote = MagicOrb.Create(from, healColor, particleShader);
        mote.SetSize(0.3f);
        mote.Launch(Vector3.zero, null, 0f, 0f, 0, Vector2.zero, transform, 1e5f);
        Vector3 start = from;
        float t = 0f;
        while (true)
        {
            if (enemy == null || d.Health <= 0) { if (mote != null) mote.Pop(0.3f); yield break; }
            Vector3 end = EnemyCentre(enemy);
            float duration = Mathf.Max(0.35f, Vector3.Distance(start, end) / healMoteSpeed);
            t += Time.deltaTime / duration;
            float k = Mathf.Clamp01(t);
            Vector3 p = Vector3.Lerp(start, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 5f);
            if (mote != null) mote.transform.position = p;
            if (k >= 1f) break;
            yield return null;
        }
        if (mote != null) mote.Pop(0.6f);
        d.Heal(amount);
        MagicFx.Burst(EnemyCentre(enemy), healColor, 18, 2.5f, 0.3f, 0.7f, particleShader);
    }

    private static Vector3 EnemyCentre(MonoBehaviour enemy)
    {
        var cc = enemy.GetComponent<CharacterController>();
        return cc != null ? cc.bounds.center : enemy.transform.position;
    }

    private void Fizzle()
    {
        if (glowL != null) { glowL.Pop(0.4f); glowL = null; }
        if (glowR != null) { glowR.Pop(0.4f); glowR = null; }
        if (spellOrb != null) { spellOrb.Pop(0.6f); spellOrb = null; }
        EndCast(attackCooldown * 0.5f);
    }

    private void EndCast(float cooldown)
    {
        CloseCrown();
        IsCasting = false;
        castRoutine = null;
        nextAttackTime = Time.time + cooldown * Random.Range(0.85f, 1.2f);
        if (animator != null && !IsDead) animator.CrossFadeInFixedTime(idleState, 0.35f);
    }

    private void LateUpdate()
    {
        if (model != null)
            model.localPosition = modelRestPos + Vector3.up * (Mathf.Sin((Time.time + bobPhase) * bobSpeed) * bobAmount);
        if (glowL != null) { glowL.transform.position = HandPoint(handL, -1f); glowL.SetSize(glowSize); }
        if (glowR != null) { glowR.transform.position = HandPoint(handR, 1f); glowR.SetSize(glowSize); }
        if (spellOrb != null) { spellOrb.transform.position = CastPoint(); spellOrb.SetSize(spellSize); }
        if (crown != null) crown.SetPose(CrownPoint(), Vector3.up);
    }

    public bool TakeHit(int amount, Vector3 point)
    {
        if (IsDead || amount <= 0) return false;
        Health -= amount;
        MagicFx.Burst(point, new Color(2.4f, 2f, 1.4f, 1f), 18, 5f, 0.35f, 0.35f, null);
        if (Health <= 0) { Die(); return true; }
        if (!hasteDone && Health <= maxHealth / 2)
        {
            hasteDone = true;
            hastePending = true;
            StartCoroutine(HasteCircle());
        }
        return true;
    }

    public bool Heal(int amount)
    {
        if (IsDead || amount <= 0 || Health >= maxHealth) return false;
        Health = Mathf.Min(maxHealth, Health + amount);
        return true;
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        knockback += new Vector3(impulse.x, 0f, impulse.z) * knockbackResistance;
        if (impulse.y > 0f) verticalVelocity = Mathf.Max(verticalVelocity, impulse.y * knockbackResistance);
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (castRoutine != null) StopCoroutine(castRoutine);
        if (glowL != null) glowL.Pop(0.4f);
        if (glowR != null) glowR.Pop(0.4f);
        if (spellOrb != null) spellOrb.Pop(0.6f);
        CloseCrown();
        Vector3 c = transform.position + controller.center;
        MagicFx.Burst(c, new Color(1.6f, 0.4f, 3f, 1f), 140, 16f, 2.5f, 1.8f, particleShader);
        MagicFx.Burst(c + Vector3.up * 4f, fireColor, 80, 12f, 1.6f, 1.4f, particleShader);
        Sfx.PlayAt("enemy_die", transform.position, 1f, 0.7f);
        HeartPickup.TryDrop(transform.position);
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 0.3f, 1f);
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.color = new Color(0.45f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, maxDistance);
        Gizmos.color = new Color(0.4f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, healRadius);
    }
}

public class FrostOverlay : MonoBehaviour
{
    private static FrostOverlay instance;
    private FirstPersonController player;
    private RawImage image;
    private Color tint;
    private float hitFlash;

    public static void Show(FirstPersonController player, Color hdrColor)
    {
        if (instance == null)
        {
            instance = new GameObject("Frost Overlay").AddComponent<FrostOverlay>();
            instance.Build();
        }
        instance.player = player;
        Color c = hdrColor / Mathf.Max(hdrColor.maxColorComponent, 1f);
        instance.tint = Color.Lerp(c, Color.white, 0.45f);
        instance.hitFlash = 1f;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var go = new GameObject("Frost");
        go.transform.SetParent(transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        image = go.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = MakeFrostTexture(256);
        image.enabled = false;
    }

    private static Texture2D MakeFrostTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (size - 1f) * 2f - 1f, v = y / (size - 1f) * 2f - 1f;
                float r = Mathf.Sqrt(u * u * 0.85f + v * v);
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.21f + 40f, y * 0.21f) * 0.4f;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, r + (n - 0.5f) * 0.35f));
                float spark = Mathf.PerlinNoise(x * 0.5f + 7f, y * 0.5f) > 0.72f ? 0.35f : 0f;
                float a = Mathf.Clamp01(edge * (0.75f + spark));
                byte w = (byte)(200 + 55 * n);
                px[y * size + x] = new Color32(w, w, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private void Update()
    {
        float left = player != null ? player.SlowRemaining01 : 0f;
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, Time.deltaTime * 2.5f);
        float a = Mathf.Clamp01(Mathf.Sqrt(left) * 0.85f + hitFlash * 0.3f);
        image.enabled = a > 0.01f;
        image.color = new Color(tint.r, tint.g, tint.b, a);
    }
}

public class BossHealthBar : MonoBehaviour
{
    private const float Width = 960f, Height = 26f;
    private IDamageable boss;
    private MonoBehaviour bossBehaviour;
    private CanvasGroup group;
    private RectTransform fill, trail, root;
    private Image fillImage, flash;
    private float shown = -1f, trailValue = 1f, trailHold, fade, shake;
    private int lastHealth;
    private Color fillColor = new Color(0.62f, 0.2f, 0.95f, 1f);
    private Color healColor = new Color(0.4f, 1f, 0.5f, 1f);
    private float healGlow;

    public static BossHealthBar Show(MonoBehaviour bossBehaviour, string name, Color? color = null)
    {
        var bar = new GameObject("Boss Health Bar").AddComponent<BossHealthBar>();
        bar.bossBehaviour = bossBehaviour;
        bar.boss = (IDamageable)bossBehaviour;
        bar.lastHealth = bar.boss.Health;
        if (color.HasValue) bar.fillColor = color.Value;
        bar.Build(name);
        return bar;
    }

    private void Build(string name)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 35;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        root = Rect("Bar", transform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(Width + 8f, Height + 8f));
        Img(root, new Color(0.03f, 0.01f, 0.06f, 0.9f));
        RectTransform inner = Rect("Inner", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, Height));
        Img(inner, new Color(0.12f, 0.05f, 0.16f, 1f));
        trail = Rect("Trail", inner, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Width, Height));
        trail.pivot = new Vector2(0f, 0.5f);
        Img(trail, new Color(1f, 0.85f, 0.95f, 0.85f));
        fill = Rect("Fill", inner, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Width, Height));
        fill.pivot = new Vector2(0f, 0.5f);
        fillImage = Img(fill, fillColor);
        RectTransform shine = Rect("Shine", fill, new Vector2(0.5f, 1f), new Vector2(0f, -Height * 0.2f), new Vector2(0f, Height * 0.3f));
        shine.anchorMin = new Vector2(0f, 1f); shine.anchorMax = new Vector2(1f, 1f);
        Img(shine, new Color(1f, 1f, 1f, 0.18f));
        RectTransform flashRt = Rect("Flash", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width + 8f, Height + 8f));
        flash = Img(flashRt, new Color(1f, 1f, 1f, 0f));

        RectTransform label = Rect("Name", root, new Vector2(0.5f, 1f), new Vector2(0f, 26f), new Vector2(Width, 44f));
        label.gameObject.AddComponent<RawImage>();
        var text = label.gameObject.AddComponent<PixelText>();
        text.fontSize = 30;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color32(220, 170, 255, 255);
        text.text = name.ToUpperInvariant();
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static Image Img(RectTransform rt, Color c)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (boss == null) boss = bossBehaviour as IDamageable;
        bool alive = bossBehaviour != null && boss != null && boss.Health > 0;
        float target = alive ? Mathf.Clamp01((float)boss.Health / Mathf.Max(1, boss.MaxHealth)) : 0f;

        if (shown < 0f) { shown = 0f; trailValue = 0f; }
        if (alive)
        {
            int h = boss.Health;
            if (h < lastHealth) { flash.color = new Color(1f, 1f, 1f, 0.55f); shake = 1f; trailHold = 0.5f; }
            else if (h > lastHealth) healGlow = 1f;
            lastHealth = h;
        }

        shown = target < shown ? target : Mathf.MoveTowards(shown, target, dt * (fade < 1f ? 0.8f : 0.6f));
        trailHold -= dt;
        if (trailValue < shown) trailValue = shown;
        else if (trailHold <= 0f) trailValue = Mathf.MoveTowards(trailValue, shown, dt * 0.5f);
        fill.sizeDelta = new Vector2(Width * shown, Height);
        trail.sizeDelta = new Vector2(Width * trailValue, Height);

        healGlow = Mathf.MoveTowards(healGlow, 0f, dt * 1.5f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
        Color low = Color.Lerp(fillColor, new Color(0.95f, 0.25f, 0.35f, 1f), Mathf.Clamp01(1f - shown * 3.3f) * (0.6f + 0.4f * pulse));
        fillImage.color = Color.Lerp(low, healColor, healGlow);
        flash.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(flash.color.a, 0f, dt * 2.5f));
        shake = Mathf.MoveTowards(shake, 0f, dt * 4f);
        root.anchoredPosition = new Vector2(Random.Range(-1f, 1f) * 6f * shake, -150f + Random.Range(-1f, 1f) * 3f * shake);

        fade = Mathf.MoveTowards(fade, alive ? 1f : 0f, dt * (alive ? 1.5f : 0.7f));
        group.alpha = fade;
        if (!alive && fade <= 0f) Destroy(gameObject);
    }
}
