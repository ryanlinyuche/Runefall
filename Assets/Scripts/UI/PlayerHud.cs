using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHud : MonoBehaviour
{
    private const float Px = 4f;
    private static readonly Color Ink = PixelText.Navy;
    private static readonly Color Gold = new Color32(255, 196, 40, 255);
    private static readonly Color Cream = PixelText.Cream;

    private PlayerStaff staff;
    private PlayerHollowPurple purple;
    private PlayerShield shield;
    private PlayerStaffHeal heal;
    private RectTransform weaponRoot, abilityRoot, bookHint;
    private Sprite panel, panelSelected, frame, frameReady, keySprite;

    private class Slot
    {
        public PlayerStaff.Weapon weapon;
        public RectTransform rt;
        public Image bg, icon;
        public PixelText name;
        public CanvasGroup group;
        public float lit;
    }
    private readonly List<Slot> slots = new List<Slot>();

    private class Card
    {
        public RectTransform rt;
        public Image frame, icon, sweep;
        public PixelText seconds, name;
        public System.Func<bool> visible;
        public System.Func<float> remaining;
        public System.Func<float> total;
        public System.Func<string> status;
        public float readyFlash;
        public bool wasReady = true;
    }
    private readonly List<Card> cards = new List<Card>();

    private void Start()
    {
        staff = FindAnyObjectByType<PlayerStaff>();
        if (staff != null)
        {
            purple = staff.GetComponent<PlayerHollowPurple>();
            shield = staff.GetComponent<PlayerShield>();
            heal = staff.GetComponent<PlayerStaffHeal>();
        }
        panel = PixelSprites.Get("ui_panel", 3);
        panelSelected = PixelSprites.Get("ui_panel_selected", 3);
        frame = PixelSprites.Get("ui_ability_frame", 4);
        frameReady = PixelSprites.Get("ui_ability_ready", 4);
        keySprite = PixelSprites.Get("ui_key", 3);
        Build();
    }

    private static Sprite Art(string name, Sprite fallback) { Sprite s = PixelSprites.Get(name); return s != null ? s : fallback; }

    private void Build()
    {
        var go = new GameObject("Player HUD", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        weaponRoot = NewRect("Weapons", go.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 36f), new Vector2(360f, 320f));
        abilityRoot = NewRect("Abilities", go.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(360f, 400f));

        AddSlot(PlayerStaff.Weapon.Staff, "STAFF", "1", Art("weapon_staff", HudIcons.Staff()));
        AddSlot(PlayerStaff.Weapon.Sword, "SWORD", "2", Art("weapon_sword", HudIcons.Sword()));
        AddSlot(PlayerStaff.Weapon.Hands, "HANDS", "3", Art("weapon_hands", HudIcons.Fist()));

        bookHint = NewRect("Notebook", weaponRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(200f, 64f));
        var book = NewImage("Icon", bookHint, Color.white, Art("icon_notebook", null));
        Place(book.rectTransform, 2f, 2f, 60f, 60f);
        Key(bookHint, "I", 50f, 2f, 30f);
        var bookText = NewText("Label", bookHint, 20, TextAnchor.MiddleLeft, Cream);
        Place(bookText.rectTransform, 88f, 0f, 140f, 34f); bookText.text = "BESTIARY";

        AddCard("HOLLOW PURPLE", "E", Art("ability_hollow_purple", HudIcons.HollowPurple()),
            () => purple != null && purple.Unlocked && (purple.IsCasting || staff == null || staff.Current == PlayerStaff.Weapon.Hands),
            () => purple.IsCasting ? purple.Cooldown : purple.CooldownRemaining, () => purple.Cooldown,
            () => purple.IsCasting ? "CASTING" : null);
        AddCard("MAGIC LASER", "LMB", Art("ability_laser", HudIcons.Laser()),
            () => staff != null && staff.HasStaff && staff.Current == PlayerStaff.Weapon.Staff,
            () => staff.Beaming ? staff.CastCooldownSeconds : staff.CastCooldownRemaining, () => staff.CastCooldownSeconds,
            () => staff.Beaming ? "FIRING" : null);
        AddCard("HEX SHIELD", "F", Art("ability_shield", HudIcons.Hex()),
            () => shield != null && staff != null && staff.HasStaff && staff.Current == PlayerStaff.Weapon.Staff,
            () => shield.CooldownRemaining, () => Mathf.Max(shield.Cooldown, 0.01f),
            () => shield.IsUp ? "UP" : null);
        AddCard("HEAL", "E", Art("ability_heal", HudIcons.Hex()),
            () => heal != null && staff != null && staff.HasStaff && staff.Current == PlayerStaff.Weapon.Staff,
            () => heal.CooldownRemaining, () => heal.Cooldown,
            () => heal.IsHealing ? "HEALING" : null);
        AddCard("DASH", "E", Art("ability_dash", HudIcons.Dash()),
            () => staff != null && staff.Sword != null && staff.Current == PlayerStaff.Weapon.Sword,
            () => staff.Sword.DashCooldownRemaining, () => staff.Sword.DashCooldown, () => null);
        AddCard("GUARD", "RMB", Art("ability_guard", HudIcons.Hex()),
            () => staff != null && staff.Sword != null && staff.Current == PlayerStaff.Weapon.Sword,
            () => staff.Sword.GuardRecoveryRemaining, () => staff.Sword.GuardRecovery,
            () => staff.Sword.Guarding ? "UP" : null);
    }

    private RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private Image NewImage(string name, Transform parent, Color color, Sprite sprite = null)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private PixelText NewText(string name, Transform parent, int size, TextAnchor align, Color color, bool outline = true)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(PixelText)).GetComponent<PixelText>();
        t.transform.SetParent(parent, false);
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.outline = outline;
        return t;
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private void Key(Transform parent, string keyText, float x, float y, float size)
    {
        const float kp = 2f;
        float w = Mathf.Max(size, PixelUI.KeyTextWidth(keyText) * kp + 8f * kp);
        var badge = NewImage("Key", parent, Color.white);
        if (keySprite != null) PixelSprites.Slice(badge, keySprite, kp);
        else badge.color = new Color(0.92f, 0.88f, 0.76f);
        Place(badge.rectTransform, x, y, w, size);
        var t = NewText("Text", badge.transform, 20, TextAnchor.MiddleCenter, Ink, false);
        Place(t.rectTransform, 0f, kp * 2f, w, size - kp * 2f);
        t.text = keyText;
    }

    private void AddSlot(PlayerStaff.Weapon weapon, string label, string keyText, Sprite iconSprite)
    {
        var s = new Slot { weapon = weapon };
        s.rt = NewRect(label, weaponRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(330f, 84f));
        s.group = s.rt.gameObject.AddComponent<CanvasGroup>();
        s.bg = NewImage("Back", s.rt, Color.white);
        if (panel != null) PixelSprites.Slice(s.bg, panel, Px); else s.bg.color = new Color(0.04f, 0.05f, 0.08f, 0.6f);
        Place(s.bg.rectTransform, 0f, 0f, 330f, 84f);
        Key(s.rt, keyText, 16f, 44f, 30f);
        s.name = NewText("Name", s.rt, 20, TextAnchor.MiddleLeft, Cream);
        Place(s.name.rectTransform, 16f, 10f, 140f, 30f); s.name.text = label;
        s.icon = NewImage("Icon", s.rt, Color.white, iconSprite);
        s.icon.preserveAspect = true;
        Place(s.icon.rectTransform, 192f, 12f, 120f, 60f);
        slots.Add(s);
    }

    private void AddCard(string label, string keyText, Sprite iconSprite, System.Func<bool> visible,
                         System.Func<float> remaining, System.Func<float> total, System.Func<string> status)
    {
        var c = new Card { visible = visible, remaining = remaining, total = total, status = status };
        c.rt = NewRect(label, abilityRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(340f, 96f));
        var back = NewImage("Back", c.rt, Color.white);
        if (panel != null) PixelSprites.Slice(back, panel, Px); else back.color = new Color(0.04f, 0.05f, 0.08f, 0.6f);
        Place(back.rectTransform, 80f, 14f, 250f, 68f);
        c.frame = NewImage("Frame", c.rt, Color.white);
        if (frame != null) PixelSprites.Slice(c.frame, frame, Px); else c.frame.color = new Color(0.1f, 0.1f, 0.14f, 0.9f);
        Place(c.frame.rectTransform, 0f, 0f, 96f, 96f);
        c.icon = NewImage("Icon", c.rt, Color.white, iconSprite); c.icon.preserveAspect = true;
        Place(c.icon.rectTransform, 18f, 18f, 60f, 60f);
        c.sweep = NewImage("Cooldown", c.rt, new Color(0.03f, 0.02f, 0.06f, 0.72f), HudIcons.Square());
        c.sweep.type = Image.Type.Filled; c.sweep.fillMethod = Image.FillMethod.Radial360;
        c.sweep.fillOrigin = (int)Image.Origin360.Top; c.sweep.fillClockwise = false;
        Place(c.sweep.rectTransform, 16f, 16f, 64f, 64f);
        c.seconds = NewText("Seconds", c.rt, 30, TextAnchor.MiddleCenter, Cream); Place(c.seconds.rectTransform, 0f, 0f, 96f, 96f);
        c.name = NewText("Name", c.rt, 20, TextAnchor.MiddleLeft, Cream); Place(c.name.rectTransform, 104f, 44f, 220f, 26f);
        c.name.text = label;
        Key(c.rt, keyText, 108f, 22f, 26f);
        cards.Add(c);
    }

    private void Update()
    {
        if (weaponRoot == null) return;
        float dt = Time.unscaledDeltaTime;
        bool hasStaff = staff != null && staff.HasStaff;
        PlayerStaff.Weapon current = staff != null ? staff.Current : PlayerStaff.Weapon.Hands;

        float y = 0f;
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            Slot s = slots[i];
            bool unlocked = staff != null ? staff.Has(s.weapon) : s.weapon == PlayerStaff.Weapon.Hands;
            s.rt.gameObject.SetActive(unlocked);
            if (!unlocked) continue;
            bool selected = s.weapon == current;
            s.lit = Mathf.MoveTowards(s.lit, selected ? 1f : 0f, dt * 8f);
            if (panelSelected != null) s.bg.sprite = s.lit > 0.5f ? panelSelected : panel;
            s.group.alpha = Mathf.Lerp(0.5f, 1f, s.lit);
            s.name.color = s.lit > 0.5f ? Gold : Cream;
            s.rt.anchoredPosition = new Vector2(Mathf.Round(20f * s.lit / Px) * Px, y);
            y += 92f;
        }
        bookHint.anchoredPosition = new Vector2(4f, y + 28f);

        var shownCards = new List<Card>();
        foreach (Card c in cards)
        {
            bool vis = SafeBool(c.visible);
            c.rt.gameObject.SetActive(vis);
            if (vis) shownCards.Add(c);
        }
        const float step = 106f;
        for (int i = 0; i < shownCards.Count; i++)
        {
            Card c = shownCards[i];
            c.rt.anchoredPosition = new Vector2(0f, 260f + shownCards.Count * step * 0.5f - (i + 1) * step);
            float total = Mathf.Max(0.01f, c.total());
            float rem = Mathf.Clamp(c.remaining(), 0f, total);
            string status = c.status();
            bool ready = rem <= 0f && status == null;
            if (ready && !c.wasReady) c.readyFlash = 1f;
            c.wasReady = ready;
            c.readyFlash = Mathf.MoveTowards(c.readyFlash, 0f, dt * 1.8f);

            c.sweep.fillAmount = rem / total;
            c.seconds.text = status ?? (rem > 0f ? (rem >= 10f ? Mathf.CeilToInt(rem).ToString() : rem.ToString("0.0")) : "");
            c.seconds.fontSize = status != null ? 20 : 30;
            c.icon.color = ready ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            if (frameReady != null) c.frame.sprite = ready ? frameReady : frame;
            float pulse = ready ? 0.9f + 0.1f * Mathf.Sin(Time.unscaledTime * 3f) : 0.75f;
            c.frame.color = new Color(pulse, pulse, pulse, 1f);
            c.rt.localScale = Vector3.one * (1f + 0.12f * c.readyFlash);
            c.name.color = ready ? Gold : new Color32(160, 170, 200, 255);
        }
    }

    private static bool SafeBool(System.Func<bool> f)
    {
        try { return f(); } catch (System.NullReferenceException) { return false; }
    }
}

public static class HudIcons
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    private delegate Color Shade(Vector2 p, float px);

    private static Sprite Make(string name, int w, int h, Shade shade)
    {
        if (cache.TryGetValue(name, out Sprite s) && s != null) return s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        float unit = 1f / h;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = shade(new Vector2((x + 0.5f) / h, (y + 0.5f) / h), unit);
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        cache[name] = s;
        return s;
    }

    private static float Seg(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return Vector2.Distance(p, a + ab * t);
    }
    private static float Cover(float dist, float px) => Mathf.Clamp01(0.5f - dist / (px * 1.2f));
    private static Color White(float a) => new Color(1f, 1f, 1f, a);

    public static Sprite Square() => Make("Square", 4, 4, (p, px) => Color.white);

    public static Sprite Staff() => Make("Staff", 192, 96, (p, px) =>
    {
        float d = Seg(p, new Vector2(0.15f, 0.2f), new Vector2(1.62f, 0.62f)) - 0.035f;
        Vector2 c = new Vector2(1.72f, 0.66f);
        float ring = Mathf.Abs(Vector2.Distance(p, c) - 0.2f) - 0.045f;
        if (p.x < c.x - 0.02f) ring = 1f;
        d = Mathf.Min(d, ring);
        d = Mathf.Min(d, Vector2.Distance(p, new Vector2(1.62f, 0.62f)) - 0.07f);
        return White(Cover(d, px));
    });

    public static Sprite Sword() => Make("Sword", 192, 96, (p, px) =>
    {
        Vector2 a = new Vector2(0.62f, 0.38f), tip = new Vector2(1.9f, 0.62f);
        float along = Mathf.Clamp01(Vector2.Dot(p - a, tip - a) / (tip - a).sqrMagnitude);
        float blade = Seg(p, a, tip) - Mathf.Lerp(0.085f, 0.015f, along * along);
        float guard = Seg(p, new Vector2(0.56f, 0.12f), new Vector2(0.68f, 0.64f)) - 0.04f;
        float grip = Seg(p, new Vector2(0.25f, 0.31f), new Vector2(0.6f, 0.38f)) - 0.035f;
        float pommel = Vector2.Distance(p, new Vector2(0.2f, 0.3f)) - 0.06f;
        return White(Cover(Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel)), px));
    });

    public static Sprite Fist() => Make("Fist", 192, 96, (p, px) =>
    {
        float d = 1f;
        Vector2 lo = new Vector2(0.9f, 0.2f), hi = new Vector2(1.35f, 0.62f);
        Vector2 q = new Vector2(Mathf.Max(lo.x - p.x, p.x - hi.x, 0f), Mathf.Max(lo.y - p.y, p.y - hi.y, 0f));
        d = Mathf.Min(d, q.magnitude - 0.09f);
        for (int i = 0; i < 4; i++) d = Mathf.Min(d, Vector2.Distance(p, new Vector2(1.42f, 0.24f + i * 0.13f)) - 0.075f);
        d = Mathf.Min(d, Seg(p, new Vector2(1.0f, 0.62f), new Vector2(1.3f, 0.7f)) - 0.07f);
        d = Mathf.Min(d, Seg(p, new Vector2(0.3f, 0.4f), new Vector2(0.9f, 0.42f)) - 0.13f);
        float wrist = Mathf.Abs(p.x - 0.86f) - 0.015f;
        if (wrist < 0f) d = Mathf.Max(d, -wrist);
        return White(Cover(d, px));
    });

    public static Sprite HollowPurple() => Make("HollowPurple", 96, 96, (p, px) =>
    {
        Vector2 c = new Vector2(0.5f, 0.5f);
        float r = Vector2.Distance(p, c);
        Color red = new Color(1f, 0.25f, 0.25f), blue = new Color(0.3f, 0.55f, 1f), purple = new Color(0.78f, 0.35f, 1f);
        float core = Cover(r - 0.24f, px);
        float glow = Mathf.Clamp01(1f - (r - 0.24f) / 0.2f) * 0.55f;
        float redOrb = Cover(Vector2.Distance(p, new Vector2(0.2f, 0.78f)) - 0.11f, px);
        float blueOrb = Cover(Vector2.Distance(p, new Vector2(0.8f, 0.78f)) - 0.11f, px);
        Color col = purple * Mathf.Max(core, glow);
        col.a = Mathf.Max(core, glow);
        if (redOrb > 0f) col = Color.Lerp(col, new Color(red.r, red.g, red.b, 1f), redOrb);
        if (blueOrb > 0f) col = Color.Lerp(col, new Color(blue.r, blue.g, blue.b, 1f), blueOrb);
        float hl = Cover(Vector2.Distance(p, new Vector2(0.43f, 0.58f)) - 0.06f, px);
        return Color.Lerp(col, Color.white, hl * 0.8f);
    });

    public static Sprite Laser() => Make("Laser", 96, 96, (p, px) =>
    {
        Vector2 c = new Vector2(0.3f, 0.5f);
        float ring = Mathf.Abs(Vector2.Distance(p, c) - 0.2f) - 0.03f;
        float beam = Seg(p, c, new Vector2(0.95f, 0.5f)) - 0.05f;
        return White(Cover(Mathf.Min(ring, beam), px));
    });

    public static Sprite Hex() => Make("Hex", 96, 96, (p, px) =>
    {
        Vector2 q = p - new Vector2(0.5f, 0.5f);
        float d = 1f;
        for (int i = 0; i < 6; i++)
        {
            float a0 = Mathf.PI / 3f * i + Mathf.PI / 6f, a1 = a0 + Mathf.PI / 3f;
            d = Mathf.Min(d, Seg(q, new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.36f, new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.36f));
            d = Mathf.Min(d, Seg(q, new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.16f, new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.16f));
        }
        return White(Cover(d - 0.035f, px));
    });

    public static Sprite Dash() => Make("Dash", 96, 96, (p, px) =>
    {
        float d = 1f;
        for (int i = 0; i < 2; i++)
        {
            float x = 0.28f + i * 0.28f;
            d = Mathf.Min(d, Seg(p, new Vector2(x, 0.22f), new Vector2(x + 0.2f, 0.5f)));
            d = Mathf.Min(d, Seg(p, new Vector2(x + 0.2f, 0.5f), new Vector2(x, 0.78f)));
        }
        return White(Cover(d - 0.05f, px));
    });
}
