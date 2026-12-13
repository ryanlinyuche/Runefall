using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameFlow : MonoBehaviour
{
    public const string Title = "RUNEFALL";

    private static GameFlow instance;
    private static bool skipMenu;
    private static bool tutorialSeen;

    public static bool ReadyForEnemies => instance == null || instance.enemiesReleased;
    public static bool BlocksCursor => instance != null && instance.overlayOpen;
    public static bool HandlesEnd => instance != null;
    public static bool TutorialSeen { get => tutorialSeen; set => tutorialSeen = value; }
    public static int Kills { get; private set; }

    public static void CountKill() => Kills++;
    public static void ReleaseEnemies() { if (instance != null) instance.enemiesReleased = true; }

    private bool overlayOpen, enemiesReleased, ended;
    private float playStart;
    private PlayerHealth health;
    private RectTransform screen;
    private GameObject howToPanel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; skipMenu = false; tutorialSeen = false; Kills = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Create();
        Create();
    }

    private static void Create()
    {
        if (instance != null || FindAnyObjectByType<FirstPersonController>() == null) return;
        new GameObject("Game Flow").AddComponent<GameFlow>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Kills = 0;
        health = FindAnyObjectByType<PlayerHealth>();
        if (health != null)
        {
            health.RespawnOnDeath = false;
            health.Died += OnDied;
        }
        RuneStoneProgress.Instance.Won += OnWon;
    }

    private void Start()
    {
        if (skipMenu) BeginPlay();
        else ShowMenu();
        skipMenu = false;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void ShowMenu()
    {
        overlayOpen = true;
        Time.timeScale = 0f;
        PixelUI.FreeCursor();
        PixelUI.EnsureEventSystem();

        screen = PixelUI.Canvas("Start Menu", 200, transform);
        var bg = PixelUI.Image("Background", screen, PixelSprites.Get("menu_bg"), Color.white);
        PixelUI.Stretch(bg.rectTransform);
        var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 320f / 180f;
        if (bg.sprite == null) bg.color = new Color(0.1f, 0.07f, 0.18f);

        var logo = PixelUI.Art("Logo", screen, "logo_title", 6f, new Vector2(0.5f, 1f), new Vector2(0f, -110f));
        logo.gameObject.AddComponent<Bob>().Setup(8f, 1.3f);
        var tagline = PixelUI.Text("Tagline", screen, "Survive the waves. Light the three rune beacons.", 30,
                                   new Color(1f, 0.92f, 0.75f), TextAnchor.MiddleCenter);
        PixelUI.Place(tagline.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(1200f, 44f));

        var col = PixelUI.Rect("Buttons", screen, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(440f, 360f));
        var play = PixelUI.Button(col, "PLAY", new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(420f, 100f), () => { Sfx.Play("ui_confirm"); BeginPlay(); });
        PixelUI.Button(col, "HOW TO PLAY", new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(420f, 88f), () => howToPanel.SetActive(!howToPanel.activeSelf));
#if !UNITY_WEBGL
        PixelUI.Button(col, "QUIT", new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(420f, 88f), Quit);
#endif
        play.Select();

        howToPanel = BuildHowTo(screen).gameObject;
        howToPanel.SetActive(false);

        var credits = PixelUI.Text("Credits", screen, "Sound effects: Kenney.nl and artisticdude (CC0)", 18, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter);
        PixelUI.Place(credits.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1000f, 30f));
    }

    private RectTransform BuildHowTo(Transform parent)
    {
        var win = PixelUI.Frame("How To Play", parent, "ui_window", 5, 4f, new Color(0.1f, 0.09f, 0.15f, 0.95f));
        PixelUI.Place(win.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(620f, -70f), new Vector2(600f, 620f));
        var heading = PixelUI.Text("Heading", win.transform, "HOW TO PLAY", 34, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter);
        PixelUI.Place(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(500f, 50f));
        string[,] rows =
        {
            { "W A S D", "Move" }, { "SPACE", "Jump" }, { "MOUSE", "Look around" },
            { "LMB", "Chop / swing / laser" }, { "RMB", "Staff jab / sword guard" }, { "1 2 3 / Q", "Switch weapon" },
            { "E", "Hands: Hollow Purple / Staff: heal / Sword: dash" }, { "F", "Hex shield (staff)" }, { "I", "Bestiary" },
        };
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = 185f - i * 46f;
            var key = PixelUI.Key(win.transform, rows[i, 0], 40f);
            key.anchorMin = key.anchorMax = new Vector2(0.5f, 0.5f);
            key.pivot = new Vector2(1f, 0.5f);
            key.anchoredPosition = new Vector2(-70f, y);
            var t = PixelUI.Text("Action", win.transform, rows[i, 1], 20, PixelText.Cream, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(-50f, y);
            t.rectTransform.sizeDelta = new Vector2(330f, 40f);
        }
        var goal = PixelUI.Text("Goal", win.transform, "Knock enemies off the edge or beat them down. Clear every rune stone's waves to light it.",
                                20, new Color(1f, 0.92f, 0.75f), TextAnchor.MiddleCenter);
        PixelUI.Place(goal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -248f), new Vector2(520f, 72f));
        return win.rectTransform;
    }

    private void BeginPlay()
    {
        if (screen != null) Destroy(screen.gameObject);
        screen = null;
        overlayOpen = false;
        Time.timeScale = 1f;
        PixelUI.LockCursor();
        playStart = Time.time;
        var guide = gameObject.AddComponent<TutorialGuide>();
        guide.PlayIntro = !tutorialSeen;
        if (tutorialSeen) ReleaseEnemies();
    }

    private void OnDied()
    {
        if (ended) return;
        ended = true;
        StartCoroutine(EndRoutine(false));
    }

    private void OnWon()
    {
        if (ended) return;
        ended = true;
        StartCoroutine(EndRoutine(true));
    }

    private IEnumerator EndRoutine(bool won)
    {
        float runTime = Time.time - playStart;
        Time.timeScale = won ? 0.6f : 0.25f;
        yield return new WaitForSecondsRealtime(won ? 0.8f : 1.4f);
        Time.timeScale = 0f;
        overlayOpen = true;
        PixelUI.FreeCursor();
        PixelUI.EnsureEventSystem();
        BuildEndScreen(won, runTime);
    }

    private void BuildEndScreen(bool won, float runTime)
    {
        screen = PixelUI.Canvas(won ? "Victory" : "Game Over", 220, transform);
        var tint = PixelUI.Image("Tint", screen, null, Color.clear);
        PixelUI.Stretch(tint.rectTransform);
        tint.raycastTarget = true;
        Color tintColor = won ? new Color(0.16f, 0.1f, 0.02f, 0.78f) : new Color(0.16f, 0.01f, 0.03f, 0.82f);

        var icon = PixelUI.Art("Icon", screen, won ? "icon_trophy" : "icon_skull", 6f, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f));
        icon.gameObject.AddComponent<Bob>().Setup(10f, 1.6f);
        var logo = PixelUI.Art("Logo", screen, won ? "logo_victory" : "logo_gameover", 6f, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f));
        var sub = PixelUI.Text("Subtitle", screen, won ? "All three beacons burn. The arena is yours!" : "Your hearts ran out...", 32,
                               new Color(1f, 0.92f, 0.78f), TextAnchor.MiddleCenter);
        PixelUI.Place(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1000f, 50f));

        var stats = PixelUI.Frame("Stats", screen, "ui_window", 5, 4f, new Color(0.1f, 0.09f, 0.15f, 0.95f));
        PixelUI.Place(stats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(620f, 210f));
        int mins = Mathf.FloorToInt(runTime / 60f), secs = Mathf.FloorToInt(runTime % 60f);
        var progress = RuneStoneProgress.Instance;
        string third = won && health != null
            ? $"Hearts left\t{health.Health / 2f:0.#} / {health.MaxHealth / 2}"
            : $"Beacons lit\t{progress.LitCount} / {progress.TotalStones}";
        string[] lines = { $"Time\t{mins}:{secs:00}", $"Enemies defeated\t{Kills}", third };
        for (int i = 0; i < lines.Length; i++)
        {
            string[] parts = lines[i].Split('\t');
            var l = PixelUI.Text("Label", stats.transform, parts[0], 26, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleLeft);
            PixelUI.Place(l.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-50f, 52f - i * 52f), new Vector2(420f, 44f));
            var v = PixelUI.Text("Value", stats.transform, parts[1], 28, Color.white, TextAnchor.MiddleRight);
            PixelUI.Place(v.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(50f, 52f - i * 52f), new Vector2(420f, 44f));
        }

        var again = PixelUI.Button(screen, won ? "PLAY AGAIN" : "RETRY", new Vector2(0.5f, 0.5f), new Vector2(-230f, -320f), new Vector2(420f, 96f),
                                   () => Reload(true));
        PixelUI.Button(screen, "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(230f, -320f), new Vector2(420f, 96f), () => Reload(false));
        again.Select();

        if (won) StartCoroutine(Confetti(screen));
        Sfx.Play(won ? "purple_fire" : "enemy_die", won ? 0.6f : 1f, won ? 1.4f : 0.6f, 0f);
        StartCoroutine(FadeIn(tint, tintColor, new Graphic[] { icon, logo, sub.GetComponent<RawImage>(), stats }));
    }

    private IEnumerator FadeIn(Image tint, Color tintColor, Graphic[] parts)
    {
        var groups = new CanvasGroup[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            groups[i] = parts[i].gameObject.AddComponent<CanvasGroup>();
            groups[i].alpha = 0f;
        }
        for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime)
        {
            tint.color = new Color(tintColor.r, tintColor.g, tintColor.b, tintColor.a * Mathf.Clamp01(t / 0.6f));
            for (int i = 0; i < groups.Length; i++)
            {
                float k = Mathf.Clamp01((t - 0.2f - i * 0.18f) / 0.35f);
                groups[i].alpha = k;
                parts[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, 1f - (1f - k) * (1f - k));
            }
            yield return null;
        }
        tint.color = tintColor;
        foreach (var g in groups) g.alpha = 1f;
        foreach (var p in parts) p.rectTransform.localScale = Vector3.one;
    }

    private IEnumerator Confetti(RectTransform parent)
    {
        Color[] colors = { new Color(1f, 0.8f, 0.3f), new Color(0.5f, 0.85f, 1f), new Color(0.75f, 0.45f, 1f), new Color(1f, 0.45f, 0.4f), new Color(0.5f, 1f, 0.6f) };
        var bits = new RectTransform[70];
        var vel = new Vector2[bits.Length];
        var spin = new float[bits.Length];
        for (int i = 0; i < bits.Length; i++)
        {
            var img = PixelUI.Image("Confetti", parent, HudIcons.Square(), colors[i % colors.Length]);
            bits[i] = img.rectTransform;
            PixelUI.Place(bits[i], new Vector2(0.5f, 1f), new Vector2(Random.Range(-960f, 960f), Random.Range(0f, 600f)), new Vector2(12f, 12f) * Random.Range(1, 3));
            vel[i] = new Vector2(Random.Range(-40f, 40f), -Random.Range(120f, 260f));
            spin[i] = Random.Range(-200f, 200f);
        }
        while (parent != null)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < bits.Length; i++)
            {
                Vector2 p = bits[i].anchoredPosition + vel[i] * dt;
                p.x += Mathf.Sin(Time.unscaledTime * 2f + i) * 30f * dt;
                if (p.y < -1140f) p = new Vector2(Random.Range(-960f, 960f), 40f);
                bits[i].anchoredPosition = p;
                bits[i].localEulerAngles = new Vector3(0f, 0f, Mathf.Round(Time.unscaledTime * spin[i] / 45f) * 45f);
            }
            yield return null;
        }
    }

    private void Reload(bool straightIn)
    {
        skipMenu = straightIn;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

public class Bob : MonoBehaviour
{
    private float amount = 8f, speed = 1.5f;
    private Vector2 home;
    private RectTransform rt;

    public void Setup(float amplitude, float frequency) { amount = amplitude; speed = frequency; }

    private void Start() { rt = (RectTransform)transform; home = rt.anchoredPosition; }

    private void Update()
    {
        if (rt == null) return;
        float y = Mathf.Round(Mathf.Sin(Time.unscaledTime * speed * Mathf.PI) * amount / 4f) * 4f;
        rt.anchoredPosition = home + new Vector2(0f, y);
    }
}
