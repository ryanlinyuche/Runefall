using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class RuneStoneProgress : MonoBehaviour
{
    [Tooltip("Stones that must be lit to win.")]
    [SerializeField] private int totalStones = 3;
    [SerializeField] private string winText = "All three beacons burn.\nYou win!";
    [SerializeField] private Color textColor = new Color(1f, 0.9f, 0.65f, 1f);

    private static RuneStoneProgress instance;
    public static RuneStoneProgress Instance
    {
        get
        {
            if (instance == null) instance = FindAnyObjectByType<RuneStoneProgress>();
            if (instance == null) instance = new GameObject("Rune Stone Progress").AddComponent<RuneStoneProgress>();
            return instance;
        }
    }

    public int LitCount { get; private set; }
    public int TotalStones => totalStones;
    public bool HasWon { get; private set; }

    public event System.Action Won;

    private PixelText banner, counter, win;
    private Coroutine bannerRoutine;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        BuildUI();
    }

    private readonly System.Collections.Generic.List<RuneStone> stones = new System.Collections.Generic.List<RuneStone>();

    public bool AnyStoneActive => stones.Exists(s => s != null && (s.Current == RuneStone.State.Waking || s.Current == RuneStone.State.Fighting));

    public void Register(RuneStone stone)
    {
        if (!stones.Contains(stone)) stones.Add(stone);
        stone.LitUp -= OnStoneLit;
        stone.LitUp += OnStoneLit;
        if (stone.IsLit) OnStoneLit(stone);
    }

    [Tooltip("Hearts given back each time a rune stone is lit (all its waves beaten).")]
    [SerializeField] private int heartsPerStone = 2;

    private void OnStoneLit(RuneStone stone)
    {
        LitCount++;
        var health = FindAnyObjectByType<PlayerHealth>();
        bool healed = health != null && health.Heal(heartsPerStone);
        if (healed) Sfx.Play("heart_pickup", 1f, 0.9f, 0f);
        counter.text = $"Beacons lit  {LitCount} / {totalStones}";
        counter.enabled = true;
        if (LitCount >= totalStones && !HasWon) StartCoroutine(Win());
        else
        {
            Banner($"{stone.DisplayName} is a beacon!\n{LitCount} / {totalStones} lit" + (healed ? $"   +{heartsPerStone} hearts" : ""), 3.5f);
            StartCoroutine(WakeNextStone());
        }
    }

    private IEnumerator WakeNextStone()
    {
        yield return new WaitForSeconds(4f);
        if (HasWon || AnyStoneActive) yield break;
        RuneStone next = null;
        foreach (RuneStone s in stones)
            if (s != null && s.Current == RuneStone.State.Dormant && (next == null || s.TotalEnemies < next.TotalEnemies))
                next = s;
        if (next != null) next.Awaken();
    }

    private IEnumerator Win()
    {
        HasWon = true;
        Banner("", 0f);
        yield return new WaitForSeconds(2f);
        if (GameFlow.HandlesEnd) { Won?.Invoke(); yield break; }
        win.text = winText;
        win.enabled = true;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            win.color = new Color(textColor.r, textColor.g, textColor.b, t / 1.5f);
            yield return null;
        }
        Won?.Invoke();
    }

    public void Banner(string text, float duration = 2.5f)
    {
        if (banner == null) return;
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(ShowBanner(text, duration));
        if (!counter.enabled) { counter.text = $"Beacons lit  {LitCount} / {totalStones}"; counter.enabled = true; }
    }

    private IEnumerator ShowBanner(string text, float duration)
    {
        banner.text = text;
        banner.enabled = !string.IsNullOrEmpty(text) && duration > 0f;
        if (!banner.enabled) yield break;
        const float fade = 0.35f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float a = Mathf.Min(1f, t / fade, (duration - t) / fade);
            banner.color = new Color(textColor.r, textColor.g, textColor.b, a);
            float s = 1f + 0.08f * Mathf.Clamp01(1f - t / fade);
            banner.transform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        banner.enabled = false;
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("Rune Stone HUD");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font font = null;
        banner = MakeText(canvas.transform, font, 56, new Vector2(0.5f, 0.78f), new Vector2(1400f, 180f));
        counter = MakeText(canvas.transform, font, 30, new Vector2(0.5f, 0.95f), new Vector2(600f, 60f));
        counter.color = textColor;
        win = MakeText(canvas.transform, font, 70, new Vector2(0.5f, 0.55f), new Vector2(1600f, 320f));
    }

    private PixelText MakeText(Transform parent, Font font, int size, Vector2 anchor, Vector2 box)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(RawImage), typeof(PixelText));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = box;
        var t = go.GetComponent<PixelText>();
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = textColor;
        t.enabled = false;
        return t;
    }
}
