using UnityEngine;

public class SwordPickup : MonoBehaviour
{
    private const float PickupRadius = 1.8f, HoverHeight = 0.4f, Length = 2.6f;
    private static readonly Color GlowColor = new Color(1f, 0.3f, 0.25f);

    private PlayerStaff playerStaff;
    private Transform model;
    private Light glow;
    private float halfHeight = Length * 0.5f;

    public static SwordPickup Create(Vector3 groundPoint)
    {
        var prefab = Resources.Load<PlayerSword>("AstaSwordView");
        if (prefab == null) { Debug.LogWarning("SwordPickup: no Resources/AstaSwordView prefab."); return null; }

        var root = new GameObject("Sword Pickup");
        root.transform.position = groundPoint;
        var pickup = root.AddComponent<SwordPickup>();

        var holder = new GameObject("holder");
        holder.SetActive(false);
        PlayerSword view = Instantiate(prefab, holder.transform, false);
        Transform art = view.transform;
        foreach (MonoBehaviour mb in art.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Animator a in art.GetComponentsInChildren<Animator>(true)) DestroyImmediate(a);
        art.localPosition = Vector3.zero; art.localRotation = Quaternion.identity; art.localScale = Vector3.one;
        pickup.model = MakeUpright(art, root.transform, Length, out pickup.halfHeight);
        Destroy(holder);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = 0;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        return pickup;
    }

    public static Transform MakeUpright(Transform art, Transform root, float length, out float halfHeight)
    {
        Bounds b = LocalBounds(art);
        Vector3 axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : b.size.y >= b.size.z ? Vector3.up : Vector3.forward;
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float scale = length > 0f && longest > 0.0001f ? length / longest : art.lossyScale.x / Mathf.Max(root.lossyScale.x, 0.0001f);

        var spinner = new GameObject("Model").transform;
        spinner.SetParent(root, false);
        var upright = new GameObject("Upright").transform;
        upright.SetParent(spinner, false);
        upright.localRotation = Quaternion.FromToRotation(axis, Vector3.up);
        upright.localScale = Vector3.one * scale;
        art.SetParent(upright, false);
        art.localRotation = Quaternion.identity;
        art.localScale = Vector3.one;
        art.localPosition = -b.center;
        halfHeight = longest * scale * 0.5f;
        spinner.localPosition = Vector3.up * halfHeight;
        return spinner;
    }

    public static Bounds LocalBounds(Transform root)
    {
        bool any = false;
        var b = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        foreach (SkinnedMeshRenderer sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sr.sharedMesh == null) continue;
            Matrix4x4 m = root.worldToLocalMatrix * sr.transform.localToWorldMatrix;
            Bounds mb = sr.sharedMesh.bounds;
            Vector3 p0 = m.MultiplyPoint3x4(mb.min), p1 = m.MultiplyPoint3x4(mb.max);
            if (!any) { b = new Bounds(p0, Vector3.zero); any = true; } else b.Encapsulate(p0);
            b.Encapsulate(p1);
        }
        return any ? b : new Bounds(Vector3.zero, Vector3.one);
    }

    public static void AddPillar(Transform parent, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material mat = MagicFx.BeamMaterial(shader);
        if (mat == null) return;
        var go = new GameObject("Pillar");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 2;
        lr.SetPosition(0, Vector3.zero);
        lr.SetPosition(1, Vector3.up * 40f);
        lr.widthMultiplier = 0.5f;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                  new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1f) });
        lr.colorGradient = g;
    }

    private void Start()
    {
        playerStaff = FindAnyObjectByType<PlayerStaff>();
        AddPillar(transform, GlowColor * 2f);
        var lightGo = new GameObject("Sword Glow");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = Vector3.up * (HoverHeight + Length * 0.6f);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = GlowColor;
        glow.range = 7f;
        glow.intensity = 4f;
        glow.shadows = LightShadows.None;
    }

    private void Update()
    {
        float t = Time.time;
        if (model != null)
        {
            model.localPosition = Vector3.up * (HoverHeight + halfHeight + Mathf.Sin(t * 1.5f) * 0.15f);
            model.localRotation = Quaternion.Euler(0f, t * 45f, 0f);
        }
        if (glow != null) glow.intensity = 4f * (1f + Mathf.Sin(t * 3f) * 0.35f);

        if (playerStaff == null || playerStaff.HasSword) return;
        Vector3 d = playerStaff.transform.position - transform.position;
        float vertical = Mathf.Abs(d.y);
        d.y = 0f;
        if (d.magnitude <= PickupRadius && vertical < 3.5f)
        {
            playerStaff.EquipSword();
            Destroy(gameObject);
        }
    }
}
