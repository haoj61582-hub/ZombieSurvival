using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>原型阶段的临时美术：丧尸头顶的状态图标（代码生成），之后会被正式美术替换。</summary>
    public static class PlaceholderArt
    {
        public const float PPU = 96f;

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>头顶状态图标：'!' 发现、'?' 起疑。</summary>
        public static Sprite MakeIcon(char kind)
        {
            string[] ex = { "..XX..", "..XX..", "..XX..", "..XX..", "..XX..", "..XX..", "......", "..XX..", "..XX.." };
            string[] q = { ".XXXX.", "XX..XX", "....XX", "...XX.", "..XX..", "..XX..", "......", "..XX..", "..XX.." };
            var map = kind == '!' ? ex : q;
            Color fill = kind == '!' ? Hex("#ff3a2a") : Hex("#ffd23a");
            const int sc = 3, pw = 6 + 2, ph = 9 + 2;
            int w = pw * sc, h = ph * sc;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[w * h];
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    bool on = Cell(map, x - 1, y - 1);
                    bool edge = !on && (Cell(map, x - 2, y - 1) || Cell(map, x, y - 1) || Cell(map, x - 1, y - 2) || Cell(map, x - 1, y));
                    Color c = on ? fill : edge ? Color.black : Color.clear;
                    for (int yy = 0; yy < sc; yy++) for (int xx = 0; xx < sc; xx++) px[((ph - 1 - y) * sc + yy) * w + x * sc + xx] = c;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), PPU);
        }

        static bool Cell(string[] m, int x, int y) => y >= 0 && y < m.Length && x >= 0 && x < m[y].Length && m[y][x] == 'X';

    }
}
