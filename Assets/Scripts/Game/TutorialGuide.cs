using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TutorialGuide : MonoBehaviour
{
    public bool PlayIntro = true;

    private static bool staffTipsShown;

    private FirstPersonController player;
    private CharacterController controller;
    private RectTransform canvas, card, icons;
    private CanvasGroup group;
    private PixelText title, sub, counter, skipHint;
    private Image barFill, check;
    private int chops;
    private bool skip, busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => staffTipsShown = false;

    private IEnumerator Start()
    {
        player = FindAnyObjectByType<FirstPersonController>();
        controller = player != null ? player.GetComponent<CharacterController>() : null;
        PlayerWindBurst.Chopped += OnChop;
        var staff = FindAnyObjectByType<PlayerStaff>();
        if (staff != null) { staff.Equipped += OnStaffEquipped; staff.SwordEquipped += OnSwordEquipped; }
        Build();

        if (PlayIntro && player != null) yield return Intro();
        else GameFlow.ReleaseEnemies();
    }

    private void OnDestroy()
    {
        PlayerWindBurst.Chopped -= OnChop;
        var staff = FindAnyObjectByType<PlayerStaff>();
        if (staff != null) { staff.Equipped -= OnStaffEquipped; staff.SwordEquipped -= OnSwordEquipped; }
    }

    private void OnSwordEquipped() => StartCoroutine(SwordTip());

    private IEnumerator SwordTip()
    {
        while (busy) yield return null;
        busy = true;
        skip = false;
        yield return Timed("Greatsword!", "Left click swings wide. E dashes. Hold right click to guard: it blocks one hit.", new[] { "LMB", "E", "RMB" }, 5.5f, "2");
        yield return Hide();
        busy = false;
    }

    private void OnChop() => chops++;

    private void Update()
    {
        var kb = Keyboard.current;
        if (busy && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && !Bestiary.IsOpen) skip = true;
    }

    private IEnumerator Intro()
    {
        busy = true;
        skipHint.enabled = true;
        yield return new WaitForSeconds(0.6f);
        Transform p = player.transform;
        const int total = 5;

        float turned = 0f, lastYaw = p.eulerAngles.y;
        yield return Step(1, total, "Look around", "Move the mouse to look.", new[] { "MOUSE" }, () =>
        {
            turned += Mathf.Abs(Mathf.DeltaAngle(lastYaw, p.eulerAngles.y));
            lastYaw = p.eulerAngles.y;
            return turned / 200f;
        });

        float walked = 0f; Vector3 last = p.position;
        yield return Step(2, total, "Move", "Walk around with W A S D.", new[] { "W", "A", "S", "D" }, () =>
        {
            Vector3 d = p.position - last; d.y = 0f;
            if (d.magnitude < 3f) walked += d.magnitude;
            last = p.position;
            return walked / 8f;
        });

        int jumps = 0; bool wasGrounded = true;
        yield return Step(3, total, "Jump", "Press SPACE to jump. Twice!", new[] { "SPACE" }, () =>
        {
            bool grounded = controller == null || controller.isGrounded;
            if (wasGrounded && !grounded && controller != null && controller.velocity.y > 1.5f) jumps++;
            wasGrounded = grounded;
            return jumps / 2f;
        });

        chops = 0;
        yield return Step(4, total, "Chop", "Click to chop with your hands. Chops shove enemies: knock them off the edge!",
                          new[] { "LMB" }, () => chops / 3f);

        bool opened = false;
        yield return Step(5, total, "Your bestiary", "Press I to read about every enemy, then close it.", new[] { "I" }, () =>
        {
            if (Bestiary.IsOpen) opened = true;
            return opened && !Bestiary.IsOpen ? 1f : 0f;
        });

        skipHint.enabled = false;
        busy = false;
        GameFlow.TutorialSeen = true;
        GameFlow.ReleaseEnemies();
        yield return Timed("Here they come!", "Goblins incoming. Chop them off the platform!", new string[0], 3f, "GO!");
        yield return Hide();
    }

    private void OnStaffEquipped()
    {
        if (staffTipsShown) return;
        staffTipsShown = true;
        StartCoroutine(StaffTips());
    }

    private IEnumerator StaffTips()
    {
        while (busy) yield return null;
        busy = true;
        skip = false;
        yield return new WaitForSeconds(1f);
        yield return Timed("New weapons!", "1 staff, 2 sword, 3 hands (once you have them). Q or the mouse wheel cycles.", new[] { "1", "2", "3", "Q" }, 5.5f, "TIP 1/4");
        yield return Timed("Staff", "Left click fires the magic laser. Right click jabs.", new[] { "LMB", "RMB" }, 5.5f, "TIP 2/4");
        yield return Timed("Shield and heal", "With the staff out, F raises a hex shield and E heals 3 hearts (every 30s).", new[] { "F", "E" }, 5.5f, "TIP 3/4");
        yield return Timed("Hollow Purple", "With bare hands out (3), E fuses red and blue into one huge blast. Once a minute.", new[] { "3", "E" }, 5.5f, "TIP 4/4");
        yield return Hide();
        busy = false;
    }

    private IEnumerator Step(int index, int total, string heading, string text, string[] keys, System.Func<float> progress)
    {
        if (skip) yield break;
        yield return ShowCard(heading, text, keys, index + " / " + total);
        float shown = 0f;
        while (!skip)
        {
            float target = Mathf.Clamp01(progress());
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.5f);
            barFill.fillAmount = shown;
            if (target >= 1f && shown >= 1f) break;
            yield return null;
        }
        if (skip) yield break;
        yield return Done();
    }

    private IEnumerator Timed(string heading, string text, string[] keys, float seconds, string corner)
    {
        skip = false;
        yield return ShowCard(heading, text, keys, corner);
        for (float t = 0f; t < seconds && !skip; t += Time.deltaTime)
        {
            barFill.fillAmount = 1f - t / seconds;
            yield return null;
        }
        skip = false;
    }

    private IEnumerator Done()
    {
        Sfx.Play("tutorial_step", 1f, 1.5f, 0f);
        check.enabled = true;
        for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / 0.15f);
            check.rectTransform.localScale = Vector3.one * (k < 1f ? Mathf.Lerp(0.3f, 1.3f, k) : Mathf.Lerp(1.3f, 1f, (t - 0.15f) / 0.2f));
            yield return null;
        }
    }

    private IEnumerator ShowCard(string heading, string text, string[] keys, string corner)
    {
        if (card.gameObject.activeSelf && group.alpha > 0.5f)
            for (float t = 0f; t < 0.12f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 0.12f; yield return null; }
        card.gameObject.SetActive(true);
        title.text = heading;
        sub.text = text;
        counter.text = corner;
        check.enabled = false;
        barFill.fillAmount = 0f;
        SetIcons(keys);
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - (1f - t / 0.25f) * (1f - t / 0.25f);
            group.alpha = k;
            card.anchoredPosition = new Vector2(0f, Mathf.Lerp(110f, 150f, k));
            yield return null;
        }
        group.alpha = 1f;
        card.anchoredPosition = new Vector2(0f, 150f);
    }

    private IEnumerator Hide()
    {
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / 0.3f;
            card.anchoredPosition = new Vector2(0f, Mathf.Lerp(150f, 110f, t / 0.3f));
            yield return null;
        }
        card.gameObject.SetActive(false);
    }

    private void SetIcons(string[] keys)
    {
        for (int i = icons.childCount - 1; i >= 0; i--) Destroy(icons.GetChild(i).gameObject);
        foreach (string k in keys)
        {
            if (k == "MOUSE" || k == "LMB")
            {
                var m = PixelUI.Art(k, icons, k == "LMB" ? "icon_mouse_left" : "icon_mouse", 3f, new Vector2(0.5f, 0.5f), Vector2.zero);
                m.gameObject.AddComponent<LayoutElement>().preferredWidth = 36f;
            }
            else
            {
                var key = PixelUI.Key(icons, k, 52f);
                key.gameObject.AddComponent<LayoutElement>().preferredWidth = key.sizeDelta.x;
            }
        }
    }

    private void Build()
    {
        canvas = PixelUI.Canvas("Tutorial", 60, transform);
        card = PixelUI.Rect("Card", canvas, new Vector2(0.5f, 0f), Vector2.zero, Vector2.one);
        PixelUI.Place(card, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(940f, 180f));
        group = card.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        icons = PixelUI.Rect("Keys", card, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(250f, 90f));
        icons.pivot = new Vector2(0f, 0.5f);
        var row = icons.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 8f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = true; row.childControlHeight = false;
        row.childForceExpandWidth = false; row.childForceExpandHeight = false;

        title = PixelUI.Text("Title", card, "", 34, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleLeft);
        TopLeft(title.rectTransform, 310f, 30f, 480f, 44f);
        sub = PixelUI.Text("Text", card, "", 30, PixelText.Cream, TextAnchor.UpperLeft);
        sub.minFontSize = 20;
        sub.lineGap = 1;
        TopLeft(sub.rectTransform, 310f, 78f, 600f, 92f);
        counter = PixelUI.Text("Counter", card, "", 20, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleRight);
        TopLeft(counter.rectTransform, 760f, 32f, 140f, 30f);

        var barBack = PixelUI.Image("Bar", card, HudIcons.Square(), new Color(0.05f, 0.04f, 0.08f, 1f));
        TopLeft(barBack.rectTransform, 310f, 140f, 590f, 12f);
        barFill = PixelUI.Image("Fill", barBack.transform, HudIcons.Square(), new Color(1f, 0.8f, 0.3f));
        PixelUI.Stretch(barFill.rectTransform);
        barFill.rectTransform.offsetMin = new Vector2(4f, 4f); barFill.rectTransform.offsetMax = new Vector2(-4f, -4f);
        barFill.type = Image.Type.Filled; barFill.fillMethod = Image.FillMethod.Horizontal;
        barBack.enabled = false; barFill.enabled = false;

        check = PixelUI.Art("Check", card, "icon_check", 4f, new Vector2(1f, 1f), new Vector2(-36f, -70f));
        check.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        check.enabled = false;

        skipHint = PixelUI.Text("Skip", canvas, "[ENTER] skip tutorial", 18, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
        PixelUI.Place(skipHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(400f, 28f));
        skipHint.enabled = false;
        card.gameObject.SetActive(false);
    }

    private static void TopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }
}
