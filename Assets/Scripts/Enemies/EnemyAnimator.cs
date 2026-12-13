using UnityEngine;

[RequireComponent(typeof(EnemyFollow))]
public class EnemyAnimator : MonoBehaviour
{
    [Tooltip("The Animator on the model. Found in children if empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("Assigned to the Animator if it has none.")]
    [SerializeField] private RuntimeAnimatorController controller;

    [Header("States")]
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string runState = "Run";
    [SerializeField] private string attackState = "Swing";
    [Tooltip("Length of the attack animation in seconds (37 frames at 30 fps).")]
    [SerializeField] private float attackDuration = 1.2f;
    [SerializeField] private float crossFadeTime = 0.12f;

    [Header("Run speed matching")]
    [Tooltip("Ground speed (units/sec) at which the run animation plays at normal speed.")]
    [SerializeField] private float runAnimSpeed = 3.5f;
    [SerializeField] private float moveThreshold = 0.4f;

    private EnemyFollow enemy;
    private int idleHash, runHash, attackHash, current;
    private float attackUntil;

    private void Awake()
    {
        enemy = GetComponent<EnemyFollow>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null)
        {
            Debug.LogWarning($"{nameof(EnemyAnimator)}: no Animator found under {name}.", this);
            enabled = false;
            return;
        }
        if (animator.runtimeAnimatorController == null && controller != null)
            animator.runtimeAnimatorController = controller;

        idleHash = Animator.StringToHash(idleState);
        runHash = Animator.StringToHash(runState);
        attackHash = Animator.StringToHash(attackState);
        current = idleHash;
    }

    private void OnEnable() { if (enemy != null) enemy.AttackStarted += OnAttack; }
    private void OnDisable() { if (enemy != null) enemy.AttackStarted -= OnAttack; }

    private void OnAttack()
    {
        animator.speed = 1f;
        animator.CrossFadeInFixedTime(attackHash, 0.05f, 0, 0f);
        current = attackHash;
        attackUntil = Time.time + attackDuration;
    }

    private void Update()
    {
        if (Time.time < attackUntil) return;

        Vector3 v = enemy.Velocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        bool moving = speed > moveThreshold;

        int target = moving ? runHash : idleHash;
        if (target != current)
        {
            animator.CrossFadeInFixedTime(target, crossFadeTime);
            current = target;
        }
        animator.speed = moving ? Mathf.Clamp(speed / Mathf.Max(runAnimSpeed, 0.01f), 0.5f, 2f) : 1f;
    }
}
