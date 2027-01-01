using UnityEngine;

namespace ZombieSurvival.World
{
    public enum WallMat { Wood, Brick, Concrete }
    public enum FloorKind { Wood, Tile, Concrete, Rubble }

    /// <summary>原型阶段的世界贴图（代码生成）。所有贴图 96 像素 = 1 格，轴心在底部中间。</summary>
    public static class WorldArt
    {
        public const int S = 96;          // 1 格像素
        public const int WallH = 192;     // 墙体正面高度（像素）：每层 2 格高
        public const float WallHeightUnits = WallH / 96f;

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>导出素材时设为 true：忽略贴图库，强制用代码生成。</summary>
        public static bool ForceGenerate;

        static Texture2D Lib(string key)
        {
            if (ForceGenerate || string.IsNullOrEmpty(key)) return null;
            var lib = WorldArtLibrary.Instance;
            return lib != null ? lib.Get(key) : null;
        }

        static Texture2D Generate(int w, int h, System.Func<int, int, Color> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        /// <summary>优先用贴图库里名为 key 的 PNG（GameAssets/Objects/），没有就用代码生成。替换的 PNG 可以是更高分辨率，会自动缩放到同样的格数。</summary>
        static Sprite Make(string key, int w, int h, System.Func<int, int, Color> f)
        {
            var tex = Lib(key);
            if (tex == null) { tex = Generate(w, h, f); tex.name = key ?? "generated"; }
            float ppu = S * tex.width / (float)w;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), ppu, 0, SpriteMeshType.FullRect);
        }

        public static string StairsKey(bool up, Vector2Int entry)
        {
            string side = entry.y < 0 ? "S" : entry.y > 0 ? "N" : entry.x < 0 ? "W" : "E";
            return "Stairs_" + (up ? "Up_" : "Down_") + side;
        }

        /// <summary>屋顶底图（白色，由 SpriteRenderer.color 染成每栋楼自己的颜色）。</summary>
        public static Sprite RoofBase() => Roof(Color.white);

        /// <summary>素材整理用：所有可替换的世界贴图（名字, 子文件夹, 贴图），强制用代码生成。</summary>
        public static System.Collections.Generic.List<(string key, string folder, Texture2D tex)> GenerateAll()
        {
            var list = new System.Collections.Generic.List<(string, string, Texture2D)>();
            bool old = ForceGenerate;
            ForceGenerate = true;
            try
            {
                void Add(string folder, Sprite s, string key) { s.texture.name = key; list.Add((key, folder, s.texture)); }
                Add("Ground", Grass(), "Ground_Grass");
                Add("Ground", Road(false), "Ground_Road");
                Add("Ground", Road(true), "Ground_RoadDash");
                Add("Ground", Sidewalk(), "Ground_Sidewalk");
                foreach (FloorKind k in System.Enum.GetValues(typeof(FloorKind))) Add("Floors", Floor(k), "Floor_" + k);
                foreach (bool up in new[] { true, false })
                    foreach (var e in new[] { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right })
                        Add("Stairs", Stairs(up, e), StairsKey(up, e));
                Add("Roofs", RoofBase(), "Roof_Base");
                foreach (WallMat m in System.Enum.GetValues(typeof(WallMat)))
                {
                    var t = WallAtlas(m);
                    list.Add((t.name, "Walls", t));
                }
            }
            finally { ForceGenerate = old; }
            return list;
        }

        // ---------------- ground ----------------
        public static Sprite Grass() => Make("Ground_Grass", S, S, (x, y) => { float n = Hash(x / 3, y / 3, 1); return n < 0.15f ? Hex("#647e4c") : n > 0.9f ? Hex("#7c9860") : Hex("#6f8a55"); });
        public static Sprite Road(bool dash) => Make(dash ? "Ground_RoadDash" : "Ground_Road", S, S, (x, y) =>
        {
            if (dash && y >= 44 && y < 52 && x >= 16 && x < 64) return Hex("#d8cf9c");
            float n = Hash(x / 2, y / 2, 2); return n < 0.12f ? Hex("#43454b") : Hex("#4b4d54");
        });
        public static Sprite Sidewalk() => Make("Ground_Sidewalk", S, S, (x, y) => (x % 48 == 0 || y % 48 == 0) ? Hex("#8f8b83") : (Hash(x, y, 3) < 0.08f ? Hex("#a09c93") : Hex("#aaa69d")));

        // ---------------- floors ----------------
        public static Sprite Floor(FloorKind k) => Make("Floor_" + k, S, S, (x, y) =>
        {
            switch (k)
            {
                case FloorKind.Wood:
                    if (y % 16 == 0) return Hex("#7c5c3a");
                    if ((x + (y / 16) * 37) % 64 == 0) return Hex("#86643f");
                    return Hash(x, y / 16, 4) < 0.5f ? Hex("#a8824f") : Hex("#b08a56");
                case FloorKind.Tile:
                    if (x % 24 == 0 || y % 24 == 0) return Hex("#a8a397");
                    return Hex("#cdc8bb");
                case FloorKind.Rubble:
                    { float n = Hash(x / 4, y / 4, 5); return n < 0.3f ? Hex("#6a655c") : n < 0.6f ? Hex("#7d776c") : Hex("#8e877a"); }
                default:
                    if (x % 48 == 0 || y % 48 == 0) return Hex("#85837c");
                    return Hash(x, y, 6) < 0.1f ? Hex("#93918a") : Hex("#9c9a93");
            }
        });

        public static Sprite Stairs(bool up, Vector2Int entry) => Make(StairsKey(up, entry), S, S, (x, y) =>
        {
            bool vertical = entry.y != 0;
            int t = vertical ? (entry.y < 0 ? y : S - 1 - y) : (entry.x < 0 ? x : S - 1 - x);
            int step = t / 16;
            Color c = up ? Color.Lerp(Hex("#6a5640"), Hex("#c9a878"), 1f - step / 5f) : Color.Lerp(Hex("#c9a878"), Hex("#3a2e22"), 1f - step / 5f);
            if (t % 16 == 0) c *= 0.7f;
            // railings on the three closed sides
            Color rail = Hex("#2e2218"), railH = Hex("#7a5a3a");
            bool south = y < 6, north = y >= S - 6, west = x < 6, east = x >= S - 6;
            bool closedS = entry != new Vector2Int(0, -1), closedN = entry != new Vector2Int(0, 1), closedW = entry != new Vector2Int(-1, 0), closedE = entry != new Vector2Int(1, 0);
            if ((south && closedS) || (north && closedN) || (west && closedW) || (east && closedE))
                c = ((south && y == 2) || (north && y == S - 3) || (west && x == 2) || (east && x == S - 3)) ? railH : rail;
            // arrow pointing into the stairs
            int ax = x - 48, ay = y - 48;
            Vector2 dir = -(Vector2)entry;
            float along = ax * dir.x + ay * dir.y, side = Mathf.Abs(ax * dir.y - ay * dir.x);
            if (along > -12 && along < 12 && side <= (12 - along) / 2f && side < 10) c = Color.Lerp(c, up ? Color.white : Hex("#ffcc66"), 0.6f);
            c.a = 1f; return c;
        });

        // ---------------- walls (96 x 160: bottom 64 = front face, top 96 = top face) ----------------
        public static Sprite Wall(WallMat m, bool window)
        {
            Color top, front, line;
            switch (m)
            {
                case WallMat.Wood: top = Hex("#8a6a48"); front = Hex("#6e5236"); line = Hex("#4e3a26"); break;
                case WallMat.Brick: top = Hex("#a06450"); front = Hex("#8a4a3a"); line = Hex("#c8b8a8"); break;
                default: top = Hex("#b2b1ab"); front = Hex("#8f8e89"); line = Hex("#74736e"); break;
            }
            Color outline = Hex("#2a2420");
            return Make(null, S, S + WallH, (x, y) =>
            {
                if (y >= WallH)
                {
                    int ty = y - WallH;
                    if (ty >= S - 3 || x < 3 || x >= S - 3) return top * 0.78f;
                    return Hash(x / 6, ty / 6, 7) < 0.1f ? top * 0.95f : top;
                }
                if (y >= WallH - 3) return top * 0.6f;
                Color c = front;
                switch (m)
                {
                    case WallMat.Wood: if (x % 16 == 0) c = line; break;
                    case WallMat.Brick:
                        { int row = y / 12; if (y % 12 == 0 || (x + (row % 2) * 12) % 24 == 0) c = line; break; }
                    default: if (x % 48 == 0 || y == WallH / 2) c = line; break;
                }
                if (window && x >= 18 && x < 78 && y >= WallH * 30 / 100 && y < WallH * 85 / 100)
                {
                    int wy0 = WallH * 30 / 100, wy1 = WallH * 85 / 100 - 1;
                    c = (x == 18 || x == 77 || y == wy0 || y == wy1 || y == (wy0 + wy1) / 2) ? Hex("#d9d4c8") : Hex("#7fb2c8");
                    if (x - (y - wy0) > 20 && x - (y - wy0) < 30) c = Hex("#c8e6f0");
                }
                if (y == 0) c = outline;
                return c;
            });
        }

        public static Sprite Roof(Color baseColor) => Make(baseColor == Color.white ? "Roof_Base" : null, S, S, (x, y) =>
        {
            Color c = baseColor;
            if ((y % 16) == 0) c *= 0.75f;
            else if (((x + (y / 16) * 24) % 48) == 0) c *= 0.85f;
            return c;
        });

        public static Sprite Square(Color c, int size) => Make(null, size, size, (x, y) => c);

        /// <summary>
        /// 等距视角的墙块贴图集（288 × 192）：
        /// [0, 96) 普通墙侧面（一层高），[96, 192) 带窗户的侧面，[192, 288) × [0, 96) 墙顶。
        /// </summary>
        public static Texture2D WallAtlas(WallMat m)
        {
            var libTex = Lib("Wall_" + m);
            if (libTex != null) return libTex;
            Color top, front, line;
            switch (m)
            {
                case WallMat.Wood: top = Hex("#8a6a48"); front = Hex("#6e5236"); line = Hex("#4e3a26"); break;
                case WallMat.Brick: top = Hex("#a06450"); front = Hex("#8a4a3a"); line = Hex("#c8b8a8"); break;
                default: top = Hex("#b2b1ab"); front = Hex("#8f8e89"); line = Hex("#74736e"); break;
            }
            Color outline = Hex("#2a2420");
            int w = S * 3, h = WallH;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int seg = x / S, lx = x % S;
                    Color c;
                    if (seg == 2)
                    {
                        if (y >= S) c = top;
                        else if (y < 3 || y >= S - 3 || lx < 3 || lx >= S - 3) c = top * 0.78f;
                        else c = Hash(lx / 6, y / 6, 7) < 0.1f ? top * 0.95f : top;
                    }
                    else
                    {
                        c = front;
                        switch (m)
                        {
                            case WallMat.Wood: if (lx % 16 == 0) c = line; break;
                            case WallMat.Brick: { int row = y / 12; if (y % 12 == 0 || (lx + (row % 2) * 12) % 24 == 0) c = line; break; }
                            default: if (lx % 48 == 0 || y == WallH / 2) c = line; break;
                        }
                        if (seg == 1 && lx >= 18 && lx < 78 && y >= WallH * 30 / 100 && y < WallH * 85 / 100)
                        {
                            int wy0 = WallH * 30 / 100, wy1 = WallH * 85 / 100 - 1;
                            c = (lx == 18 || lx == 77 || y == wy0 || y == wy1 || y == (wy0 + wy1) / 2) ? Hex("#d9d4c8") : Hex("#7fb2c8");
                            if (lx - (y - wy0) > 20 && lx - (y - wy0) < 30) c = Hex("#c8e6f0");
                        }
                        if (y >= WallH - 3) c = top * 0.6f;
                        if (y < 2) c = outline;
                    }
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            tex.name = "Wall_" + m;
            return tex;
        }
    }
}
