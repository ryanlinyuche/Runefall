using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class PixelText : MonoBehaviour
{
    public static readonly Color Navy = new Color32(14, 16, 56, 255);
    public static readonly Color Cream = new Color32(252, 244, 222, 255);

    [SerializeField] private string value = "";
    [SerializeField] private Color textColor = Cream;
    [SerializeField] private int size = 30;
    [SerializeField] private TextAnchor anchor = TextAnchor.MiddleLeft;
    [SerializeField] private bool outlined = true;
    [SerializeField] private Color outlineColor = Navy;

    private RawImage image;
    private Texture2D tex;
    private bool dirty = true;
    private Vector2 builtFor;

    public string text { get => value; set { if (this.value != value) { this.value = value ?? ""; dirty = true; } } }
    public Color color { get => textColor; set { if (textColor != value) { textColor = value; dirty = true; } } }
    public int fontSize { get => size; set { if (size != value) { size = value; dirty = true; } } }
    public TextAnchor alignment { get => anchor; set { if (anchor != value) { anchor = value; dirty = true; } } }
    public bool outline { get => outlined; set { if (outlined != value) { outlined = value; dirty = true; } } }
    public Color outlineTint { get => outlineColor; set { outlineColor = value; dirty = true; } }
    public int minFontSize { get; set; }
    public int lineGap { get; set; } = 2;
    public RectTransform rectTransform => (RectTransform)transform;
    public int UsedScale { get; private set; } = 1;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        image.raycastTarget = false;
    }

    private void OnEnable() { if (image != null) image.enabled = true; dirty = true; }
    private void OnDisable() { if (image != null) image.enabled = false; }
    private void OnDestroy() { if (tex != null) Destroy(tex); }
    private void OnRectTransformDimensionsChange() => dirty = true;

    private void LateUpdate()
    {
        Vector2 sz = rectTransform.rect.size;
        if (!dirty && sz == builtFor) return;
        dirty = false;
        builtFor = sz;
        Rebuild(sz);
    }

    public void Refresh() { dirty = true; LateUpdate(); }

    private struct Glyph { public char ch; public Color color; }

    private void Rebuild(Vector2 rectSize)
    {
        if (image == null) image = GetComponent<RawImage>();
        int scale = Mathf.Max(1, Mathf.RoundToInt(size / 10f));
        int minScale = minFontSize > 0 ? Mathf.Max(1, Mathf.RoundToInt(minFontSize / 10f)) : scale;
        List<List<Glyph>> lines;
        int w, h;
        while (true)
        {
            w = Mathf.Max(1, Mathf.CeilToInt(rectSize.x / scale - 0.01f));
            h = Mathf.Max(1, Mathf.CeilToInt(rectSize.y / scale - 0.01f));
            lines = Layout(Parse(value), w - 2);
            int needed = lines.Count * (7 + 2 + lineGap) - lineGap;
            if (needed <= Mathf.FloorToInt(rectSize.y / scale) || scale <= minScale) break;
            scale--;
        }
        UsedScale = scale;

        if (tex == null || tex.width != w || tex.height != h)
        {
            if (tex != null) Destroy(tex);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PixelText" };
        }
        var px = new Color32[w * h];
        int lineH = 7 + 2 + lineGap;
        int blockH = lines.Count * lineH - lineGap;
        int top;
        switch (anchor)
        {
            case TextAnchor.UpperLeft: case TextAnchor.UpperCenter: case TextAnchor.UpperRight: top = 0; break;
            case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight: top = h - blockH; break;
            default: top = (h - blockH) / 2; break;
        }
        var fill = new bool[w * h];
        for (int li = 0; li < lines.Count; li++)
        {
            int lw = LineWidth(lines[li]);
            int x;
            switch (anchor)
            {
                case TextAnchor.UpperLeft: case TextAnchor.MiddleLeft: case TextAnchor.LowerLeft: x = 1; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x = w - 1 - lw; break;
                default: x = (w - lw) / 2; break;
            }
            int y0 = top + li * lineH + 1;
            foreach (Glyph g in lines[li])
            {
                string[] rows = PixelFont.Get(g.ch);
                int gw = PixelFont.Width(g.ch);
                int left = PixelFont.Left(g.ch);
                Color32 c = g.color;
                for (int ry = 0; ry < 7; ry++)
                    for (int rx = 0; rx < 5; rx++)
                    {
                        if (rows[ry][rx] != '#') continue;
                        for (int b = 0; b < 2; b++)
                        {
                            int px0 = x + rx - left + b, py = y0 + ry;
                            if (px0 < 0 || px0 >= w || py < 0 || py >= h) continue;
                            int idx = (h - 1 - py) * w + px0;
                            px[idx] = c;
                            fill[idx] = true;
                        }
                    }
                x += gw + 1;
            }
        }
        if (outlined)
        {
            Color32 o = outlineColor;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (fill[i]) continue;
                    if ((x > 0 && fill[i - 1]) || (x < w - 1 && fill[i + 1]) || (y > 0 && fill[i - w]) || (y < h - 1 && fill[i + w]))
                        px[i] = o;
                }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        image.texture = tex;
        image.color = Color.white;
        image.uvRect = new Rect(0f, 1f - rectSize.y / (h * (float)scale), rectSize.x / (w * (float)scale), rectSize.y / (h * (float)scale));
    }

    private List<Glyph> Parse(string s)
    {
        var list = new List<Glyph>();
        var stack = new Stack<Color>();
        Color current = textColor;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<')
            {
                int end = s.IndexOf('>', i);
                if (end > i)
                {
                    string tag = s.Substring(i + 1, end - i - 1);
                    if (tag.StartsWith("color=") && ColorUtility.TryParseHtmlString(tag.Substring(6).Trim('"'), out Color c))
                    { stack.Push(current); current = c; i = end; continue; }
                    if (tag == "/color") { current = stack.Count > 0 ? stack.Pop() : textColor; i = end; continue; }
                    if (tag == "b" || tag == "/b" || tag == "i" || tag == "/i") { i = end; continue; }
                }
            }
            list.Add(new Glyph { ch = char.ToUpperInvariant(s[i]), color = current });
        }
        return list;
    }

    private static int LineWidth(List<Glyph> line)
    {
        int w = 0;
        foreach (Glyph g in line) w += PixelFont.Width(g.ch) + 1;
        return Mathf.Max(0, w - 1);
    }

    private static List<List<Glyph>> Layout(List<Glyph> glyphs, int maxWidth)
    {
        var lines = new List<List<Glyph>>();
        var line = new List<Glyph>();
        var word = new List<Glyph>();
        int lineW = 0;
        void FlushWord()
        {
            if (word.Count == 0) return;
            int ww = LineWidth(word);
            int add = (line.Count > 0 ? PixelFont.Width(' ') + 2 : 0) + ww;
            if (line.Count > 0 && lineW + add > maxWidth)
            {
                lines.Add(line);
                line = new List<Glyph>();
                lineW = 0;
                add = ww;
            }
            if (line.Count > 0) line.Add(new Glyph { ch = ' ', color = Color.clear });
            line.AddRange(word);
            lineW += add;
            word.Clear();
        }
        foreach (Glyph g in glyphs)
        {
            if (g.ch == '\n') { FlushWord(); lines.Add(line); line = new List<Glyph>(); lineW = 0; }
            else if (g.ch == ' ' || g.ch == '\t') FlushWord();
            else word.Add(g);
        }
        FlushWord();
        lines.Add(line);
        return lines;
    }
}

public static class PixelFont
{
    private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        { 'A', new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" } },
        { 'B', new[] { "#### ", "#   #", "#   #", "#### ", "#   #", "#   #", "#### " } },
        { 'C', new[] { " ####", "#    ", "#    ", "#    ", "#    ", "#    ", " ####" } },
        { 'D', new[] { "#### ", "#   #", "#   #", "#   #", "#   #", "#   #", "#### " } },
        { 'E', new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" } },
        { 'F', new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " } },
        { 'G', new[] { " ####", "#    ", "#    ", "#  ##", "#   #", "#   #", " ####" } },
        { 'H', new[] { "#   #", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" } },
        { 'I', new[] { "###  ", " #   ", " #   ", " #   ", " #   ", " #   ", "###  " } },
        { 'J', new[] { "  ###", "   # ", "   # ", "   # ", "#  # ", "#  # ", " ##  " } },
        { 'K', new[] { "#   #", "#  # ", "# #  ", "##   ", "# #  ", "#  # ", "#   #" } },
        { 'L', new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "#    ", "#####" } },
        { 'M', new[] { "#   #", "## ##", "# # #", "# # #", "#   #", "#   #", "#   #" } },
        { 'N', new[] { "#   #", "##  #", "# # #", "#  ##", "#   #", "#   #", "#   #" } },
        { 'O', new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " } },
        { 'P', new[] { "#### ", "#   #", "#   #", "#### ", "#    ", "#    ", "#    " } },
        { 'Q', new[] { " ### ", "#   #", "#   #", "#   #", "# # #", "#  # ", " ## #" } },
        { 'R', new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" } },
        { 'S', new[] { " ####", "#    ", "#    ", " ### ", "    #", "    #", "#### " } },
        { 'T', new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " } },
        { 'U', new[] { "#   #", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " } },
        { 'V', new[] { "#   #", "#   #", "#   #", "#   #", "#   #", " # # ", "  #  " } },
        { 'W', new[] { "#   #", "#   #", "#   #", "# # #", "# # #", "## ##", "#   #" } },
        { 'X', new[] { "#   #", "#   #", " # # ", "  #  ", " # # ", "#   #", "#   #" } },
        { 'Y', new[] { "#   #", "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  " } },
        { 'Z', new[] { "#####", "    #", "   # ", "  #  ", " #   ", "#    ", "#####" } },
        { '0', new[] { " ### ", "#   #", "#  ##", "# # #", "##  #", "#   #", " ### " } },
        { '1', new[] { " #   ", "##   ", " #   ", " #   ", " #   ", " #   ", "###  " } },
        { '2', new[] { " ### ", "#   #", "    #", "   # ", "  #  ", " #   ", "#####" } },
        { '3', new[] { "#####", "   # ", "  #  ", "   # ", "    #", "#   #", " ### " } },
        { '4', new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " } },
        { '5', new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " } },
        { '6', new[] { "  ## ", " #   ", "#    ", "#### ", "#   #", "#   #", " ### " } },
        { '7', new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " } },
        { '8', new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " } },
        { '9', new[] { " ### ", "#   #", "#   #", " ####", "    #", "   # ", " ##  " } },
        { '.', new[] { "     ", "     ", "     ", "     ", "     ", "     ", "#    " } },
        { ',', new[] { "     ", "     ", "     ", "     ", "     ", " #   ", "#    " } },
        { '!', new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "     ", "#    " } },
        { '?', new[] { " ### ", "#   #", "    #", "   # ", "  #  ", "     ", "  #  " } },
        { ':', new[] { "     ", "     ", "#    ", "     ", "     ", "#    ", "     " } },
        { ';', new[] { "     ", "     ", " #   ", "     ", "     ", " #   ", "#    " } },
        { '\'', new[] { "#    ", "#    ", "     ", "     ", "     ", "     ", "     " } },
        { '"', new[] { "# #  ", "# #  ", "     ", "     ", "     ", "     ", "     " } },
        { '-', new[] { "     ", "     ", "     ", "###  ", "     ", "     ", "     " } },
        { '+', new[] { "     ", "  #  ", "  #  ", "#####", "  #  ", "  #  ", "     " } },
        { '=', new[] { "     ", "     ", "#### ", "     ", "#### ", "     ", "     " } },
        { '/', new[] { "    #", "    #", "   # ", "  #  ", " #   ", "#    ", "#    " } },
        { '(', new[] { "  #  ", " #   ", "#    ", "#    ", "#    ", " #   ", "  #  " } },
        { ')', new[] { "#    ", " #   ", "  #  ", "  #  ", "  #  ", " #   ", "#    " } },
        { '[', new[] { "###  ", "#    ", "#    ", "#    ", "#    ", "#    ", "###  " } },
        { ']', new[] { "###  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "###  " } },
        { '%', new[] { "##   ", "##  #", "   # ", "  #  ", " #   ", "#  ##", "   ##" } },
        { '&', new[] { " ##  ", "#  # ", "# #  ", " #   ", "# # #", "#  # ", " ## #" } },
        { '*', new[] { "     ", "# # #", " ### ", "#####", " ### ", "# # #", "     " } },
        { '<', new[] { "   # ", "  #  ", " #   ", "#    ", " #   ", "  #  ", "   # " } },
        { '>', new[] { "#    ", " #   ", "  #  ", "   # ", "  #  ", " #   ", "#    " } },
        { '_', new[] { "     ", "     ", "     ", "     ", "     ", "     ", "#####" } },
        { '#', new[] { " # # ", "#####", " # # ", " # # ", "#####", " # # ", "     " } },
    };
    private static readonly string[] Blank = { "     ", "     ", "     ", "     ", "     ", "     ", "     " };
    private static readonly Dictionary<char, (int left, int width)> metrics = new Dictionary<char, (int, int)>();

    public static string[] Get(char c)
    {
        if (c == ' ') return Blank;
        if (c == '•') c = '-';
        return Glyphs.TryGetValue(c, out string[] g) ? g : Glyphs['?'];
    }

    public static int Left(char c) => Metrics(c).left;
    public static int Width(char c) => c == ' ' ? 3 : Metrics(c).width;

    private static (int left, int width) Metrics(char c)
    {
        if (metrics.TryGetValue(c, out var m)) return m;
        string[] g = Get(c);
        int lo = 5, hi = -1;
        foreach (string row in g)
            for (int x = 0; x < 5; x++)
                if (row[x] == '#') { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
        m = hi < 0 ? (0, 3) : (lo, hi - lo + 2);
        metrics[c] = m;
        return m;
    }
}
