using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerStaffHeal : MonoBehaviour
{
    [SerializeField] private int hearts = 3;
    [SerializeField] private float cooldown = 30f;
    [ColorUsage(false, true)] [SerializeField] private Color glowColor = new Color(3f, 0.9f, 2f, 1f);
    [Tooltip("URP 'Particles/Unlit' shader (sparks).")]
    [SerializeField] private Shader particleShader;

    private InputAction healAction;
    private PlayerStaff staff;
    private PlayerHealth health;
    private float readyAt;
    private Image screenGlow;

    public float Cooldown => cooldown;
    public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
    public bool IsHealing { get; private set; }
    public bool Ready => staff != null && staff.StaffOut && !staff.Switching && CooldownRemaining <= 0f && !IsHealing;
    public bool Full => health != null && health.IsFull;

    private void Awake()
    {
        staff = GetComponent<PlayerStaff>();
        health = GetComponentInParent<PlayerHealth>();
        if (health == null) health = FindAnyObjectByType<PlayerHealth>();
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        healAction = new InputAction("StaffHeal", InputActionType.Button);
        healAction.AddBinding("<Keyboard>/e");
        healAction.AddBinding("<Gamepad>/rightShoulder");
    }

    private void OnEnable() => healAction.Enable();
    private void OnDisable() => healAction.Disable();
    private void OnDestroy() => healAction.Dispose();

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked || !healAction.WasPressedThisFrame() || !Ready) return;
        if (health == null) health = FindAnyObjectByType<PlayerHealth>();
        if (health == null) return;
        if (health.IsFull)
        {
            Sfx.Play("ui_click", 0.6f, 0.7f, 0f);
            return;
        }
        StartCoroutine(Heal());
    }

    private IEnumerator Heal()
    {
        IsHealing = true;
        readyAt = Time.time + cooldown;
        health.Heal(hearts);
        Sfx.Play("heal", 1f, 1.1f, 0f);
        Sfx.Play("heart_pickup", 0.8f, 1.2f, 0f);

        Vector3 feet = transform.position;
        MagicFx.Burst(feet + Vector3.up * 1f, glowColor, 50, 4f, 0.12f, 1.1f, particleShader);
        Camera cam = GetComponentInChildren<Camera>();
        if (cam != null) MagicFx.Burst(cam.transform.position + cam.transform.forward * 1.2f - Vector3.up * 0.3f, glowColor, 24, 1.5f, 0.06f, 0.8f, particleShader);

        var lightGo = new GameObject("Heal Glow");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = Vector3.up * 1.2f;
        var lamp = lightGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.45f, 0.8f);
        lamp.range = 8f;
        lamp.shadows = LightShadows.None;

        EnsureScreenGlow();
        const float time = 1.2f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            float pulse = Mathf.Sin(k * Mathf.PI);
            lamp.intensity = 6f * pulse;
            if (screenGlow != null) screenGlow.color = new Color(1f, 0.4f, 0.75f, 0.35f * pulse);
            if (Random.value < 0.35f)
                MagicFx.Burst(transform.position + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.2f, 1.8f), Random.Range(-0.8f, 0.8f)),
                              glowColor, 3, 0.8f, 0.08f, 0.7f, particleShader);
            yield return null;
        }
        if (screenGlow != null) screenGlow.color = Color.clear;
        Destroy(lightGo);
        IsHealing = false;
    }

    private void EnsureScreenGlow()
    {
        if (screenGlow != null) return;
        var go = new GameObject("Heal Screen Glow", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var img = new GameObject("Glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(go.transform, false);
        img.raycastTarget = false;
        img.sprite = GlowSprite();
        img.color = Color.clear;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        screenGlow = img;
    }

    private static Sprite GlowSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Heal Vignette" };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.35f) / 0.75f);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
