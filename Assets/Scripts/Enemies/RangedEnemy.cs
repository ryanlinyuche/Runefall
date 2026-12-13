using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class RangedEnemy : MonoBehaviour, IKnockbackable, IDamageable, IHasteable
{
    [Tooltip("What to throw at. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;
    [Tooltip("URP 'Particles/Unlit' shader (dust when a boulder cracks).")]
    [SerializeField] private Shader particleShader;

    [Header("Model")]
    [Tooltip("Animator on the Rock Dude model. Found in children if empty.")]
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string throwState = "Throw";
    [Tooltip("Markers at the tips of the forearms; the boulder is held between them.")]
    [SerializeField] private string leftHandName = "Hand_L";
    [SerializeField] private string rightHandName = "Hand_R";

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.2f;
    [SerializeField] private float strafeSpeed = 1.6f;
    [SerializeField] private float turnSpeed = 240f;
    [Tooltip("Backs away when the player is closer than this.")]
    [SerializeField] private float minDistance = 8f;
    [Tooltip("Walks toward the player when they're further than this.")]
    [SerializeField] private float maxDistance = 15f;
    [SerializeField] private Vector2 strafeSwitchTime = new Vector2(1.5f, 3.5f);
    [Tooltip("Don't walk off edges (it can still be knocked off).")]
    [SerializeField] private bool avoidLedges = true;
    [SerializeField] private float gravity = -25f;

    [Header("Throw")]
    [Tooltip("The boulder model (Boulder.fbx: whole boulder + pre-cracked chunks).")]
    [SerializeField] private GameObject boulderModel;
    [SerializeField] private float boulderRadius = 0.7f;
    [Tooltip("Only throws when the player is within this distance and in sight.")]
    [SerializeField] private float attackRange = 30f;
    [SerializeField] private float attackCooldown = 3f;
    [SerializeField] private float firstThrowDelay = 2f;
    [Tooltip("Length of the throw animation (25 frames at 24 fps).")]
    [SerializeField] private float throwDuration = 1.04f;
    [Tooltip("When the boulder starts forming / is full size (arms going up).")]
    [SerializeField] private Vector2 boulderGrowTime = new Vector2(0.1f, 0.38f);
    [Tooltip("When the boulder leaves the hands (forward swing, frame ~22).")]
    [SerializeField] private float releaseTime = 0.92f;
    [SerializeField] private float boulderSpeed = 28f;
    [Tooltip("The boulder is deleted after flying this far without hitting anything.")]
    [SerializeField] private float boulderMaxDistance = 45f;
    [Tooltip("0 = aim where the player is, 1 = aim where they'll be if they keep moving.")]
    [Range(0f, 1f)] [SerializeField] private float leadTarget = 0.5f;
    [SerializeField] private int damage = 1;
    [Tooltip("Shove given to the player on a hit (horizontal, upward).")]
    [SerializeField] private Vector2 hitKnockback = new Vector2(10f, 3f);
    [Tooltip("A hard shove mid-throw makes it drop (and crack) the boulder.")]
    [SerializeField] private float interruptKnockback = 4f;

    [Header("Knockback")]
    [SerializeField] private float knockbackDrag = 14f;
    [SerializeField] private float knockbackAirDrag = 3f;

    [Header("Health")]
    [Tooltip("Staff hits it takes to die (it can also still be knocked off edges).")]
    [SerializeField] private int maxHealth = 4;

    [Header("Falling")]
    [SerializeField] private float killHeight = -15f;
    [SerializeField] private bool dieOnFall = true;

    public event System.Action<RangedEnemy> Died;
    public event System.Action AttackStarted;

    public bool IsDead { get; private set; }
    public bool IsThrowing => throwStartTime >= 0f;
    public Vector3 Velocity => controller != null ? controller.velocity : Vector3.zero;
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
    private Transform handL, handR;
    private float verticalVelocity;
    private Vector3 knockback;
    private float strafeSign = 1f;
    private float nextStrafeSwitch;
    private float nextAttackTime;
    private float throwStartTime = -1f;
    private BoulderProjectile heldBoulder;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = maxHealth;
        EnemyHealthBars.Register(this);
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animatorController != null) animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
        }
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == leftHandName) handL = t;
            else if (t.name == rightHandName) handR = t;
        }
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
        nextAttackTime = Time.time + firstThrowDelay;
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
        if (targetController != null) return targetController.bounds.center + Vector3.up * 0.3f;
        return target.position;
    }

    private Vector3 HoldPoint()
    {
        if (handL != null && handR != null) return (handL.position + handR.position) * 0.5f;
        return transform.position + Vector3.up * 2.5f;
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

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);

            if (Time.time >= nextStrafeSwitch)
            {
                strafeSign = -strafeSign;
                nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
            }

            if (!IsThrowing)
            {
                float radial = distance < minDistance ? -1f : distance > maxDistance ? 1f : 0f;
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                move = dir * (radial * moveSpeed) + right * (strafeSign * strafeSpeed);

                if (avoidLedges && controller.isGrounded && move.sqrMagnitude > 0.01f && !GroundAhead(move))
                {
                    strafeSign = -strafeSign;
                    nextStrafeSwitch = Time.time + Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
                    move = Vector3.zero;
                }
            }

            UpdateAttack(distance);
        }

        float control = 1f - Mathf.Clamp01(knockback.magnitude / Mathf.Max(moveSpeed, 0.01f));
        move *= control;

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;

        controller.Move((move + knockback + Vector3.up * verticalVelocity) * dt);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, (grounded ? knockbackDrag : knockbackAirDrag) * dt);

        if (transform.position.y < killHeight && dieOnFall) Die();
    }

    private void LateUpdate()
    {
        if (heldBoulder == null) return;
        float t = Time.time - throwStartTime;
        float grow = Mathf.InverseLerp(boulderGrowTime.x, boulderGrowTime.y, t);
        heldBoulder.SetSize(boulderRadius * Mathf.SmoothStep(0f, 1f, grow));
        heldBoulder.transform.SetPositionAndRotation(HoldPoint(), transform.rotation);
    }

    private bool GroundAhead(Vector3 move)
    {
        Vector3 probe = transform.position + move.normalized * (controller.radius + 0.6f) + Vector3.up * 0.5f;
        float depth = controller.height * 0.5f + 0.5f + 2f;
        return Physics.Raycast(probe, Vector3.down, depth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void UpdateAttack(float distance)
    {
        if (IsThrowing)
        {
            float t = Time.time - throwStartTime;

            if (heldBoulder != null && knockback.magnitude > interruptKnockback)
            {
                heldBoulder.Crack(heldBoulder.transform.position, Vector3.zero);
                heldBoulder = null;
                EndThrow(attackCooldown * 0.5f);
                return;
            }
            if (heldBoulder != null && t >= releaseTime) Release();
            if (t >= throwDuration) EndThrow(attackCooldown);
            return;
        }

        if (targetHealth != null && boulderModel != null && Time.time >= nextAttackTime &&
            distance <= attackRange && knockback.magnitude < 1f && HasLineOfSight())
            StartThrow();
    }

    private void StartThrow()
    {
        throwStartTime = Time.time;
        if (animator != null) animator.CrossFadeInFixedTime(throwState, 0.1f, 0, 0f);
        heldBoulder = BoulderProjectile.Create(boulderModel, HoldPoint(), transform.rotation, particleShader);
        heldBoulder.SetSize(0f);
        AttackStarted?.Invoke();
    }

    private void Release()
    {
        Vector3 from = heldBoulder.transform.position;
        Vector3 aim = AimPoint();
        float travel = Vector3.Distance(from, aim) / Mathf.Max(boulderSpeed, 0.1f);
        if (targetController != null)
        {
            Vector3 v = targetController.velocity;
            v.y = 0f;
            aim += v * travel * leadTarget;
        }
        heldBoulder.SetSize(boulderRadius);
        heldBoulder.Launch((aim - from).normalized * boulderSpeed, damage, hitKnockback, transform, boulderMaxDistance);
        heldBoulder = null;
    }

    private void EndThrow(float cooldown)
    {
        throwStartTime = -1f;
        nextAttackTime = Time.time + cooldown;
        if (animator != null) animator.CrossFadeInFixedTime(idleState, 0.25f);
    }

    private bool HasLineOfSight()
    {
        Vector3 from = HoldPoint();
        Vector3 to = AimPoint();
        Vector3 d = to - from;
        RaycastHit[] hits = Physics.RaycastAll(from, d.normalized, d.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(target.root)) continue;
            return false;
        }
        return true;
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (heldBoulder != null) { heldBoulder.Crack(heldBoulder.transform.position, Vector3.zero); heldBoulder = null; }
        MagicFx.Burst(transform.position + controller.center, new Color(2.2f, 1.6f, 0.9f, 1f), 24, 4f, 0.35f, 0.6f, null);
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
        Gizmos.color = new Color(1f, 0.6f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.color = new Color(0.6f, 0.45f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, maxDistance);
    }
}
