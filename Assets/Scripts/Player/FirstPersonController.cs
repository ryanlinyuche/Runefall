using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour, IKnockbackable
{
    [Header("References")]
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private InputActionAsset inputActions;

    [Header("Movement")]
    [Tooltip("Movement speed (what used to be the sprint speed).")]
    [FormerlySerializedAs("sprintSpeed")]
    [SerializeField] private float moveSpeed = 8.5f;
    [Tooltip("How quickly the player reaches target speed on the ground.")]
    [SerializeField] private float groundAcceleration = 60f;
    [Tooltip("How much control the player has while in the air (0 = none, 1 = full).")]
    [Range(0f, 1f)]
    [SerializeField] private float airControl = 0.35f;

    [Header("Jumping")]
    [SerializeField] private float jumpHeight = 1.3f;
    [SerializeField] private float gravity = -25f;
    [Tooltip("Grace period after walking off a ledge where a jump still works.")]
    [SerializeField] private float coyoteTime = 0.12f;
    [Tooltip("Jump presses this long before landing are still honoured.")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Knockback")]
    [Tooltip("How quickly a shove (e.g. from an enemy hit) dies off, units/sec² on the ground.")]
    [SerializeField] private float knockbackDrag = 18f;
    [SerializeField] private float knockbackAirDrag = 4f;

    [Header("Respawn")]
    [Tooltip("If the player falls below this world Y height they respawn.")]
    [SerializeField] private float killHeight = -15f;
    [Tooltip("Where to respawn. Leave empty to use the player's starting position.")]
    [SerializeField] private Transform respawnPoint;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float gamepadSensitivity = 180f;
    [SerializeField] private float maxPitch = 89f;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;

    private Vector3 horizontalVelocity;
    private Vector3 knockback;
    private float verticalVelocity;
    private float pitch;
    private float lastGroundedTime = float.NegativeInfinity;
    private float lastJumpPressedTime = float.NegativeInfinity;
    private Vector3 dashVelocity;
    private float dashUntil;
    private Vector3 startPosition;
    private Quaternion startRotation;

    public bool IsGrounded => controller.isGrounded;
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;
    public float KillHeight { get => killHeight; set => killHeight = value; }
    public Transform RespawnPoint { get => respawnPoint; set => respawnPoint = value; }
    public Vector3 MoveDirection
    {
        get
        {
            if (moveAction == null) return Vector3.zero;
            Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            return transform.right * input.x + transform.forward * input.y;
        }
    }
    public bool IsDashing => Time.time < dashUntil;

    private float slowFactor = 1f, slowUntil;
    public float SpeedMultiplier => (Time.time < slowUntil ? slowFactor : 1f) * WeaponSpeedMultiplier;
    public float WeaponSpeedMultiplier { get; set; } = 1f;
    public float SlowRemaining01 { get; private set; }
    private float slowDuration = 1f;

    public void ApplySlow(float factor, float duration)
    {
        if (Time.time >= slowUntil) slowFactor = 1f;
        slowFactor = Mathf.Min(slowFactor, Mathf.Clamp(factor, 0.05f, 1f));
        if (Time.time + duration > slowUntil) { slowUntil = Time.time + duration; slowDuration = duration; }
    }

    public void Dash(Vector3 direction, float speed, float duration)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        dashVelocity = direction.normalized * speed;
        dashUntil = Time.time + duration;
        knockback = Vector3.zero;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        startPosition = transform.position;
        startRotation = transform.rotation;

        if (cameraRoot == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraRoot = cam.transform;
        }

        if (inputActions != null)
        {
            InputActionMap map = inputActions.FindActionMap("Player", true);
            moveAction = map.FindAction("Move", true);
            lookAction = map.FindAction("Look", true);
            jumpAction = map.FindAction("Jump", true);
        }
        else
        {
            Debug.LogError($"{nameof(FirstPersonController)}: no Input Action Asset assigned.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        inputActions?.FindActionMap("Player")?.Enable();
        LockCursor(true);
    }

    private void OnDisable()
    {
        inputActions?.FindActionMap("Player")?.Disable();
        LockCursor(false);
    }

    private void Update()
    {
        HandleCursor();
        HandleLook();
        HandleMovement();

        if (transform.position.y < killHeight)
            Respawn();
    }

    public void Respawn()
    {
        Vector3 position = respawnPoint != null ? respawnPoint.position : startPosition;
        Quaternion rotation = respawnPoint != null ? respawnPoint.rotation : startRotation;

        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
        controller.enabled = true;

        horizontalVelocity = Vector3.zero;
        knockback = Vector3.zero;
        verticalVelocity = 0f;
        pitch = 0f;
        if (cameraRoot != null)
            cameraRoot.localRotation = Quaternion.identity;
    }

    private void HandleCursor()
    {
        if (Bestiary.BlocksCursor || GameFlow.BlocksCursor) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            LockCursor(false);
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            LockCursor(true);
    }

    private void HandleLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 look = lookAction.ReadValue<Vector2>();

        bool fromMouse = lookAction.activeControl != null && lookAction.activeControl.device is Pointer;
        Vector2 delta = fromMouse ? look * mouseSensitivity : look * (gamepadSensitivity * Time.deltaTime);

        transform.Rotate(Vector3.up, delta.x, Space.Self);

        pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
        if (cameraRoot != null)
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        float dt = Time.deltaTime;
        bool grounded = controller.isGrounded;

        if (grounded)
        {
            lastGroundedTime = Time.time;
            if (verticalVelocity < 0f) verticalVelocity = -2f;
        }

        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        Vector3 wishDir = transform.right * input.x + transform.forward * input.y;
        SlowRemaining01 = Time.time < slowUntil ? (slowUntil - Time.time) / Mathf.Max(slowDuration, 0.01f) : 0f;
        Vector3 targetVelocity = wishDir * moveSpeed * SpeedMultiplier;

        float accel = grounded ? groundAcceleration : groundAcceleration * airControl;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, accel * dt);

        if (jumpAction.WasPressedThisFrame())
            lastJumpPressedTime = Time.time;

        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        bool wantsJump = Time.time - lastJumpPressedTime <= jumpBufferTime;
        if (canJump && wantsJump)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastGroundedTime = float.NegativeInfinity;
            lastJumpPressedTime = float.NegativeInfinity;
        }

        if (Time.time < dashUntil)
        {
            horizontalVelocity = dashVelocity;
            verticalVelocity = grounded ? -2f : 0f;
        }
        else if (dashVelocity != Vector3.zero)
        {
            horizontalVelocity = dashVelocity.normalized * moveSpeed * SpeedMultiplier;
            dashVelocity = Vector3.zero;
        }

        if (Time.time >= dashUntil) verticalVelocity += gravity * dt;

        CollisionFlags flags = controller.Move((horizontalVelocity + knockback + Vector3.up * verticalVelocity) * dt);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, (grounded ? knockbackDrag : knockbackAirDrag) * dt);

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;
    }

    public void ApplyKnockback(Vector3 impulse)
    {
        knockback += new Vector3(impulse.x, 0f, impulse.z);
        if (impulse.y > 0f)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
            lastGroundedTime = float.NegativeInfinity;
        }
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
