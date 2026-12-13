using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

public class Cv
{
    public int W, H;
    public Color[] P;
    public string Name;
    public Cv(string name, int w, int h) { Name = name; W = w; H = h; P = new Color[w * h]; for (int i = 0; i < P.Length; i++) P[i] = Color.Transparent; }
    public bool In(int x, int y) { return x >= 0 && y >= 0 && x < W && y < H; }
    public void S(int x, int y, Color c) { if (In(x, y)) P[y * W + x] = c; }
    public Color G(int x, int y) { return In(x, y) ? P[y * W + x] : Color.Transparent; }
    public static bool Same(Color a, Color b) { return a.ToArgb() == b.ToArgb(); }

    public void Rect(int x, int y, int w, int h, Color c) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) S(i, j, c); }
    public void Ell(double cx, double cy, double rx, double ry, Color c)
    {
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        { double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry; if (dx * dx + dy * dy <= 1.0) S(x, y, c); }
    }
    public void Circ(double cx, double cy, double r, Color c) { Ell(cx, cy, r, r, c); }
    public void EllRing(double cx, double cy, double rx, double ry, double t, Color c)
    {
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
            double ix = (x + 0.5 - cx) / Math.Max(rx - t, 0.01), iy = (y + 0.5 - cy) / Math.Max(ry - t, 0.01);
            if (dx * dx + dy * dy <= 1.0 && ix * ix + iy * iy > 1.0) S(x, y, c);
        }
    }
    public void Line(double x0, double y0, double x1, double y1, double w, Color c)
    {
        double abx = x1 - x0, aby = y1 - y0, len2 = Math.Max(abx * abx + aby * aby, 1e-6);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double px = x + 0.5 - x0, py = y + 0.5 - y0;
            double t = Math.Max(0, Math.Min(1, (px * abx + py * aby) / len2));
            double dx = px - abx * t, dy = py - aby * t;
            if (dx * dx + dy * dy <= w * w * 0.25) S(x, y, c);
        }
    }
    public void Poly(Color c, params double[] xy)
    {
        int n = xy.Length / 2;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double px = x + 0.5, py = y + 0.5; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = xy[i * 2], yi = xy[i * 2 + 1], xj = xy[j * 2], yj = xy[j * 2 + 1];
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
            }
            if (inside) S(x, y, c);
        }
    }
    public void Edge(Color target, Color shade, int dx, int dy)
    {
        var copy = (Color[])P.Clone();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            if (!Same(copy[y * W + x], target)) continue;
            int nx = x + dx, ny = y + dy;
            Color n = In(nx, ny) ? copy[ny * W + nx] : Color.Transparent;
            if (!Same(n, target)) P[y * W + x] = shade;
        }
    }
    public void Shadow(Color target, Color shade, int thickness = 1)
    {
        for (int i = 0; i < thickness; i++) { Edge(target, shade, 1, 0); Edge(target, shade, 0, 1); }
    }
    public void Swap(Color a, Color b, int x0, int y0, int x1, int y1)
    {
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (Same(G(x, y), a)) S(x, y, b);
    }
    public void Outline(Color c)
    {
        var copy = (Color[])P.Clone();
        Func<int, int, bool> op = (x, y) => x >= 0 && y >= 0 && x < W && y < H && copy[y * W + x].A > 0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            if (!op(x, y) && (op(x - 1, y) || op(x + 1, y) || op(x, y - 1) || op(x, y + 1))) P[y * W + x] = c;
    }
    public void Paste(Cv o, int ox, int oy)
    {
        for (int y = 0; y < o.H; y++) for (int x = 0; x < o.W; x++) { Color c = o.P[y * o.W + x]; if (c.A > 0) S(ox + x, oy + y, c); }
    }
    public Bitmap ToBitmap(int scale)
    {
        var b = new Bitmap(W * scale, H * scale, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H * scale; y++) for (int x = 0; x < W * scale; x++) b.SetPixel(x, y, P[(y / scale) * W + x / scale]);
        return b;
    }
    public void Save(string dir) { using (var b = ToBitmap(1)) b.Save(Path.Combine(dir, Name + ".png"), ImageFormat.Png); }
}

public static class Art
{
    static Color C(int r, int g, int b) { return Color.FromArgb(255, r, g, b); }
    static Color C(int r, int g, int b, int a) { return Color.FromArgb(a, r, g, b); }

    static readonly Color NAVY = C(14, 16, 56), CREAM = C(252, 244, 222), T = Color.Transparent;
    static readonly Color RED = C(240, 20, 24), RED_D = C(132, 10, 32), SALMON = C(255, 128, 96);
    static readonly Color GOLD = C(255, 196, 40), GOLD_D = C(208, 122, 20), GOLD_L = C(255, 236, 140);
    static readonly Color STEEL = C(160, 170, 200), STEEL_D = C(96, 104, 140), STEEL_L = C(222, 228, 245);
    static readonly Color BLADE = C(74, 78, 108), BLADE_D = C(44, 46, 74);
    static readonly Color WOOD = C(184, 102, 46), WOOD_D = C(118, 58, 28), WOOD_L = C(230, 150, 80);
    static readonly Color CYAN = C(40, 200, 255), CYAN_D = C(20, 120, 214);
    static readonly Color BLUE = C(50, 110, 240), BLUE_D = C(28, 58, 160), BLUE_L = C(130, 200, 255);
    static readonly Color PURPLE = C(172, 60, 255), PURPLE_D = C(102, 30, 172);
    static readonly Color GREEN = C(70, 210, 60), GREEN_D = C(30, 124, 40);
    static readonly Color SKIN = C(255, 196, 146), SKIN_D = C(212, 130, 92);
    static readonly Color SLATE = C(74, 86, 164), SLATE_L = C(124, 140, 218), SLATE_D = C(40, 48, 112), FILL = C(22, 26, 68, 235);

    public static List<Cv> All()
    {
        var l = new List<Cv>();
        l.Add(Sword()); l.Add(Staff()); l.Add(Fist());
        l.Add(Purple()); l.Add(Laser()); l.Add(Hex()); l.Add(Dash()); l.Add(Guard()); l.Add(HealIcon()); l.Add(BookIcon());
        l.Add(Panel("ui_panel", SLATE, SLATE_L, SLATE_D, FILL));
        l.Add(Panel("ui_panel_selected", GOLD, GOLD_L, GOLD_D, C(70, 44, 18, 235)));
        l.Add(AbilityFrame("ui_ability_frame", SLATE, SLATE_L, SLATE_D, CREAM));
        l.Add(AbilityFrame("ui_ability_ready", GOLD, GOLD_L, GOLD_D, CYAN));
        l.Add(KeyBadge());
        l.Add(Notebook()); l.Add(PhotoFrame()); l.Add(Arrow());
        l.Add(Goblin()); l.Add(RockDude()); l.Add(Mage()); l.Add(Bomber()); l.Add(Elf()); l.Add(Archmage());
        l.Add(MenuBg()); l.Add(Window()); l.Add(Button("ui_button", false)); l.Add(Button("ui_button_hover", true));
        l.Add(Skull()); l.Add(Trophy()); l.Add(Check()); l.Add(MouseIcon("icon_mouse", false)); l.Add(MouseIcon("icon_mouse_left", true));
        l.Add(Logo("logo_title", "RUNEFALL", GOLD_L, GOLD_D));
        l.Add(Logo("logo_gameover", "GAME OVER", C(255, 70, 60), RED_D));
        l.Add(Logo("logo_victory", "VICTORY!", CREAM, GOLD));
        return l;
    }

    static Cv Sword()
    {
        var c = new Cv("weapon_sword", 40, 20);
        c.Poly(BLADE, 13, 7, 33, 7, 38.6, 10, 33, 13, 13, 13);
        c.Shadow(BLADE, BLADE_D);
        c.Rect(14, 7, 18, 1, STEEL_L); c.Rect(14, 8, 6, 1, STEEL);
        c.Rect(10, 4, 3, 12, GOLD); c.Rect(12, 4, 1, 12, GOLD_D); c.Rect(10, 4, 1, 3, GOLD_L);
        c.S(11, 10, RED);
        c.Rect(4, 8, 6, 4, WOOD_D); c.Rect(5, 8, 1, 4, C(80, 36, 18)); c.Rect(8, 8, 1, 4, C(80, 36, 18));
        c.Circ(3, 10, 2.4, GOLD); c.S(2, 9, GOLD_L); c.S(4, 11, GOLD_D);
        c.Outline(NAVY);
        return c;
    }

    static Cv Staff()
    {
        var c = new Cv("weapon_staff", 40, 20);
        c.Rect(3, 9, 25, 3, WOOD); c.Rect(3, 11, 25, 1, WOOD_D); c.Rect(3, 9, 25, 1, WOOD_L);
        c.Rect(8, 8, 2, 5, GOLD); c.Rect(20, 8, 2, 5, GOLD); c.Rect(9, 8, 1, 5, GOLD_D); c.Rect(21, 8, 1, 5, GOLD_D);
        c.Rect(1, 8, 3, 5, GOLD); c.Rect(26, 7, 3, 7, GOLD); c.Rect(28, 7, 1, 7, GOLD_D); c.S(26, 7, GOLD_L);
        c.EllRing(34, 10.5, 5.7, 5.7, 2.1, STEEL);
        for (int y = 0; y < 20; y++) for (int x = 0; x < 40; x++) if (Cv.Same(c.G(x, y), STEEL) && x + y > 46) c.S(x, y, STEEL_D);
        c.S(31, 6, STEEL_L); c.S(32, 6, STEEL_L);
        c.Circ(34, 10.5, 2.5, CYAN); c.S(35, 11, CYAN_D); c.S(33, 9, CREAM);
        c.Outline(NAVY);
        return c;
    }

    static Cv Fist()
    {
        var c = new Cv("weapon_hands", 40, 20);
        c.Rect(1, 7, 13, 8, BLUE); c.Rect(1, 13, 13, 2, BLUE_D); c.Rect(1, 7, 13, 1, BLUE_L);
        c.Rect(13, 6, 4, 10, WOOD); c.Rect(13, 14, 4, 2, WOOD_D); c.Rect(13, 6, 4, 1, WOOD_L);
        c.Rect(17, 6, 9, 10, SKIN);
        c.Ell(26, 11, 7, 5.2, SKIN);
        for (int i = 0; i < 4; i++) c.Circ(31.6, 7.6 + i * 2.5, 1.7, SKIN);
        c.Shadow(SKIN, SKIN_D);
        for (int i = 1; i < 4; i++) c.Rect(28, 6 + i * 2 + i / 2, 5, 1, SKIN_D);
        c.Ell(24, 7.2, 5, 1.7, C(255, 222, 182));
        c.S(19, 8, CREAM); c.S(20, 8, CREAM);
        c.Outline(NAVY);
        return c;
    }

    static Cv Purple()
    {
        var c = new Cv("ability_hollow_purple", 20, 20);
        Color pL = C(214, 140, 255);
        c.Line(4, 5, 9, 11, 1.6, RED); c.Line(16, 5, 11, 11, 1.6, BLUE);
        c.Circ(10, 12.5, 6.4, PURPLE); c.Shadow(PURPLE, PURPLE_D);
        c.EllRing(10, 12.5, 4.2, 4.2, 1.1, pL);
        c.Rect(9, 10, 3, 1, PURPLE); c.Rect(11, 14, 2, 1, PURPLE);
        c.Circ(10, 12.5, 1.6, CREAM);
        c.Rect(6, 8, 2, 1, CREAM); c.S(5, 9, CREAM);
        c.Circ(3.8, 4, 3.3, RED); c.S(4, 6, RED_D); c.S(5, 5, RED_D); c.Rect(2, 2, 2, 1, SALMON); c.S(2, 3, CREAM);
        c.Circ(16.2, 4, 3.3, BLUE); c.S(16, 6, BLUE_D); c.S(17, 5, BLUE_D); c.Rect(15, 2, 2, 1, BLUE_L); c.S(15, 3, CREAM);
        c.Outline(NAVY);
        c.S(10, 1, CREAM); c.S(10, 3, CREAM); c.S(9, 2, CREAM); c.S(11, 2, CREAM);
        return c;
    }

    static Cv Laser()
    {
        var c = new Cv("ability_laser", 20, 20);
        c.Rect(7, 7, 13, 6, CYAN); c.Rect(7, 12, 13, 1, CYAN_D);
        c.Rect(7, 9, 13, 2, CREAM);
        c.Rect(17, 6, 3, 8, CYAN); c.Rect(18, 8, 2, 4, CREAM);
        c.Ell(5, 10, 4.2, 8.6, GOLD);
        c.Ell(5, 10, 2.6, 6.8, NAVY);
        c.Ell(5, 10, 1.6, 5.4, C(34, 40, 120));
        c.Edge(GOLD, GOLD_D, 1, 0);
        c.S(3, 3, GOLD_L); c.S(2, 5, GOLD_L);
        c.S(5, 6, CYAN); c.S(5, 10, CREAM); c.S(5, 9, CYAN); c.S(5, 11, CYAN); c.S(5, 14, CYAN); c.S(4, 10, CYAN); c.S(6, 10, CYAN);
        c.Outline(NAVY);
        c.S(19, 3, CREAM); c.S(15, 16, CREAM);
        return c;
    }
    static double[] HexPts(double cx, double cy, double r)
    {
        var p = new double[12];
        for (int i = 0; i < 6; i++) { double a = Math.PI / 3 * i - Math.PI / 2; p[i * 2] = cx + Math.Cos(a) * r; p[i * 2 + 1] = cy + Math.Sin(a) * r; }
        return p;
    }

    static Cv Hex()
    {
        var c = new Cv("ability_shield", 20, 20);
        c.Poly(CYAN, HexPts(10, 10, 9.6));
        c.Poly(BLUE, HexPts(10, 10, 7.6));
        c.Shadow(BLUE, BLUE_D);
        double[] inner = HexPts(10, 10, 3.4), outer = HexPts(10, 10, 7.6);
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            c.Line(inner[i * 2], inner[i * 2 + 1], inner[j * 2], inner[j * 2 + 1], 1, BLUE_L);
            c.Line(inner[i * 2], inner[i * 2 + 1], outer[i * 2], outer[i * 2 + 1], 1, BLUE_L);
        }
        c.Poly(C(90, 160, 255), HexPts(10, 10, 2.4));
        c.Line(5, 6, 7, 4, 1.2, CREAM); c.S(4, 8, CREAM);
        c.Edge(CYAN, CYAN_D, 1, 1);
        c.Outline(NAVY);
        return c;
    }
    static Cv Dash()
    {
        var c = new Cv("ability_dash", 20, 20);
        for (int i = 0; i < 2; i++) { double o = 4 + i * 7; c.Poly(GOLD, o, 3, o + 5, 3, o + 10, 10, o + 5, 17, o, 17, o + 5, 10); }
        c.Shadow(GOLD, GOLD_D);
        c.S(6, 4, GOLD_L); c.S(13, 4, GOLD_L);
        c.Rect(0, 6, 3, 1, CREAM); c.Rect(1, 10, 3, 1, CREAM); c.Rect(0, 14, 3, 1, CREAM);
        c.Outline(NAVY);
        return c;
    }

    static Cv Guard()
    {
        var c = new Cv("ability_guard", 20, 20);
        c.Poly(BLADE, 3, 7, 17, 7, 19.4, 9.5, 17, 12, 3, 12);
        c.Shadow(BLADE, BLADE_D);
        c.Rect(4, 7, 13, 1, STEEL_L); c.Rect(4, 8, 5, 1, STEEL);
        c.Rect(1, 4, 2, 11, GOLD); c.Rect(2, 4, 1, 11, GOLD_D); c.S(1, 4, GOLD_L);
        c.Rect(0, 8, 1, 3, WOOD_D);
        c.Line(12, 1, 10, 6, 1.4, RED);
        c.Outline(NAVY);
        c.S(9, 5, CREAM); c.S(11, 5, CREAM); c.S(10, 4, CREAM); c.S(8, 4, GOLD_L); c.S(12, 4, GOLD_L);
        c.S(7, 3, GOLD); c.S(13, 3, GOLD);
        return c;
    }
    static Cv HealIcon()
    {
        var c = new Cv("ability_heal", 20, 20);
        Color pink = C(255, 92, 180), pinkD = C(180, 36, 120), pinkL = C(255, 170, 220);
        c.Circ(6.5, 8, 4.3, pink); c.Circ(13.5, 8, 4.3, pink);
        c.Poly(pink, 2.4, 9.5, 17.6, 9.5, 10, 18);
        c.Shadow(pink, pinkD, 2);
        c.Rect(4, 5, 2, 2, CREAM); c.Rect(6, 4, 1, 1, pinkL); c.Rect(3, 7, 1, 1, pinkL);
        c.Rect(9, 7, 2, 7, CREAM); c.Rect(7, 9, 6, 2, CREAM);
        c.Outline(NAVY);
        c.S(17, 1, CREAM); c.S(16, 2, pinkL); c.S(18, 2, pinkL); c.S(17, 3, pinkL);
        c.S(2, 15, pinkL); c.S(1, 16, CREAM);
        return c;
    }
    static Cv BookIcon()
    {
        var c = new Cv("icon_notebook", 20, 20);
        Color pageD = C(214, 198, 166), leather = C(176, 72, 40), leatherD = C(116, 40, 28), leatherL = C(224, 116, 70);
        c.Rect(5, 2, 13, 17, CREAM);
        c.Rect(16, 3, 2, 15, pageD); c.Rect(5, 17, 12, 1, pageD);
        c.Rect(2, 1, 14, 17, leather);
        c.Rect(2, 1, 2, 17, leatherD);
        c.Rect(4, 1, 12, 1, leatherL); c.Rect(15, 2, 1, 16, leatherD); c.Rect(4, 17, 12, 1, leatherD);
        c.Rect(2, 4, 2, 1, GOLD); c.Rect(2, 14, 2, 1, GOLD);
        c.Rect(13, 1, 3, 1, GOLD); c.Rect(15, 1, 1, 3, GOLD);
        c.Rect(13, 17, 3, 1, GOLD_D); c.Rect(15, 15, 1, 3, GOLD_D);
        c.Ell(9.5, 9.5, 3.6, 3.4, C(100, 204, 60));
        c.Poly(C(100, 204, 60), 6.5, 8, 4.5, 6, 6.5, 10); c.Poly(C(100, 204, 60), 12.5, 8, 14.5, 6, 12.5, 10);
        c.Shadow(C(100, 204, 60), C(46, 136, 40));
        c.S(8, 9, GOLD_L); c.S(11, 9, GOLD_L);
        c.Rect(8, 11, 4, 1, NAVY);
        c.Rect(15, 8, 4, 3, GOLD); c.Rect(15, 10, 4, 1, GOLD_D); c.S(17, 9, NAVY);
        c.Outline(NAVY);
        return c;
    }

    static Cv Panel(string name, Color rim, Color hi, Color lo, Color fill)
    {
        var c = new Cv(name, 12, 12);
        c.Rect(0, 0, 12, 12, NAVY);
        c.Rect(1, 1, 10, 10, rim);
        c.Rect(1, 1, 10, 1, hi); c.Rect(1, 10, 10, 1, lo); c.Rect(10, 1, 1, 10, lo);
        c.Rect(2, 2, 8, 8, NAVY);
        c.Rect(3, 3, 6, 6, fill);
        c.S(0, 0, T); c.S(11, 0, T); c.S(0, 11, T); c.S(11, 11, T);
        return c;
    }

    static Cv AbilityFrame(string name, Color rim, Color hi, Color lo, Color stud)
    {
        var c = new Cv(name, 16, 16);
        c.Rect(0, 0, 16, 16, NAVY);
        c.Rect(1, 1, 14, 14, rim);
        c.Rect(1, 1, 14, 1, hi); c.Rect(1, 14, 14, 1, lo); c.Rect(14, 1, 1, 14, lo);
        c.Rect(3, 3, 10, 10, NAVY);
        c.Rect(4, 4, 8, 8, FILL);
        c.S(1, 1, stud); c.S(14, 1, stud); c.S(1, 14, stud); c.S(14, 14, stud);
        c.S(0, 0, T); c.S(15, 0, T); c.S(0, 15, T); c.S(15, 15, T);
        return c;
    }

    static Cv KeyBadge()
    {
        var c = new Cv("ui_key", 10, 10);
        c.Rect(0, 0, 10, 10, NAVY);
        c.Rect(1, 1, 8, 8, CREAM);
        c.Rect(1, 7, 8, 2, C(208, 192, 160));
        c.S(0, 0, T); c.S(9, 0, T); c.S(0, 9, T); c.S(9, 9, T);
        return c;
    }

    static Cv Window()
    {
        var c = new Cv("ui_window", 24, 24);
        c.Rect(0, 0, 24, 24, NAVY);
        c.Rect(1, 1, 22, 22, SLATE);
        c.Rect(1, 1, 22, 1, SLATE_L); c.Rect(1, 21, 22, 2, SLATE_D); c.Rect(21, 1, 2, 22, SLATE_D);
        c.Rect(4, 4, 16, 16, NAVY);
        c.Rect(5, 5, 14, 14, FILL);
        foreach (var p in new[] { new[] { 0, 0 }, new[] { 19, 0 }, new[] { 0, 19 }, new[] { 19, 19 } })
        {
            c.Rect(p[0], p[1], 5, 5, NAVY);
            c.Rect(p[0] + 1, p[1] + 1, 3, 3, GOLD);
            c.S(p[0] + 1, p[1] + 1, GOLD_L); c.S(p[0] + 3, p[1] + 3, GOLD_D);
        }
        return c;
    }

    static Cv Button(string name, bool hover)
    {
        var c = new Cv(name, 24, 12);
        Color rim = hover ? GOLD : SLATE, hi = hover ? GOLD_L : SLATE_L, lo = hover ? GOLD_D : SLATE_D;
        c.Rect(0, 0, 24, 12, NAVY);
        c.Rect(1, 1, 22, 10, rim);
        c.Rect(1, 1, 22, 1, hi); c.Rect(1, 9, 22, 2, lo);
        c.Rect(3, 3, 18, 5, hover ? C(150, 84, 20) : C(34, 40, 98));
        c.S(0, 0, T); c.S(23, 0, T); c.S(0, 11, T); c.S(23, 11, T);
        return c;
    }

    static Cv Notebook()
    {
        var c = new Cv("notebook", 256, 160);
        Color leather = C(176, 92, 44), leatherD = C(118, 56, 26), leatherL = C(214, 128, 70);
        c.Rect(0, 0, 256, 160, NAVY);
        c.Rect(2, 2, 252, 156, leather);
        c.Rect(2, 2, 252, 2, leatherL); c.Rect(2, 151, 252, 7, leatherD); c.Rect(248, 2, 6, 156, leatherD);
        for (int x = 8; x < 248; x += 6) { c.Rect(x, 5, 3, 1, CREAM); c.Rect(x, 154, 3, 1, CREAM); }
        for (int y = 8; y < 152; y += 6) { c.Rect(5, y, 1, 3, CREAM); c.Rect(250, y, 1, 3, CREAM); }
        foreach (var p in new[] { new[] { 0, 0, 1, 1 }, new[] { 255, 0, -1, 1 }, new[] { 0, 159, 1, -1 }, new[] { 255, 159, -1, -1 } })
        {
            for (int i = 0; i < 14; i++) for (int j = 0; j < 14 - i; j++)
                c.S(p[0] + p[2] * i, p[1] + p[3] * j, (i + j == 13 || i == 0 || j == 0) ? NAVY : (i + j < 5 ? GOLD_L : GOLD));
        }
        c.Rect(9, 7, 238, 146, NAVY);
        c.Rect(10, 8, 116, 142, CREAM);
        c.Rect(130, 8, 116, 142, CREAM);
        c.Rect(10, 146, 236, 4, C(224, 208, 176));
        c.Rect(119, 8, 7, 138, C(232, 218, 188)); c.Rect(130, 8, 7, 138, C(232, 218, 188));
        Color rule = C(176, 196, 240), margin = C(246, 140, 140);
        for (int y = 30; y < 144; y += 8) { c.Rect(14, y, 104, 1, rule); c.Rect(138, y, 104, 1, rule); }
        c.Rect(24, 10, 1, 136, margin); c.Rect(144, 10, 1, 136, margin);
        c.Poly(C(220, 204, 170), 246, 146, 246, 135, 235, 146);
        c.Line(235, 146, 246, 135, 1, NAVY);
        c.Rect(126, 6, 4, 150, NAVY);
        for (int y = 12; y < 144; y += 9)
        {
            c.Rect(121, y, 14, 4, NAVY);
            c.Rect(122, y + 1, 12, 2, STEEL);
            c.Rect(122, y + 1, 12, 1, STEEL_L);
        }
        c.Rect(225, 0, 8, 157, NAVY);
        c.Rect(226, 0, 6, 156, RED); c.Rect(230, 0, 2, 156, RED_D); c.Rect(226, 0, 1, 156, SALMON);
        c.Poly(T, 226, 157, 232, 157, 229, 153);
        return c;
    }

    static Cv PhotoFrame()
    {
        var c = new Cv("photo_frame", 56, 56);
        c.Rect(0, 0, 55, 55, NAVY);
        c.Rect(1, 1, 53, 53, CREAM);
        c.Rect(1, 51, 53, 3, C(212, 196, 164)); c.Rect(51, 1, 3, 53, C(212, 196, 164));
        c.Rect(3, 3, 48, 48, C(226, 206, 166));
        Color tape = C(255, 232, 140, 220);
        c.Poly(tape, -1, 8, 8, -1, 13, 4, 4, 13);
        c.Poly(tape, 56, 8, 47, -1, 42, 4, 51, 13);
        return c;
    }

    static Cv Arrow()
    {
        var c = new Cv("ui_arrow", 10, 10);
        c.Poly(RED, 2.5, 1.5, 8.5, 5, 2.5, 8.5);
        c.Shadow(RED, RED_D);
        c.Outline(NAVY);
        return c;
    }

    static Cv Goblin()
    {
        var c = new Cv("enemy_goblin", 48, 48);
        Color g = C(100, 204, 60), gLo = C(46, 136, 40), gHi = C(170, 236, 110), tunic = C(170, 100, 50);
        c.Ell(24, 42, 11, 8, tunic); c.Shadow(tunic, WOOD_D);
        c.Rect(13, 39, 22, 2, C(90, 44, 20)); c.Rect(23, 39, 2, 2, GOLD);
        c.Ell(12.5, 39, 3, 5, g); c.Ell(35.5, 38, 3, 5, g);
        c.Line(37.5, 36, 45, 15, 2.8, STEEL); c.Line(38.6, 35.6, 45.6, 15.6, 0.9, STEEL_L);
        c.Line(32.5, 33, 41.5, 37.5, 1.9, GOLD);
        c.Line(34.5, 42, 37.5, 36, 2.2, WOOD_D);
        c.Poly(g, 15, 17, 1, 9, 5, 16, 15, 25); c.Poly(g, 33, 17, 47, 9, 43, 16, 33, 25);
        c.Poly(SALMON, 13, 18, 5, 12, 8, 17, 13, 22); c.Poly(SALMON, 35, 18, 43, 12, 40, 17, 35, 22);
        c.Ell(24, 21, 11, 10.5, g);
        c.Shadow(g, gLo);
        c.Rect(17, 13, 3, 2, gHi);
        c.Line(16.5, 15.5, 22, 18, 1.7, NAVY); c.Line(31.5, 15.5, 26, 18, 1.7, NAVY);
        c.Ell(20, 20.5, 2.6, 2, GOLD_L); c.Ell(28, 20.5, 2.6, 2, GOLD_L);
        c.Rect(20, 19, 1, 3, NAVY); c.Rect(27, 19, 1, 3, NAVY);
        c.Ell(24, 24.5, 2.2, 1.7, gLo);
        c.Rect(19, 28, 11, 1, NAVY);
        c.Rect(20, 29, 1, 2, CREAM); c.Rect(28, 29, 1, 2, CREAM);
        c.Outline(NAVY);
        return c;
    }

    static Cv RockDude()
    {
        var c = new Cv("enemy_rockdude", 48, 48);
        Color st = C(160, 152, 140), stHi = C(206, 198, 184), stLo = C(104, 98, 90), arm = C(132, 124, 114);
        c.Line(11, 31, 14, 14, 6, arm); c.Line(37, 31, 34, 14, 6, arm);
        c.Circ(14.5, 12.5, 4.2, stHi); c.Circ(33.5, 12.5, 4.2, stHi);
        Color boulder = C(196, 128, 76);
        c.Circ(24, 9.5, 8, boulder); c.Shadow(boulder, C(128, 76, 44), 2);
        c.Rect(19, 5, 3, 2, C(240, 180, 120));
        c.Poly(st, 9, 27, 16, 20, 32, 20, 39, 27, 41, 40, 35, 47, 13, 47, 7, 40);
        c.Shadow(st, stLo, 2);
        c.Poly(stHi, 13, 26, 18, 22, 25, 22, 21, 27);
        c.Ell(24, 21, 8, 2.2, GREEN); c.S(19, 23, GREEN); c.S(29, 23, GREEN);
        c.Rect(15, 27, 18, 2, stLo);
        c.Rect(17, 29, 5, 2, C(255, 150, 30)); c.Rect(26, 29, 5, 2, C(255, 150, 30));
        c.S(19, 29, GOLD_L); c.S(28, 29, GOLD_L);
        c.Rect(19, 36, 10, 1, NAVY);
        c.Line(12, 38, 17, 44, 1, NAVY); c.Line(34, 23, 37, 31, 1, NAVY);
        c.Outline(NAVY);
        return c;
    }

    static Cv Mage()
    {
        var c = new Cv("enemy_mage", 48, 48);
        Color robe = C(140, 108, 80), robeLo = C(92, 70, 52), hood = C(176, 140, 100);
        c.Poly(robe, 13, 24, 35, 24, 41, 42, 36, 39, 32, 44, 28, 40, 24, 45, 20, 40, 16, 44, 12, 39, 7, 42);
        c.Shadow(robe, robeLo);
        c.Rect(14, 27, 20, 2, C(70, 50, 30));
        c.Poly(hood, 17, 9, 24, 0, 31, 9);
        c.Ell(24, 16, 11, 11.5, hood);
        c.Shadow(hood, C(128, 98, 68));
        c.Rect(17, 6, 2, 3, C(220, 190, 150));
        c.Ell(24, 18.5, 6.8, 7.8, NAVY);
        c.Rect(20, 19, 3, 1, CYAN); c.Rect(26, 19, 3, 1, CYAN);
        c.Ell(18.5, 33, 3.2, 2.6, C(180, 150, 110)); c.Ell(29.5, 33, 3.2, 2.6, C(180, 150, 110));
        c.Circ(24, 33, 3.7, CYAN); c.Circ(24, 33, 1.8, CREAM);
        c.Outline(NAVY);
        return c;
    }

    static Cv Bomber()
    {
        var c = new Cv("enemy_bomber", 48, 48);
        Color iron = C(70, 72, 92), skin = C(184, 236, 140), skinLo = C(110, 176, 90), glove = C(176, 120, 70), pants = C(90, 120, 210);
        c.Line(15, 22, 17, 31, 2.8, skin); c.Line(33, 22, 31, 31, 2.8, skin);
        c.Circ(24, 15.5, 9.5, iron);
        for (int y = 15; y <= 17; y++) for (int x = 0; x < 48; x++) if (Cv.Same(c.G(x, y), iron)) c.S(x, y, GOLD);
        c.Shadow(iron, C(40, 42, 62), 2);
        c.Rect(19, 9, 3, 3, C(140, 144, 170)); c.S(19, 9, CREAM);
        c.Rect(21, 5, 6, 2, C(100, 100, 120));
        c.Line(25, 5, 28.5, 2.5, 1.2, CREAM); c.Line(28.5, 2.5, 30.5, 2.5, 1.2, CREAM);
        c.Circ(14, 21, 2.8, glove); c.Circ(34, 21, 2.8, glove);
        c.Line(21, 43, 17, 46.5, 2.4, pants); c.Line(27, 43, 31, 45.5, 2.4, pants);
        c.Rect(15, 46, 4, 2, WOOD_D); c.Rect(30, 45, 4, 2, WOOD_D);
        Color shirt = C(255, 150, 60);
        c.Ell(24, 39, 6.5, 4.5, shirt); c.Shadow(shirt, C(210, 96, 30));
        c.Rect(18, 41, 12, 1, WOOD_D);
        c.Rect(19, 42, 10, 2, pants);
        c.Ell(24, 30.5, 7.5, 5.5, skin); c.Shadow(skin, skinLo);
        c.Ell(24, 25.6, 5, 1.6, C(90, 70, 60));
        c.Circ(20.5, 29.5, 3.3, Color.White); c.Circ(28, 29.5, 3.3, Color.White);
        c.Circ(21.5, 30.5, 1.5, NAVY); c.Circ(27, 28.3, 1.5, NAVY);
        c.Ell(24, 34, 2.6, 1.2, RED_D);
        c.Outline(NAVY);
        c.S(31, 2, GOLD_L); c.S(32, 1, GOLD); c.S(32, 3, GOLD); c.S(33, 2, GOLD);
        return c;
    }

    static Cv Elf()
    {
        var c = new Cv("enemy_elf", 48, 48);
        Color hair = C(150, 210, 250), hairLo = C(90, 150, 220), skin = C(250, 236, 230), skinLo = C(214, 192, 200);
        Color cloak = C(46, 74, 170), cloakLo = C(28, 44, 120);
        c.Ell(24, 22, 12.5, 15, hair);
        c.Swap(hair, hairLo, 0, 26, 47, 47);
        c.Poly(cloak, 5, 48, 10, 36, 18, 32, 30, 32, 38, 36, 43, 48);
        c.Shadow(cloak, cloakLo);
        c.Ell(24, 33, 10, 3, CREAM);
        c.Poly(skin, 17, 19, 7, 11, 15, 24); c.Poly(skin, 31, 19, 41, 11, 33, 24);
        c.Ell(24, 21.5, 7.5, 9, skin);
        c.Shadow(skin, skinLo);
        c.Ell(24, 12.5, 8.5, 4.2, hair);
        c.Poly(hair, 15.5, 16, 24, 10, 32.5, 16, 28.5, 14.5, 24, 18, 19.5, 14.5);
        c.Rect(18, 10, 3, 2, Color.White);
        c.Rect(17, 14, 14, 1, BLUE_L); c.S(24, 14, BLUE);
        c.Rect(20, 21, 2, 2, BLUE_D); c.Rect(26, 21, 2, 2, BLUE_D); c.S(20, 21, BLUE_L); c.S(26, 21, BLUE_L);
        c.Rect(23, 27, 3, 1, skinLo);
        c.Line(11.5, 46, 23, 33, 2.6, CYAN); c.Line(12, 45.2, 22.6, 33.4, 0.8, CREAM);
        c.Line(36.5, 46, 25, 33, 2.6, RED); c.Line(36, 45.2, 25.4, 33.4, 0.8, SALMON);
        c.Line(8, 46, 14, 41, 1.7, STEEL); c.Line(40, 46, 34, 41, 1.7, STEEL);
        c.Outline(NAVY);
        return c;
    }

    static Cv Archmage()
    {
        var c = new Cv("enemy_archmage", 48, 48);
        Color robe = C(60, 40, 110), robeLo = C(36, 22, 72), hood = PURPLE, hoodLo = PURPLE_D, skin = C(170, 40, 24);
        c.Line(15, 30, 8, 15, 4.6, hoodLo); c.Line(33, 30, 40, 15, 4.6, hoodLo);
        c.Circ(7.5, 13.5, 2.3, skin); c.Circ(40.5, 13.5, 2.3, skin);
        c.Poly(robe, 7, 48, 14, 25, 34, 25, 41, 48);
        c.Shadow(robe, robeLo);
        c.Line(14, 25, 8, 48, 1.7, hoodLo); c.Line(34, 25, 40, 48, 1.7, hoodLo);
        c.Rect(24, 27, 1, 21, GOLD);
        c.Poly(hood, 17.5, 12, 24, 6, 30.5, 12);
        c.Ell(24, 19.5, 10.5, 11, hood);
        c.Shadow(hood, hoodLo);
        c.Rect(17, 12, 2, 3, C(210, 140, 255));
        c.Ell(24, 21.5, 6.5, 7.5, NAVY);
        c.Rect(20, 20, 3, 1, Color.White); c.Rect(26, 20, 3, 1, Color.White);
        c.Circ(6.5, 9, 3.7, RED); c.S(5, 7, CREAM);
        c.Circ(41.5, 9, 3.7, BLUE); c.S(40, 7, CREAM);
        c.Circ(24, 36, 3.1, GREEN); c.S(23, 35, CREAM);
        c.Outline(NAVY);
        c.EllRing(24, 3, 15, 2.8, 1.3, GOLD);
        return c;
    }

    static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
    {
        { 'A', new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" } },
        { 'C', new[] { " ####", "#    ", "#    ", "#    ", "#    ", "#    ", " ####" } },
        { 'E', new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" } },
        { 'F', new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " } },
        { 'G', new[] { " ####", "#    ", "#    ", "#  ##", "#   #", "#   #", " ####" } },
        { 'I', new[] { "###  ", " #   ", " #   ", " #   ", " #   ", " #   ", "###  " } },
        { 'L', new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "#    ", "#####" } },
        { 'M', new[] { "#   #", "## ##", "# # #", "# # #", "#   #", "#   #", "#   #" } },
        { 'N', new[] { "#   #", "##  #", "# # #", "#  ##", "#   #", "#   #", "#   #" } },
        { 'O', new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " } },
        { 'R', new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" } },
        { 'T', new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " } },
        { 'U', new[] { "#   #", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " } },
        { 'V', new[] { "#   #", "#   #", "#   #", "#   #", "#   #", " # # ", "  #  " } },
        { 'Y', new[] { "#   #", "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  " } },
        { '!', new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "     ", "#    " } },
    };

    static Cv Logo(string name, string text, Color fill, Color band)
    {
        const int g = 2, pad = 4;
        var widths = new List<int>(); var lefts = new List<int>();
        foreach (char ch in text)
        {
            if (ch == ' ') { widths.Add(3); lefts.Add(0); continue; }
            int lo = 5, hi = -1;
            foreach (string row in Font[ch]) for (int x = 0; x < 5; x++) if (row[x] == '#') { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
            widths.Add(hi - lo + 2); lefts.Add(lo);
        }
        int w = pad * 2, i0 = 0;
        foreach (int gw in widths) w += (gw + 1) * g;
        w -= g;
        int h = 7 * g + pad * 2 + 2;
        var c = new Cv(name, w, h);
        int x0 = pad;
        foreach (char ch in text)
        {
            int gw = widths[i0], left = lefts[i0]; i0++;
            if (ch == ' ') { x0 += (gw + 1) * g; continue; }
            string[] glyph = Font[ch];
            for (int gy = 0; gy < 7; gy++) for (int gx = 0; gx < 5; gx++)
                if (glyph[gy][gx] == '#')
                    for (int b = 0; b < 2; b++)
                        c.Rect(x0 + (gx - left + b) * g, pad + gy * g, g, g, fill);
            x0 += (gw + 1) * g;
        }
        c.Edge(fill, band, 0, 1); c.Edge(fill, band, 0, 1);
        c.Outline(NAVY); c.Outline(NAVY);
        var shadow = new Cv("s", w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (c.G(x, y).A > 0) shadow.S(x, y + 2, NAVY);
        shadow.Paste(c, 0, 0);
        shadow.Name = name;
        return shadow;
    }

    static Cv MenuBg()
    {
        var c = new Cv("menu_bg", 320, 180);
        var rnd = new Random(11);
        Color[] bands = { C(24, 20, 70), C(40, 30, 104), C(70, 44, 140), C(120, 60, 160), C(190, 84, 150), C(250, 130, 120) };
        int[] edges = { 0, 34, 62, 86, 104, 118, 180 };
        for (int b = 0; b < bands.Length; b++) c.Rect(0, edges[b], 320, edges[b + 1] - edges[b], bands[b]);
        for (int i = 0; i < 110; i++)
        {
            int x = rnd.Next(320), y = rnd.Next(96);
            c.S(x, y, CREAM);
            if (rnd.Next(10) == 0) { c.S(x - 1, y, CREAM); c.S(x + 1, y, CREAM); c.S(x, y - 1, CREAM); c.S(x, y + 1, CREAM); }
        }
        var moon = new Cv("m", 40, 40);
        moon.Circ(20, 20, 15, CREAM); moon.Shadow(CREAM, C(226, 210, 178), 2);
        moon.Circ(15, 16, 3, C(226, 210, 178)); moon.Circ(25, 25, 2.2, C(226, 210, 178));
        moon.Outline(NAVY);
        c.Paste(moon, 238, 18);
        c.Poly(C(90, 48, 130), 0, 140, 0, 118, 30, 104, 55, 116, 85, 96, 120, 118, 150, 108, 190, 120, 230, 100, 262, 114, 290, 104, 320, 116, 320, 140);
        c.Poly(C(56, 32, 92), 0, 152, 0, 132, 40, 124, 80, 134, 130, 126, 180, 136, 230, 124, 280, 134, 320, 126, 320, 152);
        var isle = new Cv("i", 140, 100);
        Color rock = C(120, 92, 110), rockD = C(78, 58, 80), stone = C(200, 194, 220), stoneD = C(150, 144, 176);
        isle.Poly(rock, 8, 40, 132, 40, 110, 58, 92, 76, 70, 92, 50, 74, 28, 58);
        isle.Poly(rockD, 70, 92, 92, 76, 110, 58, 132, 40, 124, 40, 100, 64, 78, 82);
        isle.Ell(70, 40, 63, 9, stoneD);
        isle.Ell(70, 39, 60, 7.5, stone);
        for (int x = 14; x < 128; x += 12) isle.Line(x, 33, x - 3, 46, 1, stoneD);
        foreach (int tx in new[] { 34, 78, 104 }) { isle.Rect(tx, 37, 6, 2, CYAN); isle.S(tx + 1, 37, CREAM); }
        int[] sx = { 32, 68, 104 };
        for (int i = 0; i < 3; i++)
        {
            int x = sx[i];
            isle.Poly(C(214, 212, 204), x, 38, x + 1, 16, x + 4, 12, x + 8, 14, x + 9, 38);
            isle.Rect(x + 7, 16, 2, 22, C(160, 156, 150));
            Color rune = i == 1 ? CYAN : PURPLE;
            isle.Rect(x + 4, 18, 1, 4, rune); isle.Rect(x + 3, 24, 3, 1, rune); isle.Rect(x + 4, 28, 1, 4, rune);
        }
        isle.Outline(NAVY);
        for (int y = 0; y < 72; y++) { c.Rect(160, y, 4, 1, CYAN); c.Rect(161, y, 2, 1, CREAM); }
        c.Paste(isle, 90, 58);
        var grass = new Cv("g", 320, 40);
        grass.Poly(C(40, 110, 60), 0, 40, 0, 12, 60, 6, 120, 16, 180, 8, 250, 16, 320, 6, 320, 40);
        for (int x = 0; x < 320; x += 3) { int top = 8 + (int)(4 * Math.Sin(x * 0.07)) + rnd.Next(3); grass.Line(x, top + 6, x + rnd.Next(-1, 2), top, 1.4, C(40, 110, 60)); }
        grass.Shadow(C(40, 110, 60), C(24, 70, 44), 3);
        grass.Outline(NAVY);
        c.Paste(grass, 0, 140);
        for (int i = 0; i < 14; i++) { int x = rnd.Next(10, 310), y = rnd.Next(110, 150); c.S(x, y, GOLD_L); c.S(x + 1, y, GOLD); }
        return c;
    }

    static Cv Skull()
    {
        var c = new Cv("icon_skull", 24, 24);
        Color bone = C(250, 240, 220), boneD = C(200, 184, 158);
        c.Ell(12, 10, 8.5, 8, bone);
        c.Rect(7, 14, 10, 5, bone);
        c.Rect(8, 19, 8, 3, bone);
        c.Shadow(bone, boneD);
        c.Ell(8.5, 11.5, 2.6, 2.4, NAVY); c.Ell(15.5, 11.5, 2.6, 2.4, NAVY);
        c.S(8, 11, RED); c.S(15, 11, RED);
        c.Poly(NAVY, 12, 14, 10.4, 17, 13.6, 17);
        for (int x = 9; x < 16; x += 2) c.Rect(x, 19, 1, 3, boneD);
        c.Rect(6, 5, 2, 2, Color.White);
        c.Outline(NAVY);
        return c;
    }

    static Cv Trophy()
    {
        var c = new Cv("icon_trophy", 24, 24);
        c.EllRing(4.5, 8, 3.6, 4, 1.6, GOLD); c.EllRing(19.5, 8, 3.6, 4, 1.6, GOLD);
        c.Poly(GOLD, 5, 3, 19, 3, 18, 9, 16, 13, 12, 15, 8, 13, 6, 9);
        c.Rect(11, 14, 3, 4, GOLD);
        c.Rect(8, 18, 9, 2, GOLD);
        c.Shadow(GOLD, GOLD_D);
        c.Rect(6, 20, 13, 3, WOOD); c.Rect(6, 22, 13, 1, WOOD_D);
        c.Rect(8, 4, 2, 5, GOLD_L);
        c.Outline(NAVY);
        return c;
    }

    static Cv Check()
    {
        var c = new Cv("icon_check", 10, 10);
        c.Line(1.5, 5, 3.6, 7.6, 2.2, GREEN);
        c.Line(3.6, 7.6, 8.5, 2, 2.2, GREEN);
        c.Outline(NAVY);
        return c;
    }

    static Cv MouseIcon(string name, bool leftLit)
    {
        var c = new Cv(name, 12, 16);
        Color body = C(236, 236, 246), bodyD = C(176, 178, 200);
        c.Ell(6, 9.5, 5, 6.3, body);
        c.Rect(1, 4, 10, 6, body);
        c.Shadow(body, bodyD);
        if (leftLit) for (int y = 0; y < 6; y++) for (int x = 0; x < 6; x++) if (c.G(x, y).A > 0) c.S(x, y, GOLD);
        c.Rect(6, 1, 1, 6, NAVY);
        c.Rect(1, 6, 10, 1, NAVY);
        c.Outline(NAVY);
        return c;
    }
}
