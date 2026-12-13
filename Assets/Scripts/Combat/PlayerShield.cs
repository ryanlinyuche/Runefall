using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShield : MonoBehaviour
{
    [Tooltip("The shield folds away by itself after this long if nothing hits it.")]
    [SerializeField] private float duration = 6f;
    [Tooltip("Wait after the shield ends before another can be raised.")]
    [SerializeField] private float shieldCooldown = 8f;
    [Tooltip("Hits from within this angle of where you're looking are blocked.")]
    [SerializeField] private float blockAngle = 80f;
    [Tooltip("Invulnerable for this long after a block, so the same attack can't land right after.")]
    [SerializeField] private float graceTime = 0.5f;
    [Tooltip("How far in front of the camera the shield stands.")]
    [SerializeField] private float distance = 1.6f;
    [SerializeField] private float drop = 0.15f;
    [Tooltip("Hexagon size (centre to corner) and how many rings of cells around the middle one.")]
    [SerializeField] private float cellRadius = 0.16f;
    [SerializeField] private int rings = 3;
    [ColorUsage(false, true)] [SerializeField] private Color color = new Color(0.35f, 1.3f, 3.2f, 1f);
    [Tooltip("URP 'Particles/Unlit'. Found automatically if empty.")]
    [SerializeField] private Shader particleShader;

    public bool IsUp => active != null && active.IsUp;
    public float Cooldown => shieldCooldown;
    public float CooldownRemaining => IsUp ? 0f : Mathf.Max(0f, readyAt - Time.time);

    private InputAction shieldAction;
    private PlayerStaff staff;
    private Transform aim;
    private CharacterController controller;
    private HexShield active;
    private float readyAt;

    private void Awake()
    {
        staff = GetComponent<PlayerStaff>();
        controller = GetComponent<CharacterController>();
        Camera cam = GetComponentInChildren<Camera>();
        aim = cam != null ? cam.transform : transform;
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        shieldAction = new InputAction("Shield", InputActionType.Button);
        shieldAction.AddBinding("<Keyboard>/f");
        shieldAction.AddBinding("<Gamepad>/leftShoulder");
    }

    private void OnEnable() => shieldAction.Enable();
    private void OnDisable() { shieldAction.Disable(); if (IsUp) active.Fade(); }
    private void OnDestroy() => shieldAction.Dispose();

    private void Update()
    {
        if (active != null && !active.IsUp) { active = null; readyAt = Time.time + shieldCooldown; }
        if (Cursor.lockState != CursorLockMode.Locked || !shieldAction.WasPressedThisFrame()) return;
        if (staff == null || !staff.StaffOut || active != null || Time.time < readyAt) return;
        Raise();
    }

    private void Raise()
    {
        Sfx.Play("shield_up");
        active = HexShield.Create(aim, new Vector3(0f, -drop, distance), cellRadius, rings, color, duration, particleShader);
        if (controller != null && active.Collider != null) Physics.IgnoreCollision(controller, active.Collider);
    }

    public bool TryBlock(Vector3 source)
    {
        if (!IsUp) return false;
        Vector3 to = source - aim.position;
        to.y = 0f;
        Vector3 fwd = aim.forward;
        fwd.y = 0f;
        if (to.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, to) > blockAngle) return false;
        active.Shatter();
        active = null;
        readyAt = Time.time + shieldCooldown;
        return true;
    }

    public float GraceTime => graceTime;
}
