using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSword : MonoBehaviour
{
    [Tooltip("Idle + Attack states (AstaSword.controller).")]
    [SerializeField] private RuntimeAnimatorController animatorController;
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string attackState = "Attack";
    [Tooltip("URP 'Particles/Unlit' (slash trail).")]
    [SerializeField] private Shader particleShader;

    [Header("Swing")]
    [Tooltip("Playback speed of the attack animation (1 = as animated in Blender).")]
    [SerializeField] private float swingSpeed = 1.7f;
    [Tooltip("Length of the attack animation at speed 1 (18 frames at 24 fps).")]
    [SerializeField] private float swingDuration = 0.75f;
    [Tooltip("You can swing again this long (real seconds) after starting a swing.")]
    [SerializeField] private float swingCooldown = 0.45f;
    [Tooltip("Seconds into the animation (at speed 1) when the blade crosses the middle of the screen and hits.")]
    [SerializeField] private float hitTime = 0.42f;
    [Tooltip("Reach of the swing from the camera.")]
    [SerializeField] private float reach = 3.4f;
    [Tooltip("Total width of the arc in front, in degrees.")]
    [SerializeField] private float arcAngle = 130f;
    [SerializeField] private int damage = 2;
    [Tooltip("Push given to enemies hit (horizontal, upward).")]
    [SerializeField] private Vector2 knockback = new Vector2(14f, 3.5f);
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Dash (E)")]
    [SerializeField] private float dashDistance = 7f;
    [SerializeField] private float dashTime = 0.18f;
    [SerializeField] private float dashCooldown = 0.9f;
    [Tooltip("Field of view kick while dashing, in degrees.")]
    [SerializeField] private float dashFovKick = 10f;

    [Header("Guard (right click)")]
    [Tooltip("After a block, this long before the guard can be raised again.")]
    [SerializeField] private float guardRecovery = 3f;
    [Tooltip("Hits from within this angle of where you're looking are blocked.")]
    [SerializeField] private float guardAngle = 75f;
    [Tooltip("Invulnerable this long after a block (so one attack's follow-up hits don't land).")]
    [SerializeField] private float guardGrace = 0.4f;
    [Tooltip("Guard pose: the way the blade points (camera space: x right, y up, z forward). Up-left and forward lays it across the middle of the screen.")]
    [SerializeField] private Vector3 guardBladeDirection = new Vector3(-0.75f, 0.5f, 0.45f);
    [Tooltip("Guard pose: how far the grip moves from its rest spot toward the middle of the screen (0..1).")]
    [Range(0f, 1f)] [SerializeField] private float guardGripToCentre = 0.55f;
    [Tooltip("Guard pose: how far the grip is raised, as a fraction of its distance in front of the camera.")]
    [SerializeField] private float guardGripLift = 0.2f;

    [Header("Slash trail")]
    [Tooltip("The arc is drawn between these times into the animation (at speed 1).")]
    [SerializeField] private Vector2 trailWindow = new Vector2(0.22f, 0.62f);
    [ColorUsage(false, true)] [SerializeField] private Color trailColor = new Color(0.9f, 1.1f, 1.6f, 1f);

    private Animator animator;
    private SlashTrail trail;
    private InputAction swingAction, dashAction, guardAction;
    private float guardBlend, guardReadyAt, guardShake;
    private bool guardBroken;

    public static PlayerSword Active { get; private set; }
    public bool Guarding { get; private set; }
    public float GuardRecovery => guardRecovery;
    public float GuardRecoveryRemaining => Mathf.Max(0f, guardReadyAt - Time.time);
    public float GuardGrace => guardGrace;
    public float GuardBlend => guardBlend;
    public Transform BladeTip { get; private set; }
    private FirstPersonController mover;
    private Camera cam;
    private float baseFov = -1f, dashStart = -10f, nextDash;
    private Transform owner, aim;
    private float swingStart = -10f, nextSwing;

    public Transform BladeBase { get; private set; }
    public float DashCooldown => dashCooldown;
    public float DashCooldownRemaining => Mathf.Max(0f, nextDash - Time.time);
    public bool IsIdle => returning && Time.time - swingStart > swingDuration / Mathf.Max(swingSpeed, 0.01f) + 0.4f;
    private bool hitPending, returning = true;
    private readonly Collider[] hits = new Collider[48];
    private readonly HashSet<Object> struck = new HashSet<Object>();

    public void Init(Transform player, Transform camera)
    {
        owner = player;
        aim = camera;
        mover = player != null ? player.GetComponent<FirstPersonController>() : null;
        cam = camera != null ? camera.GetComponent<Camera>() : null;
    }

    private void Awake()
    {
        Transform model = transform.childCount > 0 ? transform.GetChild(0) : transform;
        animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = animatorController;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        BuildTrail();

        swingAction = new InputAction("SwordSwing", InputActionType.Button);
        swingAction.AddBinding("<Mouse>/leftButton");
        swingAction.AddBinding("<Gamepad>/rightTrigger");
        dashAction = new InputAction("SwordDash", InputActionType.Button);
        dashAction.AddBinding("<Keyboard>/e");
        dashAction.AddBinding("<Gamepad>/rightShoulder");
        guardAction = new InputAction("SwordGuard", InputActionType.Button);
        guardAction.AddBinding("<Mouse>/rightButton");
        guardAction.AddBinding("<Gamepad>/leftTrigger");
    }

    private void BuildTrail()
    {
        Transform blade = null;
        Transform pivot = null;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Sword_Blade") blade = t;
            else if (t.name == "Sword_Pivot") pivot = t;
        }
        MeshFilter mf = blade != null ? blade.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null || pivot == null) return;

        Bounds b = mf.sharedMesh.bounds;
        Vector3 axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right
                     : b.size.y >= b.size.z ? Vector3.up : Vector3.forward;
        float half = Vector3.Dot(b.extents, axis);
        Vector3 endA = b.center + axis * half, endB = b.center - axis * half;
        Vector3 pivotLocal = blade.InverseTransformPoint(pivot.position);
        bool aIsTip = (endA - pivotLocal).sqrMagnitude > (endB - pivotLocal).sqrMagnitude;

        var baseT = new GameObject("Blade_Base").transform;
        baseT.SetParent(blade, false);
        baseT.localPosition = aIsTip ? endB : endA;
        var tipT = new GameObject("Blade_Tip").transform;
        tipT.SetParent(blade, false);
        tipT.localPosition = aIsTip ? endA : endB;
        BladeBase = baseT;
        BladeTip = tipT;

        trail = gameObject.AddComponent<SlashTrail>();
        trail.Setup(baseT, tipT, trailWindow / Mathf.Max(swingSpeed, 0.01f), trailColor, 0.12f, particleShader);
    }

    private void OnEnable()
    {
        swingAction.Enable();
        dashAction.Enable();
        guardAction.Enable();
        Active = this;
        guardBlend = 0f; Guarding = false;
        nextSwing = Mathf.Max(nextSwing, Time.time + 0.15f);
        hitPending = false;
        if (animator != null && animator.runtimeAnimatorController != null) animator.Play(idleState, 0, 0f);
        returning = true;
    }

    private void OnDisable()
    {
        swingAction.Disable();
        dashAction.Disable();
        guardAction.Disable();
        if (Active == this) Active = null;
        Guarding = false; guardBlend = 0f;
        if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
        if (animator != null) animator.speed = 1f;
    }

    private void OnDestroy() { swingAction.Dispose(); dashAction.Dispose(); guardAction.Dispose(); }

    private void Update()
    {
        float t = Time.time - swingStart;
        float speed = Mathf.Max(swingSpeed, 0.01f);
        if (hitPending && t >= hitTime / speed)
        {
            hitPending = false;
            DoHit();
        }
        if (!returning && t >= swingDuration / speed)
        {
            returning = true;
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(idleState, 0.22f);
        }

        UpdateGuard();
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (Guarding) return;
        if (swingAction.WasPressedThisFrame() && Time.time >= nextSwing) Swing();
        if (dashAction.WasPressedThisFrame() && Time.time >= nextDash && mover != null) Dash();
    }

    private void UpdateGuard()
    {
        bool held = guardAction.IsPressed() && Cursor.lockState == CursorLockMode.Locked;
        if (!held && Time.time >= guardReadyAt) guardBroken = false;
        bool want = held && !guardBroken && Time.time >= guardReadyAt && returning;
        if (want && !Guarding) Sfx.Play("draw_sword", 0.6f, 1.2f);
        Guarding = want;
        guardBlend = Mathf.MoveTowards(guardBlend, Guarding ? 1f : 0f, Time.deltaTime * (Guarding ? 9f : 5f));
        guardShake = Mathf.MoveTowards(guardShake, 0f, Time.deltaTime * 4f);
    }

    public void GetPose(Vector3 restPos, Quaternion restRot, out Vector3 pos, out Quaternion rot)
    {
        pos = restPos; rot = restRot;
        float e = Mathf.SmoothStep(0f, 1f, guardBlend);
        if (e <= 0f || BladeBase == null || BladeTip == null) return;

        Vector3 scale = transform.localScale;
        Vector3 grip = Vector3.Scale(scale, transform.InverseTransformPoint(BladeBase.position));
        Vector3 tip = Vector3.Scale(scale, transform.InverseTransformPoint(BladeTip.position));
        Vector3 dir = tip - grip;
        if (dir.sqrMagnitude < 1e-8f) return;

        Vector3 restGrip = restPos + restRot * grip;
        Quaternion guardRot = Quaternion.FromToRotation(restRot * dir.normalized, guardBladeDirection.normalized) * restRot;
        Vector3 guardGrip = new Vector3(restGrip.x * (1f - guardGripToCentre),
                                        restGrip.y + Mathf.Abs(restGrip.z) * guardGripLift, restGrip.z);
        Vector3 guardPos = guardGrip - guardRot * grip;

        pos = Vector3.Lerp(restPos, guardPos, e) + Random.insideUnitSphere * 0.03f * guardShake * Mathf.Abs(restGrip.z);
        rot = Quaternion.Slerp(restRot, guardRot, e);
    }

    public bool TryBlock(Vector3 source)
    {
        if (!Guarding || aim == null) return false;
        Vector3 to = source - aim.position; to.y = 0f;
        Vector3 fwd = aim.forward; fwd.y = 0f;
        if (to.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, to) > guardAngle) return false;
        Guarding = false;
        guardBroken = true;
        guardReadyAt = Time.time + guardRecovery;
        guardShake = 1f;
        Sfx.Play("sword_block", 1f, 0.9f);
        Sfx.Play("slam_hit", 0.6f, 1.3f);
        CameraShake.Add(0.4f);
        Vector3 spark = BladeBase != null ? BladeBase.position : aim.position + aim.forward * 0.8f;
        MagicFx.Burst(spark, new Color(3f, 2.2f, 1f, 1f), 26, 5f, 0.1f, 0.4f, particleShader);
        return true;
    }

    private void Dash()
    {
        nextDash = Time.time + dashCooldown;
        Sfx.Play("dash");
        dashStart = Time.time;
        Vector3 dir = mover.MoveDirection;
        if (dir.sqrMagnitude < 0.01f) { dir = owner.forward; dir.y = 0f; }
        mover.Dash(dir.normalized, dashDistance / Mathf.Max(dashTime, 0.01f), dashTime);
        if (cam != null && baseFov < 0f) baseFov = cam.fieldOfView;
    }

    private void LateUpdate()
    {
        if (cam == null || baseFov < 0f) return;
        float k = Mathf.Clamp01((Time.time - dashStart) / (dashTime * 3f));
        float kick = k < 0.15f ? k / 0.15f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.15f) / 0.85f);
        cam.fieldOfView = baseFov + dashFovKick * kick;
    }

    private void Swing()
    {
        swingStart = Time.time;
        nextSwing = Time.time + swingCooldown;
        hitPending = true;
        returning = false;
        Sfx.Play("swing", 1f, 0.9f);
        animator.speed = Mathf.Max(swingSpeed, 0.01f);
        animator.CrossFadeInFixedTime(attackState, 0.03f, 0, 0f);
        if (trail != null) trail.Trigger();
    }

    private void DoHit()
    {
        if (aim == null) return;
        Vector3 origin = aim.position;
        Vector3 fwd = aim.forward; fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : (owner != null ? owner.forward : Vector3.forward);
        Vector3 left = Vector3.Cross(fwd, Vector3.up);

        int count = Physics.OverlapSphereNonAlloc(origin + fwd * reach * 0.4f, reach * 0.75f, hits, hitLayers, QueryTriggerInteraction.Ignore);
        struck.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i];
            if (owner != null && c.transform.IsChildOf(owner)) continue;
            Vector3 closest = c.ClosestPoint(origin);
            Vector3 to = closest - origin; to.y = 0f;
            if (to.magnitude > reach) continue;
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > arcAngle * 0.5f) continue;

            Vector3 push = (fwd * 0.75f + left * 0.45f).normalized * knockback.x + Vector3.up * knockback.y;
            IDamageable d = c.GetComponentInParent<IDamageable>();
            IKnockbackable k = c.GetComponentInParent<IKnockbackable>();
            Object key = d as Object ?? k as Object ?? c.attachedRigidbody;
            if (key != null && !struck.Add(key)) continue;

            if (k != null) k.ApplyKnockback(push);
            else if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
                c.attachedRigidbody.AddForce(push, ForceMode.VelocityChange);
            if (d != null)
            {
                d.TakeHit(damage, closest);
                Sfx.Play("sword_hit");
                MagicFx.Burst(closest, trailColor, 14, 4f, 0.12f, 0.35f, particleShader);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (aim == null) return;
        Gizmos.color = new Color(0.8f, 0.9f, 1f);
        Gizmos.DrawWireSphere(aim.position, reach);
    }
}
