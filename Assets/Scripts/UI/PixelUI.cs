using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class PixelUI
{
    public static RectTransform Canvas(string name, int order, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return (RectTransform)go.transform;
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Place(rt, anchor, pos, size);
        return rt;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static Image Image(string name, Transform parent, Sprite sprite, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Image Art(string name, Transform parent, string art, float scale, Vector2 anchor, Vector2 pos)
    {
        Sprite s = PixelSprites.Get(art);
        var img = Image(name, parent, s, s != null ? Color.white : Color.clear);
        Vector2 size = s != null ? new Vector2(s.rect.width, s.rect.height) * scale : Vector2.one * 16f * scale;
        Place(img.rectTransform, anchor, pos, size);
        return img;
    }

    public static Image Frame(string name, Transform parent, string art, int border, float scale, Color fallback)
    {
        var img = Image(name, parent, null, Color.white);
        Sprite s = PixelSprites.Get(art, border);
        if (s != null) PixelSprites.Slice(img, s, scale); else img.color = fallback;
        return img;
    }

    public static PixelText Text(string name, Transform parent, string text, int size, Color color, TextAnchor align, bool outline = true, FontStyle style = FontStyle.Bold)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(PixelText)).GetComponent<PixelText>();
        t.transform.SetParent(parent, false);
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.outline = outline;
        return t;
    }

    public static Button Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, System.Action onClick)
    {
        var img = Frame(label + " Button", parent, "ui_button", 3, 4f, new Color(0.2f, 0.18f, 0.28f));
        img.raycastTarget = true;
        Place(img.rectTransform, anchor, pos, size);
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        Sprite hover = PixelSprites.Get("ui_button_hover", 3);
        if (hover != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { highlightedSprite = hover, selectedSprite = hover, pressedSprite = hover };
        }
        var t = Text("Label", img.transform, label, size.y >= 96f ? 50 : 40, PixelText.Cream, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(0f, 8f);
        btn.onClick.AddListener(() => { Sfx.Play("ui_click"); onClick(); });
        img.gameObject.AddComponent<ButtonHoverSound>();
        return btn;
    }

    public static RectTransform Key(Transform parent, string key, float height)
    {
        int px = Mathf.Max(1, Mathf.FloorToInt(height / 14f));
        float w = Mathf.Max(height, KeyTextWidth(key) * px + 8f * px);
        var img = Frame("Key " + key, parent, "ui_key", 3, px, new Color(0.92f, 0.88f, 0.76f));
        img.rectTransform.sizeDelta = new Vector2(w, height);
        var t = Text("Text", img.transform, key, px * 10, PixelText.Navy, TextAnchor.MiddleCenter, false);
        Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(0f, px * 2f);
        return img.rectTransform;
    }

    public static int KeyTextWidth(string s)
    {
        int w = 0;
        foreach (char ch in s) w += PixelFont.Width(char.ToUpperInvariant(ch)) + 1;
        return Mathf.Max(0, w - 1);
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Object.DontDestroyOnLoad(es);
    }

    public static void FreeCursor() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    public static void LockCursor() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
}

public class ButtonHoverSound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    private float last;
    public void OnPointerEnter(PointerEventData e) => Tick();
    public void OnSelect(BaseEventData e) => Tick();
    private void Tick()
    {
        if (Time.unscaledTime - last < 0.08f) return;
        last = Time.unscaledTime;
        Sfx.Play("ui_click", 0.35f, 1.4f, 0.05f);
    }
}
