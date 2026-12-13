using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class MageEnemy : MonoBehaviour, IKnockbackable, IDamageable, IHasteable
{
    [Tooltip("What to cast at. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;
    [Tooltip("URP 'Particles/Unlit' shader (beam, hand glow and sparks).")]
    [SerializeField] private Shader particleShader;

    [Header("Model")]
    [Tooltip("The mage model (Mage.fbx instance). Found from the skinned mesh if empty.")]
    [SerializeField] private Transform model;
    [Tooltip("Animator on the mage model. Found in children if empty.")]
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string attackState = "Attack";
    [Tooltip("Markers at the tips of the forearms; the laser comes out between them.")]
    [SerializeField] private string castHandName = "Hand_R";
    [SerializeField] private string offHandName = "Hand_L";

    [Header("Floating")]
    [Tooltip("Gap between the bottom of the robe and the ground.")]
    [SerializeField] private float hoverHeight = 0.45f;
    [SerializeField] private float hoverStiffness = 6f;
    [SerializeField] private float gravity = -25f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float strafeSpeed = 2.2f;
    [SerializeField] private float turnSpeed = 200f;
    [Tooltip("Drifts away when the player is closer than this.")]
    [SerializeField] private float minDistance = 9f;
    [Tooltip("Drifts toward the player when they're further than this.")]
    [SerializeField] private float maxDistance = 17f;
    [SerializeField] private Vector2 strafeSwitchTime = new Vector2(1.2f, 3f);
    [Tooltip("Don't float out over edges by itself (it can still be knocked off).")]
    [SerializeField] private bool avoidLedges = true;

    [Header("Blink")]
    [Tooltip("Teleports away when the player gets this close.")]
    [SerializeField] private float blinkTriggerDistance = 4.5f;
    [SerializeField] private float blinkCooldown = 6f;
    [Tooltip("Lands this far from the player (random in the range).")]
    [SerializeField] private Vector2 blinkDistance = new Vector2(10f, 15f);
    [SerializeField] private Color blinkColor = new Color(1.2f, 0.45f, 2.4f, 1f);

    [Header("Laser")]
    [ColorUsage(false, true)] [SerializeField] private Color beamColor = new Color(1.6f, 0.5f, 3.2f, 1f);
    [Tooltip("Only casts when the player is within this distance and in sight.")]
    [SerializeField] private float attackRange = 28f;
    [SerializeField] private float attackCooldown = 3.2f;
    [SerializeField] private float firstCastDelay = 2.5f;
    [Tooltip("When the laser turns on: the end of the Attack animation (18 frames at 30 fps), hands together. The pose is held while the laser is on.")]
    [SerializeField] private float laserStartTime = 0.57f;
    [Tooltip("How long the laser stays on: it sweeps across once, from one side to the other, in this time.")]
    [SerializeField] private float laserDuration = 3.2f;
    [Tooltip("Starts this many degrees to one side of the player and ends this many to the other.")]
    [SerializeField] private float sweepAngle = 25f;
    [Tooltip("How fast the centre of the spray follows the player (degrees per second).")]
    [SerializeField] private float laserTracking = 30f;
    [SerializeField] private float laserRange = 40f;
    [Tooltip("Thickness of the laser (also how wide it hits).")]
    [SerializeField] private float laserRadius = 0.2f;
    [Tooltip("Size of the glow that gathers between the hands before the laser turns on.")]
    [SerializeField] private float chargeGlowRadius = 0.22f;
    [Tooltip("Minimum time between hits while the laser stays on the player.")]
    [SerializeField] private float damageInterval = 0.7f;
    [SerializeField] private int damage = 1;
    [Tooltip("Shove given to the player on a hit (horizontal, upward).")]
    [SerializeField] private Vector2 hitKnockback = new Vector2(7f, 2.5f);
    [Tooltip("A hard shove cancels the spell / cuts the laser.")]
    [SerializeField] private float interruptKnockback = 4f;

    [Header("Knockback")]
    [SerializeField] private float knockbackDrag = 9f;

    [Header("Health")]
    [Tooltip("Staff hits it takes to die (it can also still be knocked off edges).")]
    [SerializeField] private int maxHealth = 3;

    [Header("Falling")]
    [SerializeField] private float killHeight = -15f;
    [SerializeField] private bool dieOnFall = true;

    public event System.Action<MageEnemy> Died;
    public event System.Action AttackStarted;

    public bool IsDead { get; private set; }
    public bool IsCasting => castStartTime >= 0f;
    public float KillHeight { get => killHeight; set => killHeight = value; }
    public int Health { get; private set; }
    private bool hasted;

    public void ApplyHaste(float multiplier)
    {
        if (hasted || multiplier <= 0f) return;
        hasted = true;
        moveSpeed *= multiplier; strafeSpeed *= multiplier; attackCooldown /= multiplier;
    }

    public bool Heal(int amount)
    {
        if (IsDead || amount <= 0 || Health >= maxHealth) return false;
        Health = Mathf.Min(maxHealth, Health + amount);
        return true;
    }
    public int MaxHealth => maxHealth;

    public bool TakeHit(int amount, Vector3 point)
    {
        if (IsDead || amount <= 0) return false;
        Health -= amount;
        MagicFx.Burst(point, new Color(2.4f, 2f, 1.4f, 1f), 12, 4f, 0.18f, 0.3f, null);
        if (Health <= 0) Die();
        return true;
    }

    private CharacterController controller;
    private CharacterController targetController;
    private PlayerHealth targetHealth;
    private float verticalVelocity;
    private Vector3 knockback;
    private bool supported;
    private float strafeSign = 1f;
    private float nextStrafeSwitch;
    private float nextAttackTime;
    private float nextBlinkTime;
    private float castStartTime = -1f;
    private MagicOrb chargeGlow;
    private MagicLaser laser;
    private Vector3 laserBaseDir, laserDir;
    private float sweepStartSide = 1f;
    private Transform handL, handR;
    private float appearTime = -1f;

    private Vector3 modelRestScale;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = maxHealth;
        EnemyHealthBars.Register(this);
        if (model == null)
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) model = smr.transform.parent;
        }
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == castHandName) handR = t;
            else if (t.name == offHandName) handL = t;
        }
        if (model != null) modelRestScale = model.localScale;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animatorController != null) animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.Play(idleState, 0, Random.value);
        }
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
        nextAttackTime = Time.time + firstCastDelay;
        nextBlinkTime = Time.time + 1.5f;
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
        }
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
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

            if (laser == null)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(dir, Vector3.up), turnSpeed * dt);

            if (Time.time >= nextStrafeSwitch)
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
            }

            if (!IsCasting && supported && distance < blinkTriggerDistance && Time.time >= nextBlinkTime &&
                knockback.magnitude < 1f && TryBlink())
                return;

            float radial = distance < minDistance ? -1f : distance > maxDistance ? 1f : 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float speedScale = laser != null ? 0f : IsCasting ? 0.35f : 1f;
            move = (dir * (radial * moveSpeed) + right * (strafeSign * strafeSpeed)) * speedScale;

            if (avoidLedges && supported && move.sqrMagnitude > 0.01f && !GroundBelow(transform.position + move.normalized * (controller.radius + 0.8f), out _))
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
                move = Vector3.zero;
            }

            UpdateCast(distance);
        }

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
        float reach = bottomOffset + hoverHeight + 2.5f;
        RaycastHit[] rh = Physics.RaycastAll(point + Vector3.up * 0.2f, Vector3.down, reach + 0.2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        groundY = 0f;
        foreach (RaycastHit h in rh)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || (target != null && t.IsChildOf(target.root))) continue;
            if (h.distance < best) { best = h.distance; groundY = h.point.y; }
        }
        return best < float.MaxValue;
    }

    private bool TryBlink()
    {
        Vector3 center = target.position;
        float bottomOffset = controller.height * 0.5f - controller.center.y;
        for (int i = 0; i < 16; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(blinkDistance.x, blinkDistance.y);
            Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
            if (!Physics.Raycast(new Vector3(p.x, center.y + 15f, p.z), Vector3.down, out RaycastHit hit, 40f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            FallingTile tile = hit.collider.GetComponentInParent<FallingTile>();
            if (tile != null && !tile.IsIdle) continue;
            p.y = hit.point.y + bottomOffset + hoverHeight;
            Vector3 c = p + controller.center;
            Vector3 a = c + Vector3.up * (controller.height * 0.5f - controller.radius);
            Vector3 b = c - Vector3.up * (controller.height * 0.5f - controller.radius);
            if (Physics.CheckCapsule(a, b, controller.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

            Vector3 from = transform.position + controller.center;
            MagicFx.Burst(from, blinkColor, 30, 4f, 0.6f, 0.6f, particleShader);
            controller.enabled = false;
            transform.position = p;
            Vector3 look = center - p; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            controller.enabled = true;
            verticalVelocity = 0f;
            knockback = Vector3.zero;
            MagicFx.Burst(p + controller.center, blinkColor, 30, 4f, 0.6f, 0.6f, particleShader);
            appearTime = Time.time;
            nextBlinkTime = Time.time + blinkCooldown;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.6f);
            return true;
        }
        nextBlinkTime = Time.time + 1f;
        return false;
    }

    private void UpdateCast(float distance)
    {
        if (IsCasting)
        {
            float t = Time.time - castStartTime;
            if (knockback.magnitude > interruptKnockback)
            {
                if (chargeGlow != null) { chargeGlow.Pop(0.4f); chargeGlow = null; }
                EndCast(attackCooldown * 0.5f);
                return;
            }
            if (laser == null && t >= laserStartTime) StartLaser();
            if (laser != null)
            {
                float lt = t - laserStartTime;
                laserBaseDir = Vector3.RotateTowards(laserBaseDir, (AimPoint() - LaserOrigin()).normalized,
                                                     laserTracking * Mathf.Deg2Rad * Time.deltaTime, 0f);
                float yaw = -sweepStartSide * sweepAngle * Mathf.Cos(Mathf.Clamp01(lt / laserDuration) * Mathf.PI);
                laserDir = Quaternion.AngleAxis(yaw, Vector3.up) * laserBaseDir;
                Vector3 flat = new Vector3(laserDir.x, 0f, laserDir.z);
                if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
                if (lt >= laserDuration) EndCast(attackCooldown);
            }
            return;
        }

        if (targetHealth != null && Time.time >= nextAttackTime && distance <= attackRange &&
            knockback.magnitude < 1f && supported && HasLineOfSight())
            StartCast();
    }

    private void StartCast()
    {
        castStartTime = Time.time;
        if (animator != null) animator.CrossFadeInFixedTime(attackState, 0.08f, 0, 0f);
        chargeGlow = MagicOrb.Create(LaserOrigin(), beamColor, particleShader);
        AttackStarted?.Invoke();
    }

    private void StartLaser()
    {
        if (chargeGlow != null) { chargeGlow.Pop(0.3f); chargeGlow = null; }
        Vector3 from = LaserOrigin();
        laserBaseDir = (AimPoint() - from).normalized;
        sweepStartSide = Random.value < 0.5f ? -1f : 1f;
        laserDir = Quaternion.AngleAxis(-sweepStartSide * sweepAngle, Vector3.up) * laserBaseDir;
        laser = MagicLaser.Create(from, laserDir, laserRadius, laserRange, beamColor, damage, hitKnockback,
                                  damageInterval, transform, particleShader);
    }

    private void EndCast(float cooldown)
    {
        castStartTime = -1f;
        if (laser != null) { laser.Stop(); laser = null; }
        nextAttackTime = Time.time + cooldown * Random.Range(0.85f, 1.2f);
        if (animator != null) animator.CrossFadeInFixedTime(idleState, 0.25f);
    }

    private Vector3 LaserOrigin()
    {
        Vector3 p;
        if (handL != null && handR != null) p = (handL.position + handR.position) * 0.5f;
        else if (handR != null) p = handR.position;
        else p = transform.position + Vector3.up * 0.8f;
        return p + transform.forward * 0.2f;
    }

    private bool HasLineOfSight()
    {
        Vector3 from = transform.position + controller.center + Vector3.up * 0.5f;
        Vector3 to = AimPoint();
        Vector3 d = to - from;
        foreach (RaycastHit h in Physics.RaycastAll(from, d.normalized, d.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(target.root)) continue;
            return false;
        }
        return true;
    }

    private void LateUpdate()
    {
        if (model != null && appearTime >= 0f)
        {
            float appear = Mathf.Clamp01((Time.time - appearTime) / 0.25f);
            model.localScale = modelRestScale * Mathf.SmoothStep(0f, 1f, appear) * (1f + 0.15f * (1f - appear));
            if (appear >= 1f) { model.localScale = modelRestScale; appearTime = -1f; }
        }

        if (chargeGlow != null)
        {
            float grow = Mathf.Clamp01((Time.time - castStartTime) / Mathf.Max(laserStartTime, 0.01f));
            chargeGlow.SetSize(chargeGlowRadius * Mathf.SmoothStep(0f, 1f, grow));
            chargeGlow.transform.position = LaserOrigin();
        }
        if (laser != null) laser.Aim(LaserOrigin(), laserDir);
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (chargeGlow != null) { chargeGlow.Pop(0.4f); chargeGlow = null; }
        if (laser != null) { laser.Stop(); laser = null; }
        MagicFx.Burst(transform.position + controller.center, blinkColor, 25, 3f, 0.5f, 0.7f, particleShader);
        Sfx.PlayAt("enemy_die", transform.position, 1f, 1f);
        HeartPickup.TryDrop(transform.position);
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        knockback += new Vector3(impulse.x, 0f, impulse.z);
        if (impulse.y > 0f) verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 0.3f, 1f);
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.color = new Color(0.45f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, maxDistance);
        Gizmos.color = new Color(1f, 0.4f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, blinkTriggerDistance);
    }
}
