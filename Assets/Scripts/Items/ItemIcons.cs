using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// 原型阶段的物品图标（代码画的 12×12 像素图，放大显示）。
    /// 字符：. 透明  O 描边  X 主色  H 主色高光  D 主色暗部  W 白  K 深色。
    /// 以后换成美术画的图标时，只需要替换 Get() 的实现。
    /// </summary>
    public static class ItemIcons
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(ItemDef d)
        {
            if (d == null) return null;
            string key = d.icon + "_" + ColorUtility.ToHtmlStringRGB(d.color);
            if (!Cache.TryGetValue(key, out var s)) Cache[key] = s = Make(Map(d.icon), d.color);
            return s;
        }

        /// <summary>界面图标：bag / heart / hammer / map / star。</summary>
        public static Sprite UI(string name, Color color)
        {
            string key = "ui_" + name + ColorUtility.ToHtmlStringRGB(color);
            if (Cache.TryGetValue(key, out var s)) return s;
            string[] m = name switch
            {
                "heart" => Heart, "hammer" => Hammer, "map" => MapIcon, "star" => Star, _ => Map(IconShape.Backpack)
            };
            return Cache[key] = Make(m, color);
        }

        static Sprite Make(string[] m, Color main)
        {
            const int n = 12, sc = 2;
            var tex = new Texture2D(n * sc, n * sc, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * sc * n * sc];
            Color outline = new Color(0.12f, 0.09f, 0.07f), white = new Color(0.94f, 0.93f, 0.9f), dark = new Color(0.15f, 0.15f, 0.17f);
            Color hi = Color.Lerp(main, Color.white, 0.4f), lo = Color.Lerp(main, Color.black, 0.35f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    char ch = y < m.Length && x < m[y].Length ? m[y][x] : '.';
                    Color c = ch switch
                    {
                        'O' => outline, 'X' => main, 'H' => hi, 'D' => lo, 'W' => white, 'K' => dark, _ => Color.clear
                    };
                    for (int yy = 0; yy < sc; yy++)
                        for (int xx = 0; xx < sc; xx++)
                            px[((n - 1 - y) * sc + yy) * n * sc + x * sc + xx] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n * sc, n * sc), new Vector2(0.5f, 0.5f), 48f);
        }

        static string[] Map(IconShape s) => s switch
        {
            IconShape.Bottle => new[] { "....OOOO....", "....OWWO....", "....OXXO....", "...OXXXXO...", "..OXHXXXXO..", "..OXHXXXXO..", "..OWWWWWWO..", "..OWWWWWWO..", "..OXHXXXXO..", "..OXHXXXXO..", "..OXXXXXXO..", "...OOOOOO..." },
            IconShape.Can => new[] { "............", "...OOOOOO...", "..OWWWWWWO..", "..OOOOOOOO..", "..OXHXXXXO..", "..OWWWWWWO..", "..OWKKWWWO..", "..OWWWWWWO..", "..OXHXXXXO..", "..OOOOOOOO..", "...OOOOOO...", "............" },
            IconShape.Box => new[] { "............", "............", ".OOOOOOOOOO.", ".OXXXXXXXXO.", ".OXHHHHHHXO.", ".OXWWWWWWXO.", ".OXWKKWKWXO.", ".OXWWWWWWXO.", ".OXXXXXXXXO.", ".OOOOOOOOOO.", "............", "............" },
            IconShape.Bandage => new[] { "............", "............", "...OOOOOO...", "..OWWWWWWO..", ".OWWHHHHWWO.", ".OWHOOOOHWO.", ".OWHOKKOHWO.", ".OWHOOOOHWO.", ".OWWHHHHWWO.", "..OWWWWWWO..", "...OOOOOO...", "............" },
            IconShape.Pills => new[] { "............", "....OOOO....", "...OKKKKO...", "...OOOOOO...", "...OWWWWO...", "...OXXXXO...", "...OXWWXO...", "...OXWWXO...", "...OXXXXO...", "...OWWWWO...", "...OOOOOO...", "............" },
            IconShape.Crowbar => new[] { "..........OO", ".........OXO", "........OXO.", ".......OXO..", "......OXO...", ".....OXO....", "....OXO.....", "...OXO......", "..OXO.......", ".OXXO.......", "OXOOXO......", "OO..OO......" },
            IconShape.Bat => new[] { "........OOO.", ".......OXXXO", "......OXHXXO", ".....OXHXXO.", "....OXHXXO..", "...OXXXO....", "..OXXO......", ".ODDO.......", "ODDO........", "OO..........", "............", "............" },
            IconShape.Knife => new[] { "..........O.", ".........OWO", "........OWWO", ".......OWWO.", "......OWWO..", ".....OWWO...", "....OOOO....", "...OXXO.....", "..OXXO......", ".OXXO.......", ".OOO........", "............" },
            IconShape.Pistol => new[] { "............", "............", ".OOOOOOOOOO.", ".OXXXXXXXXXO", ".OXHHHHHHHXO", ".OOOOXXXOOO.", "....OXXO....", "...OXXO.....", "...OXXO.....", "...OOOO.....", "............", "............" },
            IconShape.Ammo => new[] { "............", "............", "..O...O...O.", ".OHO.OHO.OHO", ".OXO.OXO.OXO", ".OXO.OXO.OXO", ".OWO.OWO.OWO", ".OWO.OWO.OWO", ".OOO.OOO.OOO", "............", "............", "............" },
            IconShape.Shirt => new[] { "............", "...OO..OO...", ".OOXXOOXXOO.", "OXXXXXXXXXXO", "OXXXXXXXXXXO", "OOOXXXXXXOOO", "..OXXXXXXO..", "..OXHXXXXO..", "..OXXXXXXO..", "..OXXXXXXO..", "..OOOOOOOO..", "............" },
            IconShape.Jacket => new[] { "...OO..OO...", ".OOXXOOXXOO.", "OXXXXOOXXXXO", "OXXXXOWXXXXO", "OXXXXOWXXXXO", "OXOXXOWXXOXO", "OXOXXOWXXOXO", "OXOXXOWXXOXO", "OXOXXOWXXOXO", "ODOXXOWXXODO", "OOOXXOOXXOOO", "..OOOOOOOO.." },
            IconShape.Pants => new[] { "..OOOOOOOO..", "..ODDDDDDO..", "..OXXXXXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OOOOOOOO..", "............" },
            IconShape.Shorts => new[] { "............", "............", "..OOOOOOOO..", "..ODDDDDDO..", "..OXXXXXXO..", "..OXXOOXXO..", "..OXXOOXXO..", "..OOOOOOOO..", "............", "............", "............", "............" },
            IconShape.Briefs => new[] { "............", "............", "............", "..OOOOOOOO..", "..OXXXXXXO..", "...OXXXXO...", "....OXXO....", "....OOOO....", "............", "............", "............", "............" },
            IconShape.Undershirt => new[] { "............", "...O....O...", "...OX..XO...", "..OXXOOXXO..", "..OXXXXXXO..", "..OXXXXXXO..", "..OXXXXXXO..", "..OXXXXXXO..", "..OXXXXXXO..", "..OOOOOOOO..", "............", "............" },
            IconShape.Helmet => new[] { "............", "............", "....OOOO....", "..OOXXXXOO..", ".OXXHHXXXXO.", ".OXHXXXXXXO.", "OXXXXXXXXXXO", "OOOOOOOOOOOO", "............", "............", "............", "............" },
            IconShape.FullHelmet => new[] { "...OOOOOO...", "..OXXXXXXO..", ".OXHXXXXXXO.", ".OXXXXXXXXO.", ".OOOOOOOOXO.", ".OKKKKKKOXO.", ".OKHKKKKOXO.", ".OOOOOOOOXO.", ".OXXXXXXXXO.", "..OXXXXXXO..", "...OOOOOO...", "............" },
            IconShape.Glasses => new[] { "............", "............", "............", "............", "OOOOOOOOOOOO", "OKHKO..OKHKO", ".OKO....OKO.", "............", "............", "............", "............", "............" },
            IconShape.Mask => new[] { "............", "............", "............", "O..........O", ".O.OOOOOO.O.", "..OWWWWWWO..", "..OWHWWWWO..", "..OWWWWWWO..", "...OWWWWO...", "....OOOO....", "............", "............" },
            IconShape.GasMask => new[] { "............", "...OOOOOO...", "..OXXXXXXO..", ".OXOOXXOOXO.", ".OXOKXXOKXO.", ".OXOOXXOOXO.", ".OXXXXXXXXO.", "..OXXOOXXO..", "...OODDOO...", "....ODDO....", "....OOOO....", "............" },
            IconShape.Scarf => new[] { "............", "............", "..OOOOOOOO..", ".OXXXXXXXXO.", ".OXHXXXXXXO.", "..OOOOXXXO..", "......OXXO..", "......OXXO..", "......OXDO..", "......OOOO..", "............", "............" },
            IconShape.Pad => new[] { "............", "............", "...OOOOOO...", "..OXXXXXXO..", ".OXHHXXXXXO.", ".OXHXXXXXXO.", ".OXXXXXXXXO.", ".ODXXXXXXDO.", "..OOXXXXOO..", "....OOOO....", "............", "............" },
            IconShape.Glove => new[] { "............", "...O.O.O....", "..OXOXOXO...", "..OXOXOXO.O.", "..OXXXXXXOXO", "..OXXXXXXXXO", "..OXXXXXXXO.", "..OXXXXXXO..", "...OXXXXO...", "...ODDDDO...", "...OOOOOO...", "............" },
            IconShape.Shoe => new[] { "............", "............", "............", "............", "..OOOO......", "..OXXO......", "..OXXOOOOO..", "..OXXXXXXXO.", "..OXHXXXXXXO", "..OWWWWWWWWO", "..OOOOOOOOOO", "............" },
            IconShape.Boot => new[] { "...OOOO.....", "...OXXO.....", "...OXXO.....", "...OXXO.....", "...OXXO.....", "...OXXO.....", "...OXXOOOO..", "...OXXXXXXO.", "...OXHXXXXXO", "...ODDDDDDDO", "...OOOOOOOOO", "............" },
            IconShape.Belt => new[] { "............", "............", "............", "............", "OOOOOOOOOOOO", "OXXXXOWWOXXO", "OXXXXOWKOXXO", "OOOOOOOOOOOO", "............", "............", "............", "............" },
            IconShape.Pouch => new[] { "............", "............", "..OOOOOOOO..", ".OXXXXXXXXO.", ".OXHHHHHHXO.", ".OOOOOOOOOO.", ".OXXXXXXXXO.", ".OXXXWWXXXO.", ".OXXXXXXXXO.", ".OOOOOOOOOO.", "............", "............" },
            IconShape.Flashlight => new[] { "............", "............", "........OOO.", ".OOOOOOOOWWO", ".OXXXXXXOWHO", ".OXHHHXXOWHO", ".OXXXXXXOWWO", ".OOOOOOOOWWO", "........OOO.", "............", "............", "............" },
            IconShape.Battery => new[] { "............", "....OOOO....", "...OOWWOO...", "...OXXXXO...", "...OXHXXO...", "...OXHXXO...", "...OKKKKO...", "...OKKKKO...", "...OKKKKO...", "...OKKKKO...", "...OOOOOO...", "............" },
            _ => new[] { "....OOOO....", "...O....O...", "..OOOOOOOO..", ".OXXXXXXXXO.", ".OXHXXXXXXO.", ".OOOOOOOOOO.", ".OXXXXXXXXO.", ".OXXOWWOXXO.", ".OXXOOOOXXO.", ".OXXXXXXXXO.", ".ODDDDDDDDO.", ".OOOOOOOOOO." },
        };

        static readonly string[] Heart = { "............", "..OOO..OOO..", ".OXXXOOXXXO.", "OXHXXXXXXXXO", "OXHXXXXXXXXO", "OXXXXXXXXXXO", ".OXXXXXXXXO.", "..OXXXXXXO..", "...OXXXXO...", "....OXXO....", ".....OO.....", "............" };
        static readonly string[] Hammer = { "............", "..OOOOOO....", ".OXXXXXXO...", ".OXXXXXXOO..", "..OOOODDO...", ".....ODDO...", ".....ODDO...", ".....ODDO...", ".....ODDO...", ".....ODDO...", ".....OOOO...", "............" };
        static readonly string[] MapIcon = { "............", ".OOOOOOOOOO.", ".OXXOWWOXXO.", ".OXXOWWOXXO.", ".OXHOWKOXXO.", ".OXXOWWOHXO.", ".OXXOKWOXXO.", ".OXXOWWOXXO.", ".OXXOWWOXXO.", ".OOOOOOOOOO.", "............", "............" };
        static readonly string[] Star = { ".....OO.....", "....OXXO....", "....OXXO....", "OOOOOXXOOOOO", "OXXXXXXXXXXO", ".OXXXXXXXXO.", "..OXXXXXXO..", "..OXXOOXXO..", ".OXXO..OXXO.", ".OXO....OXO.", "OOO......OOO", "............" };
    }
}
