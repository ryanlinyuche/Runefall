using UnityEngine;

public class HeartPickup : MonoBehaviour
{
    public const float DropChance = 0.1f;

    [SerializeField] private int heal = 1;
    [SerializeField] private float hoverHeight = 0.9f;
    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float spinSpeed = 140f;
    [Tooltip("Collected when the player's body is this close.")]
    [SerializeField] private float collectRadius = 0.9f;
    [Tooltip("Drifts toward the player inside this range (only when they're missing hearts).")]
    [SerializeField] private float magnetRadius = 3.5f;
    [SerializeField] private float magnetSpeed = 9f;
    [SerializeField] private float lifetime = 30f;
    [ColorUsage(false, true)] [SerializeField] private Color glowColor = new Color(3f, 0.25f, 0.35f, 1f);

    private static HeartPickup prefab;
    private PlayerHealth player;
    private CharacterController playerBody;
    private Transform model;
    private Vector3 rest;
    private float born;
    private Light glow;

    public static void TryDrop(Vector3 at)
    {
        GameFlow.CountKill();
        if (Random.value >= DropChance) return;
        if (prefab == null) prefab = Resources.Load<HeartPickup>("HeartPickup");
        if (prefab == null) { Debug.LogWarning("HeartPickup: no Resources/HeartPickup prefab."); return; }

        float best = float.MaxValue; Vector3 ground = Vector3.zero;
        foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up, Vector3.down, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<IDamageable>() != null || h.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            if (h.distance < best) { best = h.distance; ground = h.point; }
        }
        if (best == float.MaxValue) return;
        Instantiate(prefab, ground, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
    }

    private void Awake()
    {
        model = new GameObject("Spin").transform;
        model.SetParent(transform, false);
        while (transform.childCount > 1) transform.GetChild(0).SetParent(model, false);
        rest = model.localScale;
        born = Time.time;
        transform.position += Vector3.up * hoverHeight;

        var lg = new GameObject("Heart Glow");
        lg.transform.SetParent(transform, false);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = glowColor / Mathf.Max(glowColor.maxColorComponent, 1f);
        glow.range = 3f;
        glow.intensity = 1.5f;
        glow.shadows = LightShadows.None;
        foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.GetComponentInParent<PlayerHealth>();
            playerBody = p.GetComponentInParent<CharacterController>();
        }
        MagicFx.Burst(transform.position, glowColor, 16, 2.5f, 0.15f, 0.5f, null);
    }

    private void Update()
    {
        float age = Time.time - born;
        if (age >= lifetime) { Destroy(gameObject); return; }

        float appear = Mathf.Clamp01(age / 0.35f);
        float pop = appear < 1f ? Mathf.SmoothStep(0f, 1f, appear) * (1f + 0.3f * Mathf.Sin(appear * Mathf.PI)) : 1f;
        bool hidden = lifetime - age < 5f && Mathf.Repeat(age * 6f, 1f) < 0.35f;
        model.gameObject.SetActive(!hidden);
        model.localScale = rest * pop;
        model.localRotation = Quaternion.Euler(0f, age * spinSpeed, 0f);
        model.localPosition = Vector3.up * (bobHeight * Mathf.Sin(age * 2.6f));
        glow.intensity = 1.2f + 0.5f * Mathf.Sin(age * 5f);

        if (player == null || player.IsDead) return;
        Vector3 me = model.position;
        Vector3 body = playerBody != null ? playerBody.ClosestPoint(me) : player.transform.position;
        float d = Vector3.Distance(me, body);
        if (player.IsFull) return;

        if (d <= collectRadius) { Collect(); return; }
        if (d <= magnetRadius)
        {
            Vector3 aim = playerBody != null ? playerBody.bounds.center : player.transform.position;
            transform.position = Vector3.MoveTowards(transform.position, aim, magnetSpeed * (1.2f - d / magnetRadius) * Time.deltaTime);
        }
    }

    private void Collect()
    {
        if (!player.Heal(heal)) return;
        Sfx.Play("heart_pickup", 1f, 1.3f, 0.03f);
        MagicFx.Burst(model.position, glowColor, 30, 4f, 0.2f, 0.6f, null);
        MagicFx.Burst(model.position, new Color(2.5f, 2.2f, 2.2f, 1f), 10, 2f, 0.12f, 0.4f, null);
        Destroy(gameObject);
    }
}
