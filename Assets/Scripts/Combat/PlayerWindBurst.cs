using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
public class PlayerWindBurst : MonoBehaviour
{
    [Tooltip("Where the chop comes from and which way it aims. Uses the child camera if empty.")]
    [SerializeField] private Transform aim;
    [Tooltip("The arms Animator (bare hands). Found through PlayerArmsAnimator if empty.")]
    [SerializeField] private PlayerArmsAnimator arms;
    [SerializeField] private Shader particleShader;

    [Header("Hit")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float chopReach = 3.8f;
    [Tooltip("Total width of the hit cone in degrees (flat).")]
    [SerializeField] private float chopCone = 80f;
    [SerializeField] private LayerMask chopLayers = ~0;
    [SerializeField] private float chopPush = 9f;
    [SerializeField] private float chopLift = 3f;

    [Header("Timing (seconds)")]
    [SerializeField] private float chopWindUp = 0.2f;
    [SerializeField] private float chopStrike = 0.15f;
    [SerializeField] private float chopRecover = 0.38f;
    [SerializeField] private float chopRepeat = 0.62f;

    [Header("Pose (degrees, camera space)")]
    [Tooltip("Upper arm at the top of the wind-up: pitch (negative = up), yaw (negative = toward the middle), roll.")]
    [SerializeField] private Vector3 windUpArm = new Vector3(-62f, -14f, 18f);
    [SerializeField] private float windUpElbow = -55f;
    [Tooltip("Upper arm at the end of the chop.")]
    [SerializeField] private Vector3 strikeArm = new Vector3(22f, -34f, -6f);
    [SerializeField] private float strikeElbow = 4f;
    [Tooltip("Turns the hand so the little-finger edge leads the chop.")]
    [SerializeField] private float handRoll = -80f;
    [ColorUsage(false, true)] [SerializeField] private Color trailColor = new Color(1.6f, 2f, 2.6f, 1f);

    private InputAction chopAction;
    private float readyTime, chopStart = -999f;
    private bool struck;
    private readonly Collider[] hits = new Collider[64];
    private readonly HashSet<Object> done = new HashSet<Object>();

    private Animator posedArms;
    private Transform upperArm, forearm, hand, fingerTip;
    private readonly List<(Transform bone, Quaternion open)> fingers = new List<(Transform, Quaternion)>();
    private SlashTrail trail;

    public bool IsReady => Time.time >= readyTime;
    public Transform Aim => aim;
    public float Range => chopReach;
    public float ConeAngle => chopCone;
    public float CooldownProgress => chopRepeat <= 0f ? 1f : Mathf.Clamp01(1f - (readyTime - Time.time) / chopRepeat);

    public event System.Action Fired;

    private void Awake()
    {
        if (aim == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            aim = cam != null ? cam.transform : transform;
        }
        if (arms == null) arms = GetComponentInChildren<PlayerArmsAnimator>();
        if (arms == null) arms = GetComponent<PlayerArmsAnimator>();
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        var wind = GetComponent<WindBurstEffect>();
        if (wind != null) Destroy(wind);

        chopAction = new InputAction("Chop", InputActionType.Button);
        chopAction.AddBinding("<Mouse>/leftButton");
        chopAction.AddBinding("<Mouse>/rightButton");
        chopAction.AddBinding("<Gamepad>/rightTrigger");
        chopAction.AddBinding("<Gamepad>/leftTrigger");
    }

    private void OnEnable() => chopAction.Enable();
    private void OnDisable()
    {
        chopAction.Disable();
        chopStart = -999f;
    }
    private void OnDestroy()
    {
        chopAction.Dispose();
        if (trail != null) Destroy(trail);
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (chopAction.WasPressedThisFrame() && IsReady) Fire();

        float t = Time.time - chopStart;
        if (!struck && t >= chopWindUp + chopStrike * 0.45f)
        {
            struck = true;
            Strike();
        }
    }

    public static event System.Action Chopped;

    public void Fire()
    {
        Chopped?.Invoke();
        readyTime = Time.time + chopRepeat;
        chopStart = Time.time;
        struck = false;
        Sfx.Play("swing", 0.75f, 1.25f);
        FindBones();
        if (trail != null) trail.Trigger();
    }

    private void Strike()
    {
        Vector3 origin = aim.position;
        Vector3 forward = Flat(aim.forward);
        if (forward == Vector3.zero) forward = Flat(transform.forward);
        float half = chopCone * 0.5f;
        int n = Physics.OverlapSphereNonAlloc(origin, chopReach, hits, chopLayers, QueryTriggerInteraction.Ignore);
        done.Clear();
        bool hitSomething = false;
        for (int i = 0; i < n; i++)
        {
            Collider col = hits[i];
            if (col.transform.IsChildOf(transform)) continue;
            Vector3 closest = col.ClosestPoint(origin);
            Vector3 to = Flat(closest - origin);
            if (Vector3.Distance(Flat2(origin), Flat2(closest)) > chopReach) continue;
            if (to != Vector3.zero && Vector3.Angle(forward, to) > half) continue;
            if (Mathf.Abs(closest.y - origin.y) > 2.2f) continue;

            Vector3 dir = to == Vector3.zero ? forward : Vector3.Slerp(to, forward, 0.5f).normalized;
            IDamageable d = col.GetComponentInParent<IDamageable>();
            IKnockbackable k = col.GetComponentInParent<IKnockbackable>();
            Object key = d as Object ?? k as Object;
            if (key == null)
            {
                Rigidbody rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic && done.Add(rb)) rb.AddForce(dir * chopPush + Vector3.up * chopLift, ForceMode.VelocityChange);
                continue;
            }
            if (!done.Add(key)) continue;
            Vector3 point = col.ClosestPoint(origin + forward * chopReach * 0.5f);
            if (d != null) { d.TakeHit(damage, point); Sfx.Play("chop_hit"); }
            k?.ApplyKnockback(dir * chopPush + Vector3.up * chopLift);
            MagicFx.Burst(point, trailColor, 12, 4f, 0.15f, 0.25f, particleShader);
            hitSomething = true;
        }
        if (hitSomething) Fired?.Invoke();
    }

    private void FindBones()
    {
        Animator current = arms != null ? arms.Arms : null;
        if (current == posedArms && upperArm != null) return;
        posedArms = current;
        upperArm = forearm = hand = fingerTip = null;
        fingers.Clear();
        if (current == null) return;

        foreach (Transform t in current.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "upper_arm.R") upperArm = t;
            else if (t.name == "forearm.R") forearm = t;
            else if (t.name == "hand.R") hand = t;
            else if (t.name == "middle_03.R") fingerTip = t;
        }

        foreach (SkinnedMeshRenderer smr in current.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = smr.sharedMesh != null ? smr.sharedMesh.bindposes : null;
            if (binds == null || binds.Length != bones.Length) continue;
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null) index[bones[i]] = i;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i];
                if (b == null || !b.name.EndsWith(".R")) continue;
                if (!(b.name.StartsWith("index") || b.name.StartsWith("middle") || b.name.StartsWith("ring") ||
                      b.name.StartsWith("pinky") || b.name.StartsWith("thumb"))) continue;
                if (b.parent == null || !index.TryGetValue(b.parent, out int p)) continue;
                Matrix4x4 local = binds[p] * binds[i].inverse;
                fingers.Add((b, local.rotation));
            }
        }

        if (hand != null && fingerTip != null)
        {
            if (trail == null) trail = gameObject.AddComponent<SlashTrail>();
            trail.Setup(hand, fingerTip, new Vector2(chopWindUp * 0.8f, chopWindUp + chopStrike + 0.03f), trailColor, 0.1f, particleShader);
        }
    }

    private void LateUpdate()
    {
        float t = Time.time - chopStart;
        float total = chopWindUp + chopStrike + chopRecover;
        if (t < 0f || t > total || upperArm == null || posedArms == null || !posedArms.isActiveAndEnabled) return;

        Vector3 armAngles; float elbow, open, roll;
        if (t < chopWindUp)
        {
            float k = Smooth(t / chopWindUp);
            armAngles = windUpArm * k; elbow = windUpElbow * k; open = k; roll = handRoll * k;
        }
        else if (t < chopWindUp + chopStrike)
        {
            float k = (t - chopWindUp) / chopStrike;
            k = k * k * (3f - 2f * k);
            armAngles = Vector3.Lerp(windUpArm, strikeArm, k); elbow = Mathf.Lerp(windUpElbow, strikeElbow, k); open = 1f; roll = handRoll;
        }
        else
        {
            float k = Smooth((t - chopWindUp - chopStrike) / chopRecover);
            armAngles = strikeArm * (1f - k); elbow = strikeElbow * (1f - k); open = 1f - k; roll = handRoll * (1f - k);
        }

        Vector3 right = aim.right, up = aim.up, fwd = aim.forward;
        upperArm.rotation = Quaternion.AngleAxis(armAngles.y, up) * Quaternion.AngleAxis(armAngles.x, right) *
                            Quaternion.AngleAxis(armAngles.z, fwd) * upperArm.rotation;
        if (forearm != null) forearm.rotation = Quaternion.AngleAxis(elbow, right) * forearm.rotation;
        if (hand != null && forearm != null)
        {
            Vector3 along = (hand.position - forearm.position).normalized;
            hand.rotation = Quaternion.AngleAxis(roll, along) * hand.rotation;
        }
        foreach (var (bone, openRot) in fingers)
            if (bone != null) bone.localRotation = Quaternion.Slerp(bone.localRotation, openRot, open);
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }
    private static Vector3 Flat2(Vector3 v) { v.y = 0f; return v; }

    private void OnDrawGizmosSelected()
    {
        Transform a = aim != null ? aim : transform;
        Vector3 f = Flat(a.forward);
        if (f == Vector3.zero) return;
        Gizmos.color = new Color(0.6f, 0.9f, 1f);
        Vector3 l = Quaternion.Euler(0f, -chopCone * 0.5f, 0f) * f * chopReach;
        Vector3 r = Quaternion.Euler(0f, chopCone * 0.5f, 0f) * f * chopReach;
        Gizmos.DrawLine(a.position, a.position + l);
        Gizmos.DrawLine(a.position, a.position + r);
        Gizmos.DrawLine(a.position + l, a.position + r);
    }
}
