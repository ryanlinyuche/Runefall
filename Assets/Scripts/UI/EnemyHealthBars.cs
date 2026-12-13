using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class EnemyHealthBars : MonoBehaviour
{
    private const float Width = 90f, Height = 10f;
    private const float MaxDistance = 45f;
    private static readonly Color FillColor = new Color(0.86f, 0.16f, 0.14f, 1f);
    private static readonly Color TrailColor = new Color(1f, 0.92f, 0.75f, 1f);
    private static readonly Color BackColor = new Color(0f, 0f, 0f, 0.6f);

    private class Entry
    {
        public MonoBehaviour owner;
        public IDamageable target;
        public CharacterController controller;
        public RectTransform root, fill, trail;
        public CanvasGroup group;
        public float trailValue = 1f, trailHoldUntil, lastValue = 1f, alpha;
    }

    private static EnemyHealthBars instance;
    private readonly List<Entry> entries = new List<Entry>();
    private RectTransform canvasRect;
    private Camera cam;

    public static void Register(MonoBehaviour enemy)
    {
        if (!(enemy is IDamageable)) return;
        if (instance == null) instance = new GameObject("Enemy Health Bars").AddComponent<EnemyHealthBars>();
        instance.Add(enemy);
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        canvasRect = (RectTransform)transform;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Add(MonoBehaviour enemy)
    {
        foreach (Entry e in entries) if (e.owner == enemy) return;

        var e2 = new Entry { owner = enemy, target = (IDamageable)enemy, controller = enemy.GetComponent<CharacterController>() };
        var go = new GameObject(enemy.name + " Health");
        go.transform.SetParent(transform, false);
        e2.root = go.AddComponent<RectTransform>();
        e2.root.sizeDelta = new Vector2(Width, Height);
        e2.group = go.AddComponent<CanvasGroup>();
        e2.group.alpha = 0f;
        e2.group.blocksRaycasts = false;
        e2.group.interactable = false;

        var back = go.AddComponent<Image>();
        back.color = BackColor;
        back.raycastTarget = false;
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        e2.trail = Strip(go.transform, "Trail", TrailColor);
        e2.fill = Strip(go.transform, "Fill", FillColor);
        entries.Add(e2);
    }

    private static RectTransform Strip(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(1.5f, 1.5f);
        rt.offsetMax = new Vector2(-1.5f, -1.5f);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    private void LateUpdate()
    {
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            if (e.owner == null)
            {
                if (e.root != null) Destroy(e.root.gameObject);
                entries.RemoveAt(i);
                continue;
            }

            float value = e.target.MaxHealth > 0 ? Mathf.Clamp01((float)e.target.Health / e.target.MaxHealth) : 0f;
            if (value < e.lastValue) e.trailHoldUntil = Time.time + 0.35f;
            if (value > e.trailValue) e.trailValue = value;
            if (Time.time >= e.trailHoldUntil) e.trailValue = Mathf.MoveTowards(e.trailValue, value, Time.deltaTime * 1.2f);
            e.lastValue = value;
            SetFraction(e.fill, value);
            SetFraction(e.trail, e.trailValue);

            bool visible = false;
            if (cam != null && cursorLocked && value > 0f && e.owner.isActiveAndEnabled)
            {
                Vector3 top = HeadPoint(e);
                Vector3 toBar = top - cam.transform.position;
                float dist = toBar.magnitude;
                Vector3 screen = cam.WorldToScreenPoint(top);
                if (screen.z > 0.1f && dist < MaxDistance && !Blocked(e, cam.transform.position, top))
                {
                    visible = true;
                    float scale = Mathf.Clamp(14f / Mathf.Max(dist, 0.01f), 0.55f, 1f);
                    e.root.position = new Vector3(screen.x, screen.y, 0f);
                    e.root.localScale = Vector3.one * scale;
                }
            }
            e.alpha = Mathf.MoveTowards(e.alpha, visible ? 1f : 0f, Time.deltaTime * (visible ? 8f : 5f));
            e.group.alpha = e.alpha;
        }
    }

    private static void SetFraction(RectTransform rt, float f)
    {
        rt.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
    }

    private static Vector3 HeadPoint(Entry e)
    {
        Transform t = e.owner.transform;
        if (e.controller != null)
        {
            float top = e.controller.center.y + e.controller.height * 0.5f;
            return t.TransformPoint(new Vector3(e.controller.center.x, top, e.controller.center.z)) + Vector3.up * 0.45f;
        }
        return t.position + Vector3.up * 2.2f;
    }

    private static bool Blocked(Entry e, Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 0.01f) return false;
        RaycastHit[] hits = Physics.RaycastAll(from, d / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            Transform ht = h.collider.transform;
            if (ht.IsChildOf(e.owner.transform)) continue;
            if (h.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
            return true;
        }
        return false;
    }
}
