using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class Bestiary : MonoBehaviour
{
    public static bool BlocksCursor => instance != null && (instance.open || Time.frameCount <= instance.closedFrame + 1);
    public static bool IsOpen => instance != null && instance.open;

    private const float S = 6f;
    private static readonly Color Ink = new Color32(14, 16, 56, 255);
    private static readonly Color InkFaded = new Color32(96, 104, 140, 255);
    private static readonly Color InkRed = new Color32(200, 20, 30, 255);

    private class Entry
    {
        public string name, subtitle, portrait, health, damage, found, tip;
        public int danger;
        public Color tab;
        public string[] does;
    }

    private static readonly Entry[] Entries =
    {
        new Entry {
            name = "Goblin", subtitle = "Sword-swinging grunt", portrait = "enemy_goblin", tab = new Color(0.45f, 0.68f, 0.28f),
            health = "3", damage = "Half a heart per slash", danger = 1, found = "Every rune stone",
            does = new[] {
                "Rushes straight at you, usually in a pack.",
                "Stops at arm's length and swings its sword.",
                "Can't fly or float: knocked off an edge, it falls to its death." },
            tip = "Chop or jab them off the edge of the platform. Keep moving so a pack can't surround you." },
        new Entry {
            name = "Rock Dude", subtitle = "Boulder thrower", portrait = "enemy_rockdude", tab = new Color(0.55f, 0.52f, 0.47f),
            health = "4", damage = "1 heart per boulder", danger = 2, found = "Every rune stone",
            does = new[] {
                "Keeps its distance: backs off when you come close, walks in when you're far.",
                "Lifts a boulder over its head and hurls it straight at you like a bullet.",
                "Won't walk off a ledge by itself, but can be shoved off one." },
            tip = "Strafe sideways the moment the boulder forms. The hex shield blocks boulders. Get close and push it off an edge." },
        new Entry {
            name = "Mage", subtitle = "Hooded laser caster", portrait = "enemy_mage", tab = new Color(0.55f, 0.45f, 0.36f),
            health = "3", damage = "1 heart (laser)", danger = 3, found = "Rune stones, from the Sentinel's second wave",
            does = new[] {
                "Floats over the ground and keeps its distance.",
                "Brings its hands together and sweeps a laser side to side across you.",
                "Blinks away (teleports) when you get too close." },
            tip = "Move against the sweep, or raise the hex shield to block the laser. It floats, but pushed past an edge it still drops." },
        new Entry {
            name = "Bomber", subtitle = "Runs. Explodes.", portrait = "enemy_bomber", tab = new Color(0.93f, 0.6f, 0.32f),
            health = "2", damage = "1 heart + a big shove", danger = 3, found = "Every rune stone",
            does = new[] {
                "Sprints at you with a lit bomb held over its head.",
                "Blows up the moment it touches you.",
                "The blast also hurts and throws back any enemies standing nearby." },
            tip = "Take it down before it reaches you: a dead bomber is a dud. The laser or Hollow Purple stop it at range." },
        new Entry {
            name = "Frost Elf", subtitle = "Boss - twin daggers", portrait = "enemy_elf", tab = new Color(0.45f, 0.72f, 0.95f),
            health = "24", damage = "1 heart per dagger", danger = 4, found = "The Gatekeeper's and the Wanderer's last waves",
            does = new[] {
                "Circles you at mid range holding a <color=#2a6fd0>frost</color> dagger and a <color=#b02030>crimson</color> one.",
                "Throws them spinning. They stick in the ground, then fly back to its hands, and can cut you on the way back.",
                "Once a minute it parries a hit by turning into snow, then re-forms somewhere else." },
            tip = "Dodge sideways and mind the daggers flying back behind you. Bait the snow parry with a cheap hit, then let loose." },
        new Entry {
            name = "Archmage", subtitle = "Boss - giant floating caster", portrait = "enemy_archmage", tab = new Color(0.55f, 0.25f, 0.8f),
            health = "30", damage = "1 heart per spell", danger = 5, found = "The Wanderer's last wave",
            does = new[] {
                "The colour gathering in its hands tells you the spell:",
                "<color=#c0392b>Red</color>: a big fireball that curves after you.",
                "<color=#2a6fd0>Blue</color>: a frost orb that slows you down.",
                "<color=#2e8b3a>Green</color>: heals itself and every enemy.",
                "<color=#8a8a8a>White</color>: arrows rain on a circle at your feet.",
                "At half health it hastens all its allies with a <color=#b8860b>gold</color> circle." },
            tip = "Shield the fireball and frost orb, and run out of the arrow circle. Only a hard hit (Hollow Purple!) breaks a spell." },
    };

    private static Bestiary instance;

    private bool open;
    private int closedFrame = -10, page;
    private float prevTimeScale = 1f, openAnim, turnAnim;
    private CursorLockMode prevLock;
    private bool prevVisible;

    private GameObject root;
    private RectTransform book;
    private Image dim;
    private CanvasGroup content;
    private Image portrait;
    private PixelText nameText, subtitleText, healthText, damageText, foundText, doesText, tipText, pageText;
    private readonly List<Image> dangerPips = new List<Image>();
    private readonly List<RectTransform> tabs = new List<RectTransform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("Bestiary");
        DontDestroyOnLoad(go);
        go.AddComponent<Bestiary>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        if (open) Time.timeScale = prevTimeScale;
        instance = null;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool toggle = (kb != null && kb.iKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);

        if (!open)
        {
            if (toggle && !GameFlow.BlocksCursor && FindAnyObjectByType<FirstPersonController>() != null) Open();
            return;
        }

        bool close = toggle || (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
        if (close) { Close(); return; }
        bool prev = (kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame))
                 || (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame));
        bool next = (kb != null && (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
                 || (pad != null && (pad.rightShoulder.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame));
        if (prev) Turn(-1);
        if (next) Turn(1);

        float dt = Time.unscaledDeltaTime;
        openAnim = Mathf.MoveTowards(openAnim, 1f, dt * 6f);
        turnAnim = Mathf.MoveTowards(turnAnim, 1f, dt * 7f);
        float e = 1f - (1f - openAnim) * (1f - openAnim);
        book.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
        book.anchoredPosition = new Vector2(0f, Mathf.Lerp(-60f, 0f, e));
        dim.color = new Color(0.02f, 0.01f, 0.04f, 0.65f * e);
        content.alpha = turnAnim;
        for (int i = 0; i < tabs.Count; i++)
        {
            float want = i == page ? 14f * S : 9f * S;
            Vector2 p = tabs[i].anchoredPosition;
            tabs[i].anchoredPosition = new Vector2(Mathf.Lerp(p.x, 256f * S - 16f * S + want, dt * 14f), p.y);
        }
    }

    private void Open()
    {
        if (root == null) Build();
        open = true;
        root.SetActive(true);
        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();
        openAnim = 0f;
        ShowPage(page, false);
        Sfx.Play("book_open");
    }

    private void Close()
    {
        open = false;
        closedFrame = Time.frameCount;
        root.SetActive(false);
        Time.timeScale = prevTimeScale <= 0f ? 1f : prevTimeScale;
        Cursor.lockState = prevLock == CursorLockMode.None ? CursorLockMode.Locked : prevLock;
        Cursor.visible = prevLock == CursorLockMode.None ? false : prevVisible;
        Sfx.Play("book_close");
    }

    private void Turn(int dir)
    {
        int to = Mathf.Clamp(page + dir, 0, Entries.Length - 1);
        if (to != page) ShowPage(to, true);
    }

    private void ShowPage(int index, bool sound)
    {
        page = index;
        Entry e = Entries[index];
        portrait.sprite = PixelSprites.Get(e.portrait);
        portrait.enabled = portrait.sprite != null;
        nameText.text = e.name.ToUpperInvariant();
        subtitleText.text = e.subtitle;
        healthText.text = e.health + (e.health == "1" ? " hit point" : " hit points");
        damageText.text = e.damage;
        foundText.text = e.found;
        for (int i = 0; i < dangerPips.Count; i++)
            dangerPips[i].color = i < e.danger ? new Color(0.75f, 0.16f, 0.14f) : new Color(0.78f, 0.72f, 0.6f);
        doesText.text = "- " + string.Join("\n- ", e.does);
        tipText.text = e.tip;
        pageText.text = (index + 1) + " / " + Entries.Length;
        turnAnim = 0f;
        if (sound) Sfx.Play("book_flip");
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(es);
    }

    private void Build()
    {
        root = new GameObject("Bestiary Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        dim = NewImage("Dim", root.transform, Color.clear, null);
        var drt = dim.rectTransform; drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;
        dim.raycastTarget = true;

        book = new GameObject("Notebook", typeof(RectTransform)).GetComponent<RectTransform>();
        book.SetParent(root.transform, false);
        book.anchorMin = book.anchorMax = book.pivot = new Vector2(0.5f, 0.5f);
        book.sizeDelta = new Vector2(256f * S, 160f * S);

        for (int i = 0; i < Entries.Length; i++)
        {
            int index = i;
            var tab = new GameObject("Tab " + Entries[i].name, typeof(RectTransform)).GetComponent<RectTransform>();
            tab.SetParent(book, false);
            tab.anchorMin = tab.anchorMax = tab.pivot = new Vector2(0f, 1f);
            tab.sizeDelta = new Vector2(16f * S, 20f * S);
            tab.anchoredPosition = new Vector2(256f * S - 16f * S + 9f * S, -(14f + i * 22f) * S);
            var edge = NewImage("Edge", tab, new Color(0.09f, 0.08f, 0.12f), HudIcons.Square());
            Fill(edge.rectTransform, 0f);
            edge.raycastTarget = true;
            var face = NewImage("Face", tab, Entries[i].tab, HudIcons.Square());
            Fill(face.rectTransform, S);
            var hi = NewImage("Shine", tab, new Color(1f, 1f, 1f, 0.3f), HudIcons.Square());
            Pos(hi.rectTransform, 1, 1, 14, 1, tab);
            var mini = NewImage("Portrait", tab, Color.white, PixelSprites.Get(Entries[i].portrait));
            mini.preserveAspect = true;
            Pos(mini.rectTransform, 3, 2, 12, 16, tab);
            var btn = tab.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            btn.onClick.AddListener(() => { if (index != page) ShowPage(index, true); });
            tabs.Add(tab);
        }

        var pages = NewImage("Pages", book, Color.white, PixelSprites.Get("notebook"));
        Fill(pages.rectTransform, 0f);
        if (pages.sprite == null) pages.color = new Color(0.95f, 0.91f, 0.8f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
        contentGo.transform.SetParent(book, false);
        Fill((RectTransform)contentGo.transform, 0f);
        content = contentGo.GetComponent<CanvasGroup>();
        Transform c = contentGo.transform;

        Label(c, "FIELD NOTES", 28, 12, 90, 8, 20, InkFaded, TextAnchor.MiddleLeft, FontStyle.Bold);
        var photo = NewImage("Photo", c, Color.white, PixelSprites.Get("photo_frame"));
        Pos(photo.rectTransform, 41, 21, 56, 56, c);
        portrait = NewImage("Portrait", c, Color.white, null);
        Pos(portrait.rectTransform, 44, 24, 48, 48, c);
        nameText = Label(c, "", 26, 80, 94, 12, 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        subtitleText = Label(c, "", 26, 91, 94, 8, 24, InkFaded, TextAnchor.MiddleCenter, FontStyle.Italic);
        Label(c, "HEALTH", 28, 103, 30, 7, 20, InkRed, TextAnchor.LowerLeft, FontStyle.Bold);
        healthText = Label(c, "", 60, 103, 58, 7, 24, Ink, TextAnchor.LowerLeft, FontStyle.Normal);
        Label(c, "DAMAGE", 28, 111, 30, 7, 20, InkRed, TextAnchor.LowerLeft, FontStyle.Bold);
        damageText = Label(c, "", 60, 111, 58, 7, 24, Ink, TextAnchor.LowerLeft, FontStyle.Normal);
        Label(c, "DANGER", 28, 119, 30, 7, 20, InkRed, TextAnchor.LowerLeft, FontStyle.Bold);
        for (int i = 0; i < 5; i++)
        {
            var pip = NewImage("Danger " + (i + 1), c, Color.white, HudIcons.Square());
            Pos(pip.rectTransform, 61 + i * 7, 121, 5, 5, c);
            dangerPips.Add(pip);
        }
        Label(c, "FOUND", 28, 127, 30, 7, 20, InkRed, TextAnchor.LowerLeft, FontStyle.Bold);
        foundText = Label(c, "", 60, 127, 58, 16, 21, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        foundText.rectTransform.anchoredPosition += new Vector2(0f, -1.2f * S);

        Label(c, "WHAT IT DOES", 147, 12, 76, 10, 28, InkRed, TextAnchor.MiddleLeft, FontStyle.Bold);
        doesText = Label(c, "", 147, 24, 77, 80, 30, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
        BestFit(doesText, 20, 30);
        Label(c, "HOW TO BEAT IT", 147, 106, 76, 10, 28, InkRed, TextAnchor.MiddleLeft, FontStyle.Bold);
        tipText = Label(c, "", 147, 117, 77, 22, 30, Ink, TextAnchor.UpperLeft, FontStyle.Italic);
        BestFit(tipText, 20, 30);
        pageText = Label(c, "", 160, 141, 50, 8, 22, InkFaded, TextAnchor.MiddleCenter, FontStyle.Bold);

        ArrowButton(book, 14, 139, true, () => Turn(-1));
        ArrowButton(book, 212, 139, false, () => Turn(1));

        var hint = NewText("Hint", root.transform, 22, TextAnchor.MiddleCenter, Color.white);
        var hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0f);
        hrt.anchoredPosition = new Vector2(0f, 14f);
        hrt.sizeDelta = new Vector2(1200f, 30f);
        hrt.sizeDelta = new Vector2(1400f, 30f);
        hint.text = "[A] / [D]  TURN PAGE      CLICK A TAB TO JUMP      [I] / [ESC]  CLOSE";
        hint.outline = true;

        root.SetActive(false);
    }

    private void ArrowButton(Transform parent, float x, float y, bool flip, UnityEngine.Events.UnityAction onClick)
    {
        var img = NewImage(flip ? "Prev" : "Next", parent, Color.white, PixelSprites.Get("ui_arrow"));
        Pos(img.rectTransform, x, y, 10, 10, parent);
        if (flip) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        img.raycastTarget = true;
        var btn = img.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.75f, 0.6f);
        colors.pressedColor = new Color(0.8f, 0.5f, 0.4f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
    }

    private Image NewImage(string name, Transform parent, Color color, Sprite sprite)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private PixelText NewText(string name, Transform parent, int size, TextAnchor align, Color color)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(PixelText)).GetComponent<PixelText>();
        t.transform.SetParent(parent, false);
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.outline = false;
        return t;
    }

    private PixelText Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor align, FontStyle style)
    {
        var t = NewText("Text", parent, size, align, color);
        t.text = text;
        Pos(t.rectTransform, x, y, w, h, parent);
        return t;
    }

    private static void BestFit(PixelText t, int min, int max)
    {
        t.fontSize = max;
        t.minFontSize = min;
    }

    private static void Pos(RectTransform rt, float x, float y, float w, float h, Transform parent)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * S, -y * S);
        rt.sizeDelta = new Vector2(w * S, h * S);
    }

    private static void Fill(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }
}
