using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyFollow : MonoBehaviour, IKnockbackable, IDamageable, IHasteable
{
    [Tooltip("What to chase. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 540f;
    [Tooltip("Stops moving when this close to the target.")]
    [SerializeField] private float stoppingDistance = 1.5f;
    [Tooltip("Only chases when the target is within this range. 0 = always chase.")]
    [SerializeField] private float detectionRange = 0f;
    [SerializeField] private float gravity = -25f;

    [Header("Attack")]
    [Tooltip("Half hearts taken per hit (1 = half a heart).")]
    [SerializeField] private int halfHeartDamage = 1;
    [Tooltip("Hits the player when this close (centre to centre, flat distance).")]
    [SerializeField] private float attackRange = 1.9f;
    [Tooltip("Time the player must stay in range before the first hit, so you can dodge away.")]
    [SerializeField] private float attackWindup = 0.35f;
    [SerializeField] private float attackCooldown = 1.2f;
    [Tooltip("Delay between starting the attack and the hit landing (match the swing animation). " +
             "If the player has moved out of reach by then, the attack misses.")]
    [SerializeField] private float hitDelay = 0f;
    [Tooltip("Extra reach allowed when a delayed hit lands.")]
    [SerializeField] private float hitReachBonus = 0.4f;
    [Tooltip("Shove given to the player on a hit (horizontal, upward).")]
    [SerializeField] private Vector2 hitKnockback = new Vector2(9f, 3.5f);
    [Tooltip("Stand still while attacking.")]
    [SerializeField] private bool rootWhileAttacking = true;

    [Header("Knockback")]
    [Tooltip("How quickly knockback slows down (units per second, per second) on the ground.")]
    [SerializeField] private float knockbackDrag = 14f;
    [Tooltip("Drag while airborne, lower so pushed enemies sail further.")]
    [SerializeField] private float knockbackAirDrag = 3f;

    [Header("Health")]
    [Tooltip("Staff hits it takes to die (it can also still be knocked off edges).")]
    [SerializeField] private int maxHealth = 3;

    [Header("Falling")]
    [Tooltip("When the enemy falls below this world Y height it dies (or respawns, see below).")]
    [SerializeField] private float killHeight = -15f;
    [Tooltip("On: falling off the arena kills the enemy. Off: it goes back to its start position.")]
    [SerializeField] private bool dieOnFall = true;

    public event System.Action<EnemyFollow> Died;

    public event System.Action AttackStarted;

    public bool IsDead { get; private set; }
    public bool IsAttacking => Time.time < attackEndTime;
    public Vector3 Velocity => controller != null ? controller.velocity : Vector3.zero;
    public float MoveSpeed => moveSpeed;

    public float KillHeight { get => killHeight; set => killHeight = value; }
    public int Health { get; private set; }
    private bool hasted;

    public void ApplyHaste(float multiplier)
    {
        if (hasted || multiplier <= 0f) return;
        hasted = true;
        moveSpeed *= multiplier; attackCooldown /= multiplier;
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
    private float verticalVelocity;
    private Vector3 knockback;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private PlayerHealth targetHealth;
    private IKnockbackable targetKnockback;
    private float timeInRange;
    private float nextAttackTime;
    private float pendingHitTime = -1f;
    private float attackEndTime;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = maxHealth;
        EnemyHealthBars.Register(this);
        startPosition = transform.position;
        startRotation = transform.rotation;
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
            targetHealth = target.GetComponentInParent<PlayerHealth>();
            targetKnockback = target.GetComponentInParent<IKnockbackable>();
        }
    }

    private void TryAttack(float flatDistance, float verticalGap, Vector3 dirToTarget, float dt)
    {
        bool canHit = targetHealth != null && flatDistance <= attackRange && verticalGap < 1.6f
                      && knockback.magnitude < 1f;
        timeInRange = canHit ? timeInRange + dt : 0f;
        if (!canHit || timeInRange < attackWindup || Time.time < nextAttackTime) return;

        nextAttackTime = Time.time + Mathf.Max(attackCooldown, hitDelay);
        attackEndTime = Time.time + hitDelay + 0.15f;
        AttackStarted?.Invoke();

        if (hitDelay <= 0f) LandHit();
        else pendingHitTime = Time.time + hitDelay;
    }

    private void LandHit()
    {
        pendingHitTime = -1f;
        if (target == null || targetHealth == null) return;

        Vector3 toTarget = target.position - transform.position;
        float vertical = Mathf.Abs(toTarget.y);
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        Sfx.PlayAt("enemy_swing", transform.position, 0.8f, 1.1f);
        if (distance > attackRange + hitReachBonus || vertical > 1.6f || knockback.magnitude > 1f) return;

        Vector3 dir = distance > 0.01f ? toTarget / distance : transform.forward;
        if (targetHealth.TakeHalfHearts(halfHeartDamage, transform.position))
            targetKnockback?.ApplyKnockback(dir * hitKnockback.x + Vector3.up * hitKnockback.y);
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

            bool inRange = detectionRange <= 0f || distance <= detectionRange;
            if (inRange && distance > 0.01f)
            {
                Vector3 dir = toTarget / distance;

                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);

                if (distance > stoppingDistance && !(rootWhileAttacking && IsAttacking))
                    move = dir * moveSpeed;

                if (pendingHitTime < 0f)
                    TryAttack(distance, Mathf.Abs(target.position.y - transform.position.y), dir, dt);
            }
        }

        if (pendingHitTime > 0f && Time.time >= pendingHitTime)
            LandHit();

        float control = 1f - Mathf.Clamp01(knockback.magnitude / Mathf.Max(moveSpeed, 0.01f));
        move *= control;

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * dt;

        controller.Move((move + knockback + Vector3.up * verticalVelocity) * dt);

        knockback = Vector3.MoveTowards(knockback, Vector3.zero, (grounded ? knockbackDrag : knockbackAirDrag) * dt);

        if (transform.position.y < killHeight)
        {
            if (dieOnFall) Die();
            else ResetToStart();
        }
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        MagicFx.Burst(transform.position + controller.center, new Color(2.2f, 1.6f, 0.9f, 1f), 24, 4f, 0.35f, 0.6f, null);
        Sfx.PlayAt("enemy_die", transform.position, 1f, 1f);
        HeartPickup.TryDrop(transform.position);
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    private void ResetToStart()
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(startPosition, startRotation);
        controller.enabled = true;
        verticalVelocity = 0f;
        knockback = Vector3.zero;
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        knockback += new Vector3(impulse.x, 0f, impulse.z);
        if (impulse.y > 0f)
            verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, stoppingDistance);
        if (detectionRange > 0f)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectionRange);
        }
    }
}
