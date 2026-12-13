using UnityEngine;
using UnityEngine.UI;

public class Crosshair : MonoBehaviour
{
    [SerializeField] private Color color = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] private Color outline = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("Gap from the centre to each tick, in reference pixels (1080p).")]
    [SerializeField] private float gap = 7f;
    [SerializeField] private float tickLength = 9f;
    [SerializeField] private float thickness = 2.5f;
    [SerializeField] private float dotSize = 3.5f;

    [SerializeField] private Color cooldownColor = new Color(0.55f, 0.55f, 0.6f, 0.55f);
    [SerializeField] private Color readyFlash = new Color(0.75f, 0.9f, 1f, 1f);

    private Canvas canvas;
    private readonly System.Collections.Generic.List<Image> parts = new System.Collections.Generic.List<Image>();
    private RectTransform meter, meterFill;
    private PlayerStaff staff;
    private bool wasReady = true;
    private float flashUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<Crosshair>() != null) return;
        if (FindAnyObjectByType<FirstPersonController>() == null) return;
        new GameObject("Crosshair").AddComponent<Crosshair>();
    }

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        Bar(Vector2.zero, new Vector2(dotSize, dotSize));
        float mid = gap + tickLength * 0.5f;
        Bar(new Vector2(0f, mid), new Vector2(thickness, tickLength));
        Bar(new Vector2(0f, -mid), new Vector2(thickness, tickLength));
        Bar(new Vector2(mid, 0f), new Vector2(tickLength, thickness));
        Bar(new Vector2(-mid, 0f), new Vector2(tickLength, thickness));

        meter = Bar(new Vector2(0f, -(gap + tickLength + 10f)), new Vector2(36f, 3f)).rectTransform;
        meter.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
        parts.Remove(meter.GetComponent<Image>());
        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(meter, false);
        meterFill = fillGo.AddComponent<RectTransform>();
        meterFill.anchorMin = Vector2.zero;
        meterFill.anchorMax = new Vector2(0f, 1f);
        meterFill.offsetMin = meterFill.offsetMax = Vector2.zero;
        var fill = fillGo.AddComponent<Image>();
        fill.color = color;
        fill.raycastTarget = false;
        meter.gameObject.SetActive(false);

        staff = FindAnyObjectByType<PlayerStaff>();
    }

    private Image Bar(Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Bar");
        go.transform.SetParent(transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        var o = go.AddComponent<Outline>();
        o.effectColor = outline;
        o.effectDistance = new Vector2(1f, -1f);
        parts.Add(img);
        return img;
    }

    private void LateUpdate()
    {
        canvas.enabled = Cursor.lockState == CursorLockMode.Locked;
        if (staff == null || !staff.HasStaff) return;

        float cd = staff.CastCooldown01;
        bool ready = staff.CastReady || !staff.StaffOut;
        if (ready && !wasReady) flashUntil = Time.time + 0.25f;
        wasReady = ready;

        Color c = ready ? (Time.time < flashUntil ? readyFlash : color) : cooldownColor;
        foreach (Image img in parts) img.color = c;
        meter.gameObject.SetActive(!ready);
        meterFill.anchorMax = new Vector2(1f - cd, 1f);
    }
}
