using System.Collections;
using UnityEngine;

public class FallingTile : MonoBehaviour
{
    public enum TileState { Idle, Warning, Falling, Down, Rising, Collapsed }

    [Header("Warning")]
    [SerializeField] private float warningTime = 1.75f;
    [Tooltip("Maximum shake offset in world units, reached at the end of the warning.")]
    [SerializeField] private float shakeAmount = 0.15f;
    [SerializeField] private float shakeFrequency = 35f;
    [SerializeField] private Color warningColor = new Color(1f, 0.25f, 0.2f);
    [Tooltip("How many times per second the tile flashes at the start / end of the warning.")]
    [SerializeField] private Vector2 flashRate = new Vector2(2f, 9f);

    [Header("Fall")]
    [SerializeField] private float fallDistance = 80f;
    [SerializeField] private float fallGravity = 30f;
    [Tooltip("Seconds the tile stays down before rising.")]
    [SerializeField] private float downTime = 3f;

    [Header("Rise")]
    [SerializeField] private float riseTime = 2.5f;

    [Header("Permanent collapse")]
    [Tooltip("How far the tile drops when the whole floor collapses before it vanishes.")]
    [SerializeField] private float collapseDistance = 70f;
    [SerializeField] private float collapseGravity = 40f;
    [Tooltip("Max tumble speed in degrees per second while collapsing.")]
    [SerializeField] private float collapseTumble = 25f;

    [Header("Tint")]
    [Tooltip("Renderers to tint during the warning. If empty, uses renderers whose name contains " +
             "Tint Name Filter, or every renderer on the tile if none match.")]
    [SerializeField] private Renderer[] tintRenderers;
    [Tooltip("Auto-picks renderers with this in their name (e.g. the rune on rune stones).")]
    [SerializeField] private string tintNameFilter = "Rune";
    [Tooltip("Shader colour property to tint. URP Lit uses _BaseColor.")]
    [SerializeField] private string colorProperty = "_BaseColor";
    [Tooltip("Also tint the glow (emission) so glowing runes turn the warning colour.")]
    [SerializeField] private bool tintEmission = true;
    [SerializeField] private string emissionProperty = "_EmissionColor";
    [SerializeField] private float warningEmissionIntensity = 3f;

    public TileState State { get; private set; } = TileState.Idle;
    public bool IsIdle => State == TileState.Idle;

    private Vector3 homePosition;
    private Color[] baseColors;
    private Color[] baseEmission;
    private bool[] hasEmission;
    private MaterialPropertyBlock block;
    private int colorId, emissionId;

    private void Awake()
    {
        homePosition = transform.position;
        colorId = Shader.PropertyToID(colorProperty);
        emissionId = Shader.PropertyToID(emissionProperty);
        block = new MaterialPropertyBlock();

        if (tintRenderers == null || tintRenderers.Length == 0)
        {
            Renderer[] all = GetComponentsInChildren<Renderer>();
            var matches = new System.Collections.Generic.List<Renderer>();
            if (!string.IsNullOrEmpty(tintNameFilter))
                foreach (Renderer r in all)
                    if (r.name.Contains(tintNameFilter)) matches.Add(r);
            tintRenderers = matches.Count > 0 ? matches.ToArray() : all;
        }

        baseColors = new Color[tintRenderers.Length];
        baseEmission = new Color[tintRenderers.Length];
        hasEmission = new bool[tintRenderers.Length];
        for (int i = 0; i < tintRenderers.Length; i++)
        {
            Material m = tintRenderers[i].sharedMaterial;
            baseColors[i] = m != null && m.HasProperty(colorId) ? m.GetColor(colorId) : Color.white;
            hasEmission[i] = tintEmission && m != null && m.HasProperty(emissionId) && m.IsKeywordEnabled("_EMISSION");
            if (hasEmission[i]) baseEmission[i] = m.GetColor(emissionId);
        }
    }

    public bool Trigger()
    {
        if (State != TileState.Idle) return false;
        StartCoroutine(Sequence());
        return true;
    }

    public void Collapse(float warningTime)
    {
        if (State == TileState.Collapsed) return;
        StopAllCoroutines();
        StartCoroutine(CollapseSequence(warningTime));
    }

    private IEnumerator CollapseSequence(float warningDuration)
    {
        State = TileState.Collapsed;
        Vector3 start = transform.position;

        float t = 0f, flashPhase = 0f;
        while (t < warningDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(warningDuration, 0.01f));
            flashPhase += flashRate.y * Time.deltaTime;
            SetTint(Mathf.Lerp(0.5f, 1f, k) * (0.5f + 0.5f * Mathf.Sin(flashPhase * Mathf.PI * 2f)));

            float amp = shakeAmount * (0.5f + k);
            float s = Time.time * shakeFrequency + start.x;
            transform.position = start + new Vector3(
                (Mathf.PerlinNoise(s, 0.1f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.2f, s) - 0.5f) * 0.5f,
                (Mathf.PerlinNoise(s, s * 0.7f) - 0.5f) * 2f) * amp;
            yield return null;
        }

        SetTint(1f);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        Vector3 spin = Random.onUnitSphere * collapseTumble;
        Vector3 baseScale = transform.localScale;
        float velocity = 0f, dropped = 0f;
        while (dropped < collapseDistance)
        {
            velocity += collapseGravity * Time.deltaTime;
            dropped = Mathf.Min(collapseDistance, dropped + velocity * Time.deltaTime);
            transform.position = start + Vector3.down * dropped;
            transform.Rotate(spin * Time.deltaTime, Space.World);

            float k = dropped / collapseDistance;
            transform.localScale = baseScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, k)));
            yield return null;
        }

        gameObject.SetActive(false);
    }

    private IEnumerator Sequence()
    {
        State = TileState.Warning;
        float t = 0f, flashPhase = 0f;
        while (t < warningTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / warningTime);

            flashPhase += Mathf.Lerp(flashRate.x, flashRate.y, k) * Time.deltaTime;
            float flash = 0.5f + 0.5f * Mathf.Sin(flashPhase * Mathf.PI * 2f);
            SetTint(Mathf.Lerp(0.3f, 1f, k) * flash);

            float amp = shakeAmount * k;
            float s = Time.time * shakeFrequency;
            Vector3 offset = new Vector3(
                (Mathf.PerlinNoise(s, 0.1f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.2f, s) - 0.5f) * 0.5f,
                (Mathf.PerlinNoise(s, s * 0.7f) - 0.5f) * 2f) * amp;
            transform.position = homePosition + offset;
            yield return null;
        }

        State = TileState.Falling;
        SetTint(1f);
        float velocity = 0f, dropped = 0f;
        while (dropped < fallDistance)
        {
            velocity += fallGravity * Time.deltaTime;
            dropped = Mathf.Min(fallDistance, dropped + velocity * Time.deltaTime);
            transform.position = homePosition + Vector3.down * dropped;
            yield return null;
        }

        State = TileState.Down;
        SetTint(0f);
        yield return new WaitForSeconds(downTime);

        State = TileState.Rising;
        Vector3 low = homePosition + Vector3.down * fallDistance;
        t = 0f;
        while (t < riseTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / riseTime);
            float eased = 1f - Mathf.Pow(1f - k, 3f);
            transform.position = Vector3.LerpUnclamped(low, homePosition, eased);
            yield return null;
        }

        transform.position = homePosition;
        State = TileState.Idle;
    }

    private void SetTint(float amount)
    {
        for (int i = 0; i < tintRenderers.Length; i++)
        {
            Renderer r = tintRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(colorId, Color.Lerp(baseColors[i], warningColor, amount));
            if (hasEmission[i])
                block.SetColor(emissionId, Color.Lerp(baseEmission[i], warningColor * warningEmissionIntensity, amount));
            r.SetPropertyBlock(block);
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (State != TileState.Idle && State != TileState.Collapsed)
        {
            transform.position = homePosition;
            SetTint(0f);
            State = TileState.Idle;
        }
    }
}
