using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public static class PixelSprites
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string name, int border = 0)
    {
        string key = name + "#" + border;
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;
        var tex = Resources.Load<Texture2D>("PixelArt/" + name);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                          SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        s.name = name;
        cache[key] = s;
        return s;
    }

    public static void Slice(Image img, Sprite sprite, float scale)
    {
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = 1f / Mathf.Max(scale, 0.01f);
    }
}
