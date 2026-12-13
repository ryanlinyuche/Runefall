using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public class PlayerStaff : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController player;
    [SerializeField] private PlayerArmsAnimator armsAnimator;
    [Tooltip("The empty-handed arms model, hidden once the staff is picked up.")]
    [SerializeField] private GameObject bareArms;
    [Tooltip("The arms-holding-staff model (starts inactive).")]
    [SerializeField] private GameObject staffArms;
    [SerializeField] private RuntimeAnimatorController staffArmsController;
    [Tooltip("Where the jab is aimed from (the camera).")]
    [SerializeField] private Transform aim;
    [Tooltip("Optional: the staff's magic particles, which flare up when a jab lands.")]
    [SerializeField] private StaffMagicParticles magic;

    [Header("Jab")]
    [SerializeField] private string jabState = "Jab";
    [Tooltip("Length of the jab animation (36 frames at 24 fps).")]
    [SerializeField] private float jabDuration = 1.5f;
    [Tooltip("Seconds into the jab when the thrust connects (frame ~12).")]
    [SerializeField] private float hitTime = 0.46f;
    [Tooltip("You can jab again this long after starting one (cuts the slow recovery short).")]
    [SerializeField] private float jabCooldown = 0.9f;
    [SerializeField] private float hitRange = 3.2f;
    [SerializeField] private float hitRadius = 0.7f;
    [SerializeField] private float jabForce = 16f;
    [SerializeField] private float jabLift = 3f;
    [Tooltip("Damage per jab to enemies that have health.")]
    [SerializeField] private int jabDamage = 1;
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Magic circle attack (left click)")]
    [Tooltip("Left click (gamepad right trigger): the staff thrusts out and stays there, a magic circle opens at its head and a white laser fires through it at the crosshair.")]
    [SerializeField] private string magicPointName = "Staff_MagicPoint";
    [Tooltip("Seconds into the jab animation to freeze on: frame 16 (24 fps), staff fully thrust out.")]
    [SerializeField] private float beamPoseTime = 0.625f;
    [Tooltip("Where in the jab animation the thrust starts from (skips the wind-up).")]
    [SerializeField] private float beamPoseStart = 0.25f;
    [Tooltip("Time for the rest of the jab to play out after the laser stops.")]
    [SerializeField] private float beamRecoverTime = 0.6f;
    [Tooltip("The circle opens this long after clicking...")]
    [SerializeField] private float circleAppearTime = 0.3f;
    [Tooltip("...and the laser fires this long after clicking.")]
    [SerializeField] private float beamFireTime = 0.6f;
    [Tooltip("How long the laser fires for.")]
    [SerializeField] private float laserDuration = 2.5f;
    [Tooltip("Seconds after the laser stops before the attack can be cast again.")]
    [SerializeField] private float castCooldown = 5f;
    [ColorUsage(false, true)] [SerializeField] private Color beamColor = new Color(3f, 3f, 3.4f, 1f);
    [SerializeField] private float beamRange = 60f;
    [SerializeField] private float beamRadius = 0.15f;
    [SerializeField] private int beamDamage = 1;
    [Tooltip("Each enemy takes beam damage at most this often.")]
    [SerializeField] private float beamDamageInterval = 0.35f;
    [Tooltip("Push given to enemies by each beam hit (horizontal, upward).")]
    [SerializeField] private Vector2 beamKnockback = new Vector2(3f, 0.5f);
    [SerializeField] private float circleDiameter = 0.8f;
    [Tooltip("The circle sits this far in front of the staff head.")]
    [SerializeField] private float circleOffset = 0.3f;
    [Tooltip("URP 'Particles/Unlit' shader (circle and laser). Found automatically if empty.")]
    [SerializeField] private Shader particleShader;

    [Header("Sword")]
    [Tooltip("The sword view (AstaSwordView prefab). Loaded from Resources if empty.")]
    [SerializeField] private PlayerSword swordViewPrefab;
    [Tooltip("Run speed multiplier with the bare hands out (nothing heavy to carry).")]
    [SerializeField] private float handsRunSpeed = 1.3f;
    [Tooltip("Where the guard sits, as a fraction of the screen height from the bottom edge: the sword is lowered (or raised) to match the first time it's drawn, so just a little of the handle shows. Negative = handle fully hidden. Set below -1 to turn this off and use Sword Offset's Y as it is.")]
    [SerializeField] private float swordGuardScreenHeight = 0.06f;
    [Tooltip("Where the sword's grip sits relative to the camera (Y is adjusted automatically, see above).")]
    [SerializeField] private Vector3 swordOffset = new Vector3(0.3f, -0.42f, 0.3f);
    [SerializeField] private Vector3 swordRotation = new Vector3(0f, 180f, 0f);
    [SerializeField] private float swordScale = 0.34f;

    [Header("Switching staff / sword")]
    [Tooltip("Time to lower one set of arms (and the same again to raise the other).")]
    [SerializeField] private float switchTime = 0.15f;
    [Tooltip("How far the arms drop out of view while switching.")]
    [SerializeField] private float switchDepth = 0.4f;

    [Header("Walk bob (staff arms)")]
    [SerializeField] private float bobAmount = 0.03f;
    [SerializeField] private float bobFrequency = 1.6f;
    [Tooltip("Scales bob speed and size (was the sprint multiplier; movement is always that fast now).")]
    [FormerlySerializedAs("sprintBobMultiplier")]
    [SerializeField] private float speedBobMultiplier = 1.5f;

    public enum Weapon { Staff, Sword, Hands }

    public bool HasStaff { get; private set; }
    public bool HasSword { get; private set; }
    public bool HasAnyWeapon => HasStaff || HasSword;
    public event System.Action Equipped;
    public event System.Action SwordEquipped;
    public bool Has(Weapon w) => w == Weapon.Hands || (w == Weapon.Staff ? HasStaff : HasSword);
    public Weapon Current { get; private set; } = Weapon.Hands;
    public event System.Action<Weapon> WeaponChanged;
    public Weapon Incoming => switchTarget;

    public float CastCooldown01 => beaming ? 1f : Mathf.Clamp01((nextBeamTime - Time.time) / Mathf.Max(castCooldown, 0.01f));
    public bool CastReady => StaffOut && !beaming && Time.time >= nextBeamTime;
    public bool Beaming => beaming;
    public float CastCooldownSeconds => castCooldown;
    public float CastCooldownRemaining => Mathf.Max(0f, nextBeamTime - Time.time);
    public PlayerSword Sword => sword;
    public bool StaffOut { get; private set; }

    private InputAction switchAction, swordAction, staffAction, handsAction;
    private PlayerSword sword;
    private bool swordFitted;
    private int swordShownFrames;
    private PlayerWindBurst windBurst;
    private float switchStart = -10f;
    private Weapon switchTarget = Weapon.Hands;
    private AudioSource beamHum;
    private bool switchSwapped = true;
    public bool Switching => !switchSwapped || Time.time - switchStart < switchTime * 2f;

    private InputAction attackAction, beamAction;
    private bool beaming;
    private float beamStart, nextBeamTime;
    private MagicCircle circle;
    private MagicLaser beamLaser;
    private Transform magicPoint;
    private float nextJabTime;
    private float pendingHitTime = -1f;
    private Vector3 staffArmsBasePos, bareArmsBasePos;
    private float bobPhase, bobWeight;
    private readonly Collider[] hits = new Collider[32];
    private readonly System.Collections.Generic.HashSet<IDamageable> damaged = new System.Collections.Generic.HashSet<IDamageable>();

    private void Awake()
    {
        if (player == null) player = GetComponent<FirstPersonController>();
        if (armsAnimator == null) armsAnimator = GetComponent<PlayerArmsAnimator>();
        if (aim == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            aim = cam != null ? cam.transform : transform;
        }
        if (staffArms != null)
        {
            staffArmsBasePos = staffArms.transform.localPosition;
            staffArms.SetActive(false);
        }
        if (bareArms != null) bareArmsBasePos = bareArms.transform.localPosition;
        windBurst = GetComponent<PlayerWindBurst>();
        if (GetComponent<PlayerShield>() == null) gameObject.AddComponent<PlayerShield>();
        if (GetComponent<PlayerHollowPurple>() == null) gameObject.AddComponent<PlayerHollowPurple>();
        if (GetComponent<PlayerStaffHeal>() == null) gameObject.AddComponent<PlayerStaffHeal>();
        if (FindAnyObjectByType<PlayerHud>() == null) gameObject.AddComponent<PlayerHud>();

        switchAction = new InputAction("SwitchWeapon", InputActionType.Button);
        switchAction.AddBinding("<Keyboard>/q");
        switchAction.AddBinding("<Gamepad>/buttonNorth");
        staffAction = new InputAction("Staff", InputActionType.Button, "<Keyboard>/1");
        swordAction = new InputAction("Sword", InputActionType.Button, "<Keyboard>/2");
        handsAction = new InputAction("Hands", InputActionType.Button, "<Keyboard>/3");

        attackAction = new InputAction("StaffJab", InputActionType.Button);
        attackAction.AddBinding("<Mouse>/rightButton");
        attackAction.AddBinding("<Gamepad>/leftTrigger");
        beamAction = new InputAction("StaffCast", InputActionType.Button);
        beamAction.AddBinding("<Mouse>/leftButton");
        beamAction.AddBinding("<Gamepad>/rightTrigger");
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
    }

    private void OnEnable() { attackAction.Enable(); beamAction.Enable(); switchAction.Enable(); swordAction.Enable(); staffAction.Enable(); handsAction.Enable(); }
    private void OnDisable() { attackAction.Disable(); beamAction.Disable(); switchAction.Disable(); swordAction.Disable(); staffAction.Disable(); handsAction.Disable(); if (beaming) EndBeam(); }
    private void OnDestroy() { attackAction.Dispose(); beamAction.Dispose(); switchAction.Dispose(); swordAction.Dispose(); staffAction.Dispose(); handsAction.Dispose(); }

    public void Equip()
    {
        if (HasStaff) return;
        HasStaff = true;

        ShowArms(Weapon.Staff);
        nextJabTime = Time.time + 0.3f;
        if (staffArms != null)
            foreach (Transform t in staffArms.GetComponentsInChildren<Transform>(true))
                if (t.name == magicPointName) { magicPoint = t; break; }
        Equipped?.Invoke();
    }

    public void EquipSword()
    {
        if (HasSword) return;
        HasSword = true;
        if (sword == null) CreateSword();
        if (beaming) EndBeam();
        ShowArms(Weapon.Sword);
        Sfx.Play("draw_sword");
        SwordEquipped?.Invoke();
    }

    private void Update()
    {
        if (player != null) player.WeaponSpeedMultiplier = Current == Weapon.Hands ? handsRunSpeed : 1f;
        if (!HasAnyWeapon) return;
        bool locked = Cursor.lockState == CursorLockMode.Locked;

        if (locked) HandleSwitchInput();
        UpdateSwitch();
        if (!StaffOut || Switching) return;

        if (beaming)
        {
            if (!locked || Time.time - beamStart > beamFireTime + laserDuration) EndBeam();
            return;
        }
        if (beamAction.WasPressedThisFrame() && locked && Time.time >= nextBeamTime && pendingHitTime < 0f)
        {
            StartBeam();
            return;
        }

        if (attackAction.WasPressedThisFrame() && locked && Time.time >= nextJabTime)
        {
            nextJabTime = Time.time + jabCooldown;
            pendingHitTime = Time.time + hitTime;
            Sfx.Play("swing", 0.6f, 1.15f);
            if (armsAnimator != null) armsAnimator.PlayAction(jabState, Mathf.Min(jabDuration, jabCooldown + 0.3f));
        }

        if (pendingHitTime > 0f && Time.time >= pendingHitTime)
        {
            pendingHitTime = -1f;
            DoHit();
        }
    }

    private void LateUpdate()
    {
        if (!HasAnyWeapon || staffArms == null || player == null) return;
        UpdateBeamVisuals();

        float st = Time.time - switchStart;
        float dip = st < switchTime ? st / switchTime : st < switchTime * 2f ? 1f - (st - switchTime) / switchTime : 0f;
        Vector3 down = Vector3.down * switchDepth * Mathf.SmoothStep(0f, 1f, dip);
        if (sword != null)
        {
            sword.GetPose(swordOffset + down, Quaternion.Euler(swordRotation), out Vector3 sp, out Quaternion sr);
            sword.transform.localPosition = sp;
            sword.transform.localRotation = sr;
        }
        if (bareArms != null && bareArms.activeSelf) bareArms.transform.localPosition = bareArmsBasePos + down;
        if (sword != null && !swordFitted && sword.gameObject.activeInHierarchy && !Switching && sword.IsIdle && sword.GuardBlend <= 0f && ++swordShownFrames > 2)
            FitSword();

        Vector3 v = player.Velocity;
        bool moving = player.IsGrounded && new Vector2(v.x, v.z).magnitude > 0.5f && !beaming;
        bobWeight = Mathf.MoveTowards(bobWeight, moving ? 1f : 0f, Time.deltaTime * 4f);
        float speedMul = speedBobMultiplier;
        bobPhase += Time.deltaTime * bobFrequency * speedMul * Mathf.PI * 2f;

        float amount = bobAmount * bobWeight * speedMul;
        Vector3 offset = new Vector3(Mathf.Cos(bobPhase) * amount * 0.6f, -Mathf.Abs(Mathf.Sin(bobPhase)) * amount, 0f);
        staffArms.transform.localPosition = staffArmsBasePos + offset + down;
    }

    private void DoHit()
    {
        if (magic != null) magic.Burst();

        Vector3 start = aim.position;
        Vector3 dir = aim.forward;
        Vector3 end = start + dir * hitRange;
        int count = Physics.OverlapCapsuleNonAlloc(start, end, hitRadius, hits, hitLayers, QueryTriggerInteraction.Ignore);

        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        flat = flat.sqrMagnitude > 0.001f ? flat.normalized : transform.forward;

        damaged.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i];
            if (c.transform.IsChildOf(transform)) continue;

            IDamageable d = c.GetComponentInParent<IDamageable>();
            if (d != null && damaged.Add(d))
            {
                d.TakeHit(jabDamage, c.ClosestPoint(start + dir * hitRange * 0.6f));
                Sfx.Play("staff_hit");
            }

            IKnockbackable k = c.GetComponentInParent<IKnockbackable>();
            if (k != null)
            {
                k.ApplyKnockback(flat * jabForce + Vector3.up * jabLift);
                continue;
            }
            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic)
                rb.AddForce(flat * jabForce + Vector3.up * jabLift, ForceMode.VelocityChange);
        }
    }

    private void HandleSwitchInput()
    {
        Weapon want = switchTarget;
        float scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (switchAction.WasPressedThisFrame() || scroll < -0.01f) want = NextOwned(switchTarget, 1);
        else if (scroll > 0.01f) want = NextOwned(switchTarget, 2);
        if (staffAction.WasPressedThisFrame() && HasStaff) want = Weapon.Staff;
        if (swordAction.WasPressedThisFrame() && HasSword) want = Weapon.Sword;
        if (handsAction.WasPressedThisFrame()) want = Weapon.Hands;
        if (want == switchTarget || Switching) return;

        if (beaming) EndBeam();
        pendingHitTime = -1f;
        switchTarget = want;
        Sfx.Play(want == Weapon.Sword ? "draw_sword" : want == Weapon.Staff ? "draw_staff" : "draw_hands");
        switchStart = Time.time;
        switchSwapped = false;
    }

    private Weapon NextOwned(Weapon from, int step)
    {
        Weapon w = from;
        for (int i = 0; i < 3; i++)
        {
            w = (Weapon)(((int)w + step) % 3);
            if (Has(w)) return w;
        }
        return from;
    }

    private void UpdateSwitch()
    {
        if (!switchSwapped && Time.time - switchStart >= switchTime)
        {
            switchSwapped = true;
            ShowArms(switchTarget);
        }
    }

    private void FitSword()
    {
        swordFitted = true;
        if (swordGuardScreenHeight < -1f || sword.BladeBase == null) return;
        Camera cam = aim.GetComponent<Camera>();
        if (cam == null) return;
        Vector3 guard = aim.InverseTransformPoint(sword.BladeBase.position);
        if (guard.z <= 0.01f) return;
        float halfHeight = guard.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float targetY = halfHeight * (2f * swordGuardScreenHeight - 1f);
        swordOffset.y += (targetY - guard.y) / Mathf.Max(aim.lossyScale.y, 0.0001f);
        sword.transform.localPosition = swordOffset;
    }

    private void CreateSword()
    {
        PlayerSword prefab = swordViewPrefab != null ? swordViewPrefab : Resources.Load<PlayerSword>("AstaSwordView");
        if (prefab == null) { Debug.LogWarning("PlayerStaff: no AstaSwordView prefab found.", this); return; }
        sword = Instantiate(prefab, aim, false);
        sword.name = "Asta Sword View";
        sword.transform.localPosition = swordOffset;
        sword.transform.localRotation = Quaternion.Euler(swordRotation);
        sword.transform.localScale = Vector3.one * swordScale;
        sword.Init(transform, aim);
        sword.gameObject.SetActive(false);
    }

    private void ShowArms(Weapon weapon)
    {
        bool staff = weapon == Weapon.Staff, hands = weapon == Weapon.Hands;
        Current = weapon;
        StaffOut = staff;
        switchTarget = weapon;
        if (bareArms != null) bareArms.SetActive(hands);
        if (staffArms != null) staffArms.SetActive(staff);
        if (sword != null) sword.gameObject.SetActive(weapon == Weapon.Sword);
        if (armsAnimator != null)
        {
            if (staff && staffArms != null) armsAnimator.SetArms(staffArms.GetComponentInChildren<Animator>(), staffArmsController);
            else if (hands && bareArms != null) armsAnimator.SetArms(bareArms.GetComponentInChildren<Animator>(), null);
            else armsAnimator.SetArms(null, null);
        }
        if (windBurst != null) windBurst.enabled = hands;
        nextJabTime = Mathf.Max(nextJabTime, Time.time + 0.2f);
        WeaponChanged?.Invoke(weapon);
    }

    private void StartBeam()
    {
        beaming = true;
        beamStart = Time.time;
        Sfx.Play("beam_start");
        beamHum = Sfx.Loop("beam_loop");
        pendingHitTime = -1f;
        if (armsAnimator != null) armsAnimator.HoldPose(jabState, beamPoseStart, beamPoseTime);
    }

    private void EndBeam()
    {
        beaming = false;
        Sfx.StopLoop(beamHum);
        beamHum = null;
        if (beamLaser != null) { beamLaser.Stop(); beamLaser = null; }
        if (circle != null) { circle.Close(); circle = null; }
        if (armsAnimator != null) armsAnimator.ReleasePose(beamRecoverTime);
        nextBeamTime = Time.time + castCooldown;
        nextJabTime = Mathf.Max(nextJabTime, Time.time + 0.4f);
    }

    private Vector3 CrosshairPoint()
    {
        Vector3 from = aim.position, dir = aim.forward;
        float best = beamRange;
        foreach (RaycastHit h in Physics.RaycastAll(from, dir, beamRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && h.distance < best) best = h.distance;
        return from + dir * best;
    }

    private void UpdateBeamVisuals()
    {
        if (!beaming) return;
        float t = Time.time - beamStart;
        Vector3 head = magicPoint != null ? magicPoint.position : aim.position + aim.forward * 1.2f;
        Vector3 target = CrosshairPoint();
        Vector3 dir = target - head;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : aim.forward;
        Vector3 centre = head + dir * circleOffset;

        if (circle == null && t >= circleAppearTime)
            circle = MagicCircle.Create(circleDiameter, beamColor * 0.7f, particleShader);
        if (circle != null) circle.SetPose(centre, dir);

        if (beamLaser == null && t >= beamFireTime)
        {
            beamLaser = MagicLaser.Create(centre, dir, beamRadius, beamRange, beamColor, beamDamage, beamKnockback,
                                          beamDamageInterval, transform, particleShader);
            beamLaser.HitsEnemies = true;
            if (magic != null) magic.Burst();
        }
        if (beamLaser != null) beamLaser.Aim(centre, dir);
    }

    private void OnDrawGizmosSelected()
    {
        Transform a = aim != null ? aim : transform;
        Gizmos.color = new Color(0.4f, 0.7f, 1f);
        Gizmos.DrawWireSphere(a.position + a.forward * hitRange, hitRadius);
        Gizmos.DrawLine(a.position, a.position + a.forward * hitRange);
    }
}
