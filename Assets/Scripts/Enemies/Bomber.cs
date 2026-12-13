using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class Bomber : MonoBehaviour, IKnockbackable, IDamageable, IHasteable
{
    [Tooltip("What to chase. Leave empty to find the object tagged 'Player'.")]
    [SerializeField] private Transform target;
    [Tooltip("URP 'Particles/Unlit' shader (blast and sparks).")]
    [SerializeField] private Shader particleShader;

    [Header("Model")]
    [SerializeField] private Transform model;
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string runState = "Run";
    [Tooltip("Ground speed at which the Run clip plays at normal speed (its feet don't slide).")]
    [SerializeField] private float runClipSpeed = 2.7f;
    [SerializeField] private float maxRunAnimSpeed = 2.2f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4.8f;
    [SerializeField] private float turnSpeed = 420f;
    [SerializeField] private float gravity = -25f;

    [Header("Bomb")]
    [Tooltip("Blows up when this close to the player's body (gap between the two capsules).")]
    [SerializeField] private float contactGap = 0.35f;
    [Tooltip("Hearts taken from the player.")]
    [SerializeField] private int contactDamage = 1;
    [Tooltip("Other enemies within this radius are hurt and thrown too.")]
    [SerializeField] private float blastRadius = 3.5f;
    [Tooltip("Damage to other enemies caught in the blast.")]
    [SerializeField] private int enemyBlastDamage = 2;
    [Tooltip("Shove from the blast (horizontal, upward).")]
    [SerializeField] private Vector2 blastKnockback = new Vector2(13f, 7f);
    [ColorUsage(false, true)] [SerializeField] private Color blastColor = new Color(4f, 1.6f, 0.35f, 1f);

    [Header("Knockback")]
    [SerializeField] private float knockbackDrag = 12f;
    [SerializeField] private float knockbackAirDrag = 3f;

    [Header("Health")]
    [SerializeField] private int maxHealth = 2;

    [Header("Falling")]
    [SerializeField] private float killHeight = -15f;

    public event System.Action<Bomber> Died;

    public bool IsDead { get; private set; }
    public float KillHeight { get => killHeight; set => killHeight = value; }
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;

    private CharacterController controller;
    private PlayerHealth targetHealth;
    private IKnockbackable targetKnockback;
    private CharacterController targetController;
    private float verticalVelocity;
    private Vector3 knockback;
    private bool hasted;
    private bool running;
    private Transform spark, bomb;
    private Vector3 sparkScale = Vector3.one;

    public void ApplyHaste(float multiplier)
    {
        if (hasted || multiplier <= 0f) return;
        hasted = true;
        moveSpeed *= multiplier;
    }

    public bool Heal(int amount)
    {
        if (IsDead || amount <= 0 || Health >= maxHealth) return false;
        Health = Mathf.Min(maxHealth, Health + amount);
        return true;
    }

    public bool TakeHit(int amount, Vector3 point)
    {
        if (IsDead || amount <= 0) return false;
        Health -= amount;
        MagicFx.Burst(point, new Color(2.4f, 2f, 1.4f, 1f), 12, 4f, 0.18f, 0.3f, null);
        if (Health <= 0) Fizzle();
        return true;
    }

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
            if (t.name == "Bomber_Spark") spark = t;
            else if (t.name == "Bomber_Bomb") bomb = t;
        }
        if (spark != null) sparkScale = spark.localScale;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (animatorController != null) animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.Play(idleState, 0, Random.value);
        }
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
            targetController = target.GetComponentInParent<CharacterController>();
        }
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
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
            if (distance > 0.01f)
            {
                Vector3 dir = toTarget / distance;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * dt);
                move = dir * moveSpeed;
            }
            if (TouchingPlayer()) { Explode(); return; }
        }

        float control = 1f - Mathf.Clamp01(knockback.magnitude / Mathf.Max(moveSpeed, 0.01f));
        move *= control;

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        controller.Move((move + knockback + Vector3.up * verticalVelocity) * dt);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, (grounded ? knockbackDrag : knockbackAirDrag) * dt);

        UpdateAnimation(move.magnitude);
        if (transform.position.y < killHeight) Fizzle();
    }

    private bool TouchingPlayer()
    {
        if (targetHealth == null) return false;
        Vector3 mine = transform.position + controller.center;
        Vector3 theirs = targetController != null ? targetController.bounds.center : target.position;
        Vector3 flat = theirs - mine; float vertical = Mathf.Abs(flat.y); flat.y = 0f;
        float theirRadius = targetController != null ? targetController.radius : 0.5f;
        float theirHalf = targetController != null ? targetController.height * 0.5f : 1f;
        return flat.magnitude <= controller.radius + theirRadius + contactGap
               && vertical <= controller.height * 0.5f + theirHalf;
    }

    private void UpdateAnimation(float speed)
    {
        if (animator == null) return;
        bool shouldRun = speed > 0.5f;
        if (shouldRun != running)
        {
            running = shouldRun;
            animator.CrossFadeInFixedTime(running ? runState : idleState, 0.15f);
        }
        animator.speed = running ? Mathf.Clamp(speed / Mathf.Max(runClipSpeed, 0.01f), 0.8f, maxRunAnimSpeed) : 1f;
    }

    private void LateUpdate()
    {
        if (IsDead || spark == null) return;
        spark.localScale = sparkScale * Random.Range(0.75f, 1.3f);
        if (Random.value < 0.12f) MagicFx.Burst(spark.position, blastColor, 2, 2f, 0.05f, 0.2f, particleShader);
    }

    private void Explode()
    {
        if (IsDead) return;
        IsDead = true;
        Vector3 centre = bomb != null ? bomb.position : transform.position + Vector3.up;

        Vector3 away = target.position - transform.position; away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
        if (targetHealth.TakeDamage(contactDamage, centre))
            targetKnockback?.ApplyKnockback(away * blastKnockback.x + Vector3.up * blastKnockback.y);

        var done = new System.Collections.Generic.HashSet<Object>();
        foreach (Collider col in Physics.OverlapSphere(transform.position, blastRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (col.transform.IsChildOf(transform) || col.GetComponentInParent<PlayerHealth>() != null) continue;
            var mb = col.GetComponentInParent<IDamageable>() as MonoBehaviour;
            if (mb == null || !done.Add(mb)) continue;
            Vector3 push = mb.transform.position - transform.position; push.y = 0f;
            push = push.sqrMagnitude > 0.01f ? push.normalized : Random.insideUnitSphere;
            (mb as IKnockbackable)?.ApplyKnockback(push * blastKnockback.x * 0.8f + Vector3.up * blastKnockback.y);
            ((IDamageable)mb).TakeHit(enemyBlastDamage, col.ClosestPoint(centre));
        }

        BlastFx.Spawn(centre, blastRadius, blastColor, particleShader);
        Sfx.PlayAt("bomb_blast", centre, 1f, 1f, 0.08f, 70f);
        Finish(false);
    }

    private void Fizzle()
    {
        if (IsDead) return;
        IsDead = true;
        Vector3 at = bomb != null ? bomb.position : transform.position;
        MagicFx.Burst(at, new Color(0.6f, 0.6f, 0.65f, 1f), 18, 2.5f, 0.35f, 0.6f, particleShader);
        MagicFx.Burst(transform.position, new Color(2.2f, 1.6f, 0.9f, 1f), 20, 4f, 0.3f, 0.5f, particleShader);
        Finish(true);
    }

    private void Finish(bool defeated)
    {
        IsDead = true;
        if (defeated) { HeartPickup.TryDrop(transform.position); Sfx.PlayAt("enemy_die", transform.position); }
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
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, blastRadius);
    }
}

public class BlastFx : MonoBehaviour
{
    private const float Duration = 0.45f;
    private float start, radius;
    private Color color;
    private Transform ball;
    private Renderer ballRenderer;
    private Light flash;
    private MaterialPropertyBlock block;

    public static void Spawn(Vector3 at, float radius, Color color, Shader shader)
    {
        CameraShake.AddAt(at, 0.7f, 25f);
        MagicFx.Burst(at, color, 70, radius * 2.6f, 0.55f, 0.6f, shader);
        MagicFx.Burst(at, color * 0.5f, 40, radius * 1.4f, 0.9f, 0.9f, shader);
        MagicFx.Burst(at, new Color(0.35f, 0.33f, 0.32f, 1f), 30, radius * 0.8f, 1.4f, 1.3f, shader);

        var go = new GameObject("Bomb Blast");
        go.transform.position = at;
        var fx = go.AddComponent<BlastFx>();
        fx.start = Time.time; fx.radius = radius; fx.color = color;
        fx.block = new MaterialPropertyBlock();

        Material glow = MagicFx.GlowMaterial(shader);
        if (glow != null)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "Fireball";
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(go.transform, false);
            fx.ball = s.transform;
            fx.ballRenderer = s.GetComponent<MeshRenderer>();
            fx.ballRenderer.sharedMaterial = glow;
            fx.ballRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fx.ballRenderer.receiveShadows = false;
        }
        fx.flash = go.AddComponent<Light>();
        fx.flash.type = LightType.Point;
        fx.flash.color = color / Mathf.Max(color.maxColorComponent, 1f);
        fx.flash.range = radius * 3f;
        fx.flash.shadows = LightShadows.None;
        fx.Update();
    }

    private void Update()
    {
        float t = Mathf.Clamp01((Time.time - start) / Duration);
        if (ball != null)
        {
            ball.localScale = Vector3.one * (radius * 2f * Mathf.Lerp(0.3f, 1.05f, 1f - (1f - t) * (1f - t)));
            block.SetColor("_BaseColor", color * (1f - t) * (1f - t) * 0.6f);
            ballRenderer.SetPropertyBlock(block);
        }
        flash.intensity = 14f * (1f - t);
        if (t >= 1f) Destroy(gameObject);
    }
}
