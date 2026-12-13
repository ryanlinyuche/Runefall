using UnityEngine;

public class StaffPickup : MonoBehaviour
{
    [SerializeField] private PlayerStaff playerStaff;
    [Tooltip("The visible staff model (child). It hovers and spins; the root stays put.")]
    [SerializeField] private Transform model;
    [SerializeField] private float pickupRadius = 1.6f;

    [Header("Idle motion")]
    [SerializeField] private float hoverHeight = 0.6f;
    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float bobSpeed = 1.5f;
    [SerializeField] private float spinSpeed = 45f;

    [Header("Glow")]
    [SerializeField] private Color glowColor = new Color(0.35f, 0.65f, 1f);
    [SerializeField] private float glowIntensity = 4f;
    [SerializeField] private float glowRange = 7f;
    [SerializeField] private float glowPulse = 0.35f;

    private Light glow;
    private Transform playerTransform;
    private float halfHeight;

    private void Awake()
    {
        if (playerStaff == null) playerStaff = FindAnyObjectByType<PlayerStaff>();
        if (playerStaff != null) playerTransform = playerStaff.transform;
        if (model == null && transform.childCount > 0) model = transform.GetChild(0);
        if (model != null) model = SwordPickup.MakeUpright(model, transform, 0f, out halfHeight);

        var lightGo = new GameObject("Staff Glow");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = Vector3.up * (hoverHeight + Mathf.Max(halfHeight * 1.2f, 1f));
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = glowColor;
        glow.range = glowRange;
        glow.intensity = glowIntensity;
        glow.shadows = LightShadows.None;
        SwordPickup.AddPillar(transform, glowColor * 2f);
    }

    public void PlaceAt(Vector3 groundPoint, Quaternion facing)
    {
        transform.SetPositionAndRotation(groundPoint, facing);
    }

    private void Update()
    {
        float t = Time.time;
        if (model != null)
        {
            model.localPosition = Vector3.up * (hoverHeight + halfHeight + Mathf.Sin(t * bobSpeed) * bobHeight);
            model.localRotation = Quaternion.Euler(0f, t * spinSpeed, 0f);
        }
        if (glow != null)
            glow.intensity = glowIntensity * (1f + Mathf.Sin(t * 3f) * glowPulse);

        if (playerTransform == null || playerStaff == null || playerStaff.HasStaff) return;

        Vector3 d = playerTransform.position - transform.position;
        float vertical = Mathf.Abs(d.y);
        d.y = 0f;
        if (d.magnitude <= pickupRadius && vertical < 3f)
        {
            playerStaff.Equip();
            Destroy(gameObject);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = glowColor;
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }
}
