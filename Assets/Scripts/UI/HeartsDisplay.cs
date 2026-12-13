using UnityEngine;
using UnityEngine.UI;

public class HeartsDisplay : MonoBehaviour
{
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] private PlayerHealth health;
    [SerializeField] private Sprite fullHeart;
    [SerializeField] private Sprite lostHeart;
    [Tooltip("Heart size in canvas pixels (1920x1080 reference). Renamed so the old, bigger size no longer applies.")]
    [SerializeField] private Vector2 heartPixelSize = new Vector2(40f, 37f);
    [SerializeField] private float heartGap = 5f;

    [Header("Hit feedback")]
    [Tooltip("A heart that just changed pops bigger then shrinks back.")]
    [SerializeField] private float popScale = 1.4f;
    [SerializeField] private float popTime = 0.25f;

    private Image[] hearts = new Image[0];
    private Image[] fills = new Image[0];
    private int shown = -1;
    private int popIndex = -1;
    private float popStart;

    private void Awake()
    {
        if (health == null) health = FindAnyObjectByType<PlayerHealth>();
        CollectHearts();
    }

    private void OnEnable()
    {
        if (health != null) health.Changed += OnChanged;
    }

    private void OnDisable()
    {
        if (health != null) health.Changed -= OnChanged;
    }

    private void Start()
    {
        if (health != null) OnChanged(health.Health, health.MaxHealth);
    }

    private void CollectHearts()
    {
        var list = new System.Collections.Generic.List<Image>();
        foreach (Transform child in transform)
        {
            Image img = child.GetComponent<Image>();
            if (img != null) list.Add(img);
        }
        hearts = list.ToArray();
        fills = new Image[hearts.Length];
        for (int i = 0; i < hearts.Length; i++)
        {
            Transform f = hearts[i].transform.Find("Fill");
            Image fill = f != null ? f.GetComponent<Image>() : null;
            if (fill == null)
            {
                var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(hearts[i].transform, false);
                fill = go.GetComponent<Image>();
            }
            RectTransform rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            fill.sprite = fullHeart;
            fill.preserveAspect = true;
            fill.raycastTarget = false;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fills[i] = fill;
        }
    }

    private void OnChanged(int current, int max)
    {
        int containers = (max + 1) / 2;
        if (hearts.Length < containers && hearts.Length > 0)
        {
            for (int i = hearts.Length; i < containers; i++)
            {
                Image copy = Instantiate(hearts[0], transform);
                copy.name = $"Heart {i + 1}";
            }
            CollectHearts();
        }

        for (int i = 0; i < hearts.Length; i++)
        {
            Image img = hearts[i];
            bool used = i < containers;
            img.gameObject.SetActive(used);
            if (!used) continue;

            img.sprite = lostHeart;
            img.preserveAspect = true;
            fills[i].fillAmount = Mathf.Clamp(current - i * 2, 0, 2) * 0.5f;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = heartPixelSize;
            rt.localScale = Vector3.one;
            rt.anchoredPosition = new Vector2(heartPixelSize.x * 0.5f + i * (heartPixelSize.x + heartGap), -heartPixelSize.y * 0.5f);
        }

        if (shown >= 0 && current != shown)
        {
            popIndex = Mathf.Clamp((current < shown ? current : current - 1) / 2, 0, hearts.Length - 1);
            popStart = Time.unscaledTime;
        }
        shown = current;
    }

    private void Update()
    {
        if (popIndex < 0 || popIndex >= hearts.Length) return;
        float t = (Time.unscaledTime - popStart) / popTime;
        float s = t >= 1f ? 1f : Mathf.Lerp(popScale, 1f, t * t);
        hearts[popIndex].rectTransform.localScale = Vector3.one * s;
        if (t >= 1f) popIndex = -1;
    }
}
