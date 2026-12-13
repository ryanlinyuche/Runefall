using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

public class PlayerArmsAnimator : MonoBehaviour
{
    [SerializeField] private FirstPersonController player;
    [Tooltip("The Animator on the arms model. Found in children if left empty.")]
    [SerializeField] private Animator armsAnimator;
    [Tooltip("Assigned to the arms Animator on start if it has no controller.")]
    [SerializeField] private RuntimeAnimatorController armsController;

    [Header("States")]
    [SerializeField] private string idleState = "Idle";
    [Tooltip("State played while moving.")]
    [FormerlySerializedAs("sprintState")]
    [SerializeField] private string moveState = "Sprint";
    [Tooltip("Horizontal speed above which the move animation plays.")]
    [SerializeField] private float moveThreshold = 0.5f;
    [SerializeField] private float crossFadeTime = 0.15f;

    [Header("Rendering")]
    [Tooltip("First person arms usually shouldn't cast shadows on the world.")]
    [SerializeField] private bool disableArmShadows = true;

    private int idleHash, moveHash;
    private int currentHash;
    private float actionLockedUntil;
    private bool holding;
    private int holdHash;
    private float holdTime;

    public Animator Arms => armsAnimator;

    public void SetArms(Animator animator, RuntimeAnimatorController controller)
    {
        armsAnimator = animator;
        if (armsAnimator == null) return;
        if (controller != null) armsAnimator.runtimeAnimatorController = controller;
        if (disableArmShadows)
        {
            foreach (Renderer r in armsAnimator.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.Off;
        }
        currentHash = 0;
        actionLockedUntil = 0f;
        holding = false;
        armsAnimator.speed = 1f;
        enabled = true;
    }

    public void PlayAction(string state, float duration, float fade = 0.08f)
    {
        if (armsAnimator == null) return;
        armsAnimator.CrossFadeInFixedTime(state, fade, 0, 0f);
        actionLockedUntil = Time.time + duration;
        currentHash = 0;
    }

    private void Awake()
    {
        if (player == null) player = GetComponentInParent<FirstPersonController>();
        if (armsAnimator == null) armsAnimator = GetComponentInChildren<Animator>();

        idleHash = Animator.StringToHash(idleState);
        moveHash = Animator.StringToHash(moveState);

        if (armsAnimator == null)
        {
            Debug.LogError($"{nameof(PlayerArmsAnimator)}: no arms Animator found.", this);
            enabled = false;
            return;
        }

        if (armsAnimator.runtimeAnimatorController == null && armsController != null)
            armsAnimator.runtimeAnimatorController = armsController;

        if (disableArmShadows)
        {
            foreach (Renderer r in armsAnimator.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.Off;
        }

        currentHash = idleHash;
    }

    public void HoldPose(string state, float startTime, float freezeAt, float fade = 0.08f)
    {
        if (armsAnimator == null) return;
        armsAnimator.speed = 1f;
        armsAnimator.CrossFadeInFixedTime(state, fade, 0, startTime);
        holding = true;
        holdHash = Animator.StringToHash(state);
        holdTime = freezeAt;
        actionLockedUntil = float.MaxValue;
        currentHash = 0;
    }

    public void ReleasePose(float recoverTime)
    {
        if (!holding) return;
        holding = false;
        if (armsAnimator != null) armsAnimator.speed = 1f;
        actionLockedUntil = Time.time + recoverTime;
    }

    private void Update()
    {
        if (player == null || armsAnimator == null) return;
        if (holding && armsAnimator.speed > 0f)
        {
            AnimatorStateInfo info = armsAnimator.GetCurrentAnimatorStateInfo(0);
            if (!armsAnimator.IsInTransition(0) && info.shortNameHash == holdHash && info.normalizedTime * info.length >= holdTime)
                armsAnimator.speed = 0f;
        }
        if (Time.time < actionLockedUntil) return;

        Vector3 v = player.Velocity;
        float horizontalSpeed = new Vector2(v.x, v.z).magnitude;
        bool moving = player.IsGrounded && horizontalSpeed > moveThreshold;

        int target = moving ? moveHash : idleHash;
        if (target != currentHash)
        {
            armsAnimator.CrossFadeInFixedTime(target, crossFadeTime);
            currentHash = target;
        }
    }
}
