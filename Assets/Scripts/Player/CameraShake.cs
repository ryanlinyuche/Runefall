using UnityEngine;

public class CameraShake : MonoBehaviour
{
    private const float MaxOffset = 0.22f;
    private const float MaxAngle = 2.6f;
    private const float Decay = 2.2f;

    private static CameraShake instance;
    private float trauma;
    private Vector3 lastOffset;
    private Quaternion lastRotation = Quaternion.identity;
    private float seed;

    public static void Add(float amount)
    {
        if (amount <= 0f) return;
        if (instance == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            instance = cam.GetComponent<CameraShake>();
            if (instance == null) instance = cam.gameObject.AddComponent<CameraShake>();
        }
        instance.trauma = Mathf.Min(1f, instance.trauma + amount);
    }

    public static void AddAt(Vector3 point, float amount, float range)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float d = Vector3.Distance(cam.transform.position, point);
        Add(amount * Mathf.Clamp01(1f - d / Mathf.Max(range, 0.01f)));
    }

    private void Awake()
    {
        seed = Random.value * 100f;
    }

    private void LateUpdate()
    {
        transform.localPosition -= lastOffset;
        transform.localRotation *= Quaternion.Inverse(lastRotation);

        trauma = Mathf.MoveTowards(trauma, 0f, Decay * Time.unscaledDeltaTime);
        float k = trauma * trauma;
        float t = Time.unscaledTime * 28f;
        lastOffset = new Vector3(Noise(t, 0f), Noise(t, 1f), 0f) * (MaxOffset * k);
        lastRotation = Quaternion.Euler(Noise(t, 2f) * MaxAngle * k, Noise(t, 3f) * MaxAngle * k, Noise(t, 4f) * MaxAngle * 0.6f * k);

        transform.localPosition += lastOffset;
        transform.localRotation *= lastRotation;
    }

    private float Noise(float t, float channel) => Mathf.PerlinNoise(seed + channel * 17.3f, t) * 2f - 1f;

    private void OnDisable()
    {
        transform.localPosition -= lastOffset;
        transform.localRotation *= Quaternion.Inverse(lastRotation);
        lastOffset = Vector3.zero;
        lastRotation = Quaternion.identity;
    }
}
