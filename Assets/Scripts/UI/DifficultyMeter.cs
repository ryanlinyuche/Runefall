using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DifficultyMeter : MonoBehaviour
{
    [SerializeField] private RectTransform needle;

    [Header("Value")]
    [Range(1f, 10f)]
    [SerializeField] private float difficulty = 1f;
    [SerializeField] private float minDifficulty = 1f;
    [SerializeField] private float maxDifficulty = 10f;

    [Header("Needle angles (Z rotation, degrees)")]
    [Tooltip("Needle rotation when pointing at the minimum value (the '1').")]
    [SerializeField] private float minAngle = 111f;
    [Tooltip("Needle rotation when pointing at the maximum value (the '10').")]
    [SerializeField] private float maxAngle = -111f;
    [Tooltip("How fast the needle swings to a new value, in degrees per second. 0 = instant.")]
    [SerializeField] private float needleSpeed = 180f;

    [Header("Overload (goes to 11)")]
    [Tooltip("The flaming 11 badge. Loaded from Resources/UI/DifficultyEleven if empty.")]
    [SerializeField] private Sprite elevenSprite;
    [Tooltip("How big the meter gets in the middle of the screen.")]
    [SerializeField] private float centreScale = 2.4f;
    [Tooltip("Where it sits, from the screen centre (reference pixels, 1920x1080).")]
    [SerializeField] private Vector2 centreOffset = new Vector2(0f, 60f);
    [Tooltip("Badge size on the dial, in the meter's own units (the meter is 400 x 200).")]
    [SerializeField] private float badgeSize = 125f;
    [Tooltip("Badge position on the dial, relative to the needle's pivot.")]
    [SerializeField] private Vector2 badgeOffset = new Vector2(0f, 38f);

    private float currentAngle;
    private bool overloading, atEleven;

    public float Difficulty => difficulty;
    public bool AtEleven => atEleven;
    private float ElevenAngle => maxAngle + (maxAngle - minAngle) / (maxDifficulty - minDifficulty);

    private void Awake()
    {
        currentAngle = AngleFor(difficulty);
        ApplyAngle();
    }

    public void SetDifficulty(float value)
    {
        difficulty = Mathf.Clamp(value, minDifficulty, maxDifficulty);
    }

    private void Update()
    {
        if (overloading || atEleven) return;
        float target = atEleven ? ElevenAngle : AngleFor(difficulty);
        currentAngle = needleSpeed > 0f
            ? Mathf.MoveTowards(currentAngle, target, needleSpeed * Time.unscaledDeltaTime)
            : target;
        ApplyAngle();
    }

    private float AngleFor(float value)
    {
        float t = Mathf.InverseLerp(minDifficulty, maxDifficulty, value);
        return Mathf.Lerp(minAngle, maxAngle, t);
    }

    private void ApplyAngle()
    {
        if (needle != null)
            needle.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
    }

    private void OnValidate()
    {
        difficulty = Mathf.Clamp(difficulty, minDifficulty, maxDifficulty);
        if (!Application.isPlaying)
        {
            currentAngle = AngleFor(difficulty);
            ApplyAngle();
        }
    }

    public IEnumerator Overload()
    {
        if (overloading || atEleven) yield break;
        overloading = true;
        var rt = (RectTransform)transform;
        var canvasRt = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        if (elevenSprite == null) elevenSprite = Resources.Load<Sprite>("UI/DifficultyEleven");

        Vector2 homeAnchorMin = rt.anchorMin, homeAnchorMax = rt.anchorMax, homePivot = rt.pivot, homePos = rt.anchoredPosition;
        Vector3 homeScale = rt.localScale;
        Vector3 homeWorld = rt.TransformPoint(rt.rect.center);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.position = homeWorld;
        Vector3 startLocal = rt.localPosition;
        Vector3 centreLocal = new Vector3(centreOffset.x, centreOffset.y, 0f);
        transform.SetAsLastSibling();

        yield return Tween(0.6f, k =>
        {
            float e = EaseOutBack(k);
            rt.localPosition = Vector3.LerpUnclamped(startLocal, centreLocal, e);
            rt.localScale = homeScale * Mathf.LerpUnclamped(1f, centreScale, e);
        });
        yield return Wait(0.2f);

        float from = currentAngle;
        yield return Tween(0.85f, k => SetNeedle(Mathf.Lerp(from, maxAngle, k * k * k)));
        Sfx.Play("dial_clang", 0.9f, 0.7f, 0f);
        yield return Tween(0.25f, k => SetNeedle(maxAngle + Mathf.Sin(k * Mathf.PI * 3f) * 7f * (1f - k)));

        yield return Tween(1.7f, k =>
        {
            float push = Mathf.Lerp(0f, 5f, k * k);
            float shudder = (Mathf.PerlinNoise(Time.unscaledTime * 40f, 0f) - 0.5f) * Mathf.Lerp(3f, 10f, k);
            SetNeedle(maxAngle - push + shudder);
            Vector2 shake = Random.insideUnitCircle * Mathf.Lerp(1f, 9f, k);
            rt.localPosition = centreLocal + (Vector3)shake;
        });
        rt.localPosition = centreLocal;

        Image badge = CreateBadge();
        BurstSparks(canvasRt, 34);
        Sfx.Play("slam", 1f, 0.75f, 0f);
        Sfx.Play("slam_hit", 1f, 0.6f, 0f);
        Sfx.Play("dial_crack", 0.9f, 0.8f, 0f);
        StartCoroutine(DemonSlam());
        float eleven = ElevenAngle;
        Coroutine needleSpring = StartCoroutine(Tween(0.9f, k =>
        {
            float wobble = Mathf.Exp(-6f * k) * Mathf.Cos(k * 26f) * 18f;
            SetNeedle(eleven - wobble);
        }));
        if (badge != null)
        {
            var b = badge.rectTransform;
            yield return Tween(0.45f, k =>
            {
                b.localScale = Vector3.one * EaseOutBack(k) * 1.5f;
                b.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-25f, 0f, EaseOutBack(k)));
                badge.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 4f));
            });
            yield return Tween(0.25f, k => b.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k));
        }
        yield return needleSpring;
        atEleven = true;
        yield return Wait(0.35f);

        const float hang = -180f;
        float limpFrom = currentAngle;
        yield return Tween(1.1f, k =>
        {
            float sway = Mathf.Exp(-3.5f * k) * Mathf.Cos(k * 15f);
            SetNeedle(hang + (limpFrom - hang) * sway);
        });
        yield return Wait(0.25f);

        Image dial = GetComponent<Image>();
        Image needleImage = needle != null ? needle.GetComponent<Image>() : null;
        Vector3 needleFrom = needle != null ? needle.localPosition : Vector3.zero;
        RectTransform badgeRt = badge != null ? badge.rectTransform : null;
        Vector2 badgeFromPos = badgeRt != null ? badgeRt.anchoredPosition : Vector2.zero;
        yield return Tween(0.5f, k =>
        {
            float a = 1f - k;
            if (dial != null) dial.color = new Color(dial.color.r, dial.color.g, dial.color.b, a);
            if (needleImage != null)
            {
                needleImage.color = new Color(needleImage.color.r, needleImage.color.g, needleImage.color.b, a);
                needle.localPosition = needleFrom + Vector3.down * 40f * k * k;
            }
            if (badgeRt != null)
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                badgeRt.sizeDelta = Vector2.one * badgeSize * Mathf.Lerp(1f, 1.5f, e);
                badgeRt.anchoredPosition = Vector2.Lerp(badgeFromPos, Vector2.zero, e);
            }
        });
        if (dial != null) dial.enabled = false;
        if (needle != null) needle.gameObject.SetActive(false);
        yield return Wait(0.5f);

        StartCoroutine(GoHome(rt, startLocal, centreLocal, homeScale, homeAnchorMin, homeAnchorMax, homePivot, homePos));
    }

    private IEnumerator DemonSlam()
    {
        yield return Wait(0.4f);
        Sfx.Play("slam", 1f, 0.5f, 0f);
        Sfx.Play("slam_hit", 0.9f, 0.45f, 0f);
    }

    private IEnumerator GoHome(RectTransform rt, Vector3 startLocal, Vector3 centreLocal, Vector3 homeScale,
                               Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos)
    {
        yield return Tween(0.55f, k =>
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            rt.localPosition = Vector3.Lerp(centreLocal, startLocal, e);
            rt.localScale = homeScale * Mathf.Lerp(centreScale, 1f, e);
        });
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.localScale = homeScale;
        overloading = false;
    }

    private void SetNeedle(float angle)
    {
        currentAngle = angle;
        ApplyAngle();
    }

    private Image CreateBadge()
    {
        if (elevenSprite == null || needle == null) return null;
        var go = new GameObject("Eleven Badge");
        go.transform.SetParent(needle.parent, false);
        go.transform.SetSiblingIndex(needle.GetSiblingIndex());
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(badgeSize, badgeSize);
        rt.anchoredPosition = (Vector2)needle.parent.InverseTransformPoint(needle.position) - ((RectTransform)needle.parent).rect.center + badgeOffset;
        rt.localScale = Vector3.zero;
        var img = go.AddComponent<Image>();
        img.sprite = elevenSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        go.AddComponent<BadgeFlicker>();
        return img;
    }

    private void BurstSparks(RectTransform canvasRt, int count)
    {
        if (needle == null) return;
        Vector3 tip = needle.TransformPoint(new Vector3(0f, needle.rect.height * (1f - needle.pivot.y) * 0.55f, 0f));
        Color[] palette = { new Color(1f, 0.92f, 0.3f), new Color(1f, 0.55f, 0.1f), new Color(0.95f, 0.15f, 0.1f), Color.white };
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Spark");
            go.transform.SetParent(canvasRt, false);
            var rt = go.AddComponent<RectTransform>();
            float size = Random.Range(8f, 18f);
            rt.sizeDelta = new Vector2(size, size);
            rt.position = tip;
            var img = go.AddComponent<Image>();
            img.color = palette[Random.Range(0, palette.Length)];
            img.raycastTarget = false;
            var s = go.AddComponent<UISpark>();
            s.velocity = Random.insideUnitCircle.normalized * Random.Range(250f, 900f) + Vector2.up * 250f;
            s.life = Random.Range(0.5f, 1f);
        }
    }

    private static IEnumerator Tween(float duration, System.Action<float> step)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            step(t / duration);
            yield return null;
        }
        step(1f);
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static float EaseOutBack(float k)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}

public class UISpark : MonoBehaviour
{
    public Vector2 velocity;
    public float life = 0.8f;
    private float age;
    private Image img;
    private Color start;

    private void Awake() { img = GetComponent<Image>(); }
    private void Start() { start = img.color; }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        if (age >= life) { Destroy(gameObject); return; }
        velocity += Vector2.down * 1400f * dt;
        transform.position += (Vector3)(velocity * dt);
        float k = age / life;
        img.color = new Color(start.r, start.g, start.b, 1f - k * k);
        transform.localScale = Vector3.one * (1f - k * 0.5f);
    }
}

public class BadgeFlicker : MonoBehaviour
{
    private Image img;
    private float born;

    private void Awake() { img = GetComponent<Image>(); born = Time.unscaledTime; }

    private void LateUpdate()
    {
        float t = Time.unscaledTime - born;
        if (t < 0.8f) return;
        float pulse = 1f + 0.04f * Mathf.Sin(t * 7f) + (Mathf.PerlinNoise(t * 9f, 3f) > 0.8f ? 0.03f : 0f);
        transform.localScale = Vector3.one * pulse;
        float heat = 0.85f + 0.15f * Mathf.PerlinNoise(t * 12f, 0f);
        img.color = new Color(heat, heat, heat, 1f);
    }
}
