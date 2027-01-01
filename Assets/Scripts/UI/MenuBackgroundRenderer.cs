using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 主界面背景：用代码实时绘制的像素风城市远景（从山上俯视城市）。
    /// 场景 0：夜晚、城市完好但一片混乱（警灯、火光、烟）
    /// 场景 1：白天、城市破败
    /// 场景 2：下雪、城市被雪覆盖
    /// 场景 3：太阳变大、草地枯死
    /// 播放顺序：0 → 1 → 2 → 3 → 1 → 2 → 3 ...，场景之间用"太阳落下 → 太阳升起"过渡。
    /// 所有场景使用同一套建筑布局（同一个随机种子），只改变外观。
    /// </summary>
    public class MenuBackgroundRenderer
    {
        public const int W = 384, H = 216;
        const int Horizon = 96;

        public float HoldTime = 6f;
        public float TransitionTime = 4f;
        public readonly Texture2D Texture;

        readonly Color[] _frame = new Color[W * H];
        readonly Color32[] _out = new Color32[W * H];
        readonly Color[][] _layer = new Color[4][];
        readonly Color[] _emis = new Color[W * H];
        readonly byte[] _emisGroup = new byte[W * H];

        struct Bld { public int x, w, bl, h, rd, sd, colorIdx, seed; public float s, k; }
        struct Park { public float cx, cy, rx, ry; }
        struct Fire { public float x, y, s; }
        struct Siren { public float y, x0, speed, s; public bool still; }

        readonly List<Bld> _blds = new List<Bld>();
        readonly List<Park> _parks = new List<Park>();
        readonly List<Vector3Int> _roads = new List<Vector3Int>(); // y, height, rowIndex
        readonly List<Fire> _fires = new List<Fire>();
        readonly List<Fire> _smolder = new List<Fire>();
        readonly List<Siren> _sirens = new List<Siren>();
        readonly List<Vector2> _stars = new List<Vector2>();
        readonly List<Vector2> _trees = new List<Vector2>();

        class Pal
        {
            public Color skyTop, skyBottom, mountain, mountainLow, ground, groundAlt, road, roadMark, park, ridge, ridgeAlt, tree, haze, dayAmb;
            public float light, sunY, sunR;
        }
        readonly Pal[] _pal = new Pal[4];

        static readonly Color[] IntactColors =
        {
            Hex("#8fa3c0"), Hex("#a7b2c4"), Hex("#7d8ca8"), Hex("#b5b9c2"), Hex("#93a4b0"), Hex("#c2b29a"), Hex("#9aa8a0")
        };

        public MenuBackgroundRenderer()
        {
            Texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MenuBackground" };
            BuildPalettes();
            Generate();
            for (int st = 0; st < 4; st++) _layer[st] = BakeLayer(st);
            Render(0f);
        }

        // ------------------------------------------------------------------ palettes
        void BuildPalettes()
        {
            _pal[0] = new Pal
            {
                skyTop = Hex("#060918"), skyBottom = Hex("#4a1c2a"), mountain = Hex("#6f86a6"), mountainLow = Hex("#5a6f8e"),
                ground = Hex("#8a8d8f"), groundAlt = Hex("#7e8284"), road = Hex("#4a4d55"), roadMark = Hex("#d8d0a0"), park = Hex("#4f8a3e"),
                ridge = Hex("#3f6b36"), ridgeAlt = Hex("#35592e"), tree = Hex("#2c5229"), haze = Hex("#2a2440"),
                dayAmb = new Color(0.30f, 0.30f, 0.50f), light = 0.16f, sunY = 130f, sunR = 9f
            };
            _pal[1] = new Pal
            {
                skyTop = Hex("#6f9cc4"), skyBottom = Hex("#dccbaa"), mountain = Hex("#8193ab"), mountainLow = Hex("#8d9aa6"),
                ground = Hex("#7d7a70"), groundAlt = Hex("#6f7a4f"), road = Hex("#5c5a54"), roadMark = Hex("#7a766a"), park = Hex("#5f7d3a"),
                ridge = Hex("#4b7536"), ridgeAlt = Hex("#3f652e"), tree = Hex("#2f5a2c"), haze = Hex("#c9c3b0"),
                dayAmb = new Color(1.0f, 0.97f, 0.92f), light = 1f, sunY = 34f, sunR = 9f
            };
            _pal[2] = new Pal
            {
                skyTop = Hex("#9aa6b4"), skyBottom = Hex("#dde2e8"), mountain = Hex("#dfe5ec"), mountainLow = Hex("#b9c3cf"),
                ground = Hex("#e9eef2"), groundAlt = Hex("#d3dae2"), road = Hex("#c9d0d8"), roadMark = Hex("#aab2bc"), park = Hex("#eef2f6"),
                ridge = Hex("#f1f4f7"), ridgeAlt = Hex("#d9dfe6"), tree = Hex("#3a4a3c"), haze = Hex("#d6dbe2"),
                dayAmb = new Color(0.90f, 0.95f, 1.05f), light = 0.85f, sunY = 40f, sunR = 8f
            };
            _pal[3] = new Pal
            {
                skyTop = Hex("#e8c27e"), skyBottom = Hex("#fff0cf"), mountain = Hex("#c4a07a"), mountainLow = Hex("#b8956b"),
                ground = Hex("#a8977a"), groundAlt = Hex("#b59f72"), road = Hex("#8a7d68"), roadMark = Hex("#9d8f76"), park = Hex("#b39a62"),
                ridge = Hex("#8a6a3e"), ridgeAlt = Hex("#a5824f"), tree = Hex("#5a4128"), haze = Hex("#f0dcae"),
                dayAmb = new Color(1.10f, 1.0f, 0.82f), light = 1f, sunY = 44f, sunR = 30f
            };
        }

        // ------------------------------------------------------------------ layout generation (shared by all scenes)
        void Generate()
        {
            var rng = new System.Random(20261219);
            const int rows = 7;
            for (int r = 0; r < rows; r++)
            {
                float k = r / (rows - 1f);
                float s = Mathf.Lerp(0.42f, 1f, k);
                int bl = Mathf.RoundToInt(Mathf.Lerp(106f, 182f, k * 0.55f + k * k * 0.45f));
                int roadH = Mathf.Max(1, Mathf.RoundToInt(3f * s));
                _roads.Add(new Vector3Int(bl + 1, roadH, r));

                int x = -rng.Next(0, 12);
                while (x < W + 6)
                {
                    int w = Mathf.Max(3, Mathf.RoundToInt(rng.Next(7, 19) * s));
                    float down = Mathf.Exp(-Mathf.Pow((x + w * 0.5f - 205f) / 80f, 2f));
                    int h = Mathf.RoundToInt(rng.Next(6, 20) * s * (1f + 2.8f * down * (1.1f - 0.5f * k)));
                    h = Mathf.Clamp(h, 3, Mathf.RoundToInt(62f * s));
                    _blds.Add(new Bld
                    {
                        x = x, w = w, bl = bl, h = h, s = s, k = k,
                        rd = Mathf.Max(1, Mathf.RoundToInt(3f * s)), sd = Mathf.Max(1, Mathf.RoundToInt(2f * s)),
                        colorIdx = rng.Next(IntactColors.Length), seed = rng.Next()
                    });
                    int gap = rng.NextDouble() < 0.3 ? Mathf.Max(1, Mathf.RoundToInt(rng.Next(2, 5) * s)) : 1;
                    if (rng.NextDouble() < 0.08) gap += Mathf.RoundToInt(7f * s);
                    x += w + gap;
                }
            }
            for (int i = 0; i < 14; i++)
                _parks.Add(new Park { cx = rng.Next(0, W), cy = rng.Next(Horizon + 4, 186), rx = rng.Next(6, 22), ry = rng.Next(2, 6) });

            // fires (scene 0) and smouldering smoke (scene 1)
            for (int i = 0; i < 14; i++)
            {
                var b = _blds[rng.Next(_blds.Count / 4, _blds.Count)];
                _fires.Add(new Fire { x = b.x + rng.Next(0, b.w), y = b.bl - rng.Next(0, Mathf.Max(1, b.h / 2)), s = b.s });
            }
            for (int i = 0; i < 4; i++)
            {
                var b = _blds[rng.Next(_blds.Count / 3, _blds.Count)];
                _smolder.Add(new Fire { x = b.x + b.w / 2f, y = b.bl - b.h * 0.3f, s = b.s });
            }
            // police cars
            for (int i = 0; i < 18; i++)
            {
                var rd = _roads[rng.Next(1, _roads.Count)];
                float s = Mathf.Lerp(0.42f, 1f, rd.z / (rows - 1f));
                bool still = i % 3 == 0;
                _sirens.Add(new Siren { y = rd.x + rd.y * 0.5f, x0 = rng.Next(0, W), speed = still ? 0f : (rng.NextDouble() < 0.5 ? -1f : 1f) * rng.Next(14, 34) * s, s = s, still = still });
            }
            for (int i = 0; i < 90; i++) _stars.Add(new Vector2(rng.Next(0, W), rng.Next(0, 70)));
            foreach (var tx in new[] { 8, 20, 33, 47, 61, 352, 364, 377 }) _trees.Add(new Vector2(tx, rng.Next(14, 24)));
        }

        static int RidgeTop(int x)
        {
            return Mathf.RoundToInt(184f + 5f * Mathf.Sin(x * 0.031f) + 3f * Mathf.Sin(x * 0.093f + 1f)
                                    - 30f * Mathf.Exp(-Mathf.Pow((x - 30f) / 72f, 2f)) - 14f * Mathf.Exp(-Mathf.Pow((x - 372f) / 40f, 2f)));
        }

        static int MountainTop(int x)
        {
            return Mathf.RoundToInt(80f + 7f * Mathf.Sin(x * 0.013f + 1f) + 4f * Mathf.Sin(x * 0.041f) + 2f * Mathf.Sin(x * 0.11f + 2f));
        }

        // ------------------------------------------------------------------ bake static layer per scene
        Color[] BakeLayer(int st)
        {
            var L = new Color[W * H];
            var p = _pal[st];
            bool ruined = st > 0;

            // far mountains
            for (int x = 0; x < W; x++)
            {
                int top = MountainTop(x);
                for (int y = top; y < Horizon; y++)
                {
                    float t = (y - top) / (float)(Horizon - top);
                    Color c = Color.Lerp(p.mountain, p.mountainLow, t);
                    if (st == 2 && y - top > 3 + (int)(Hash(x, 0, 3) * 3)) c = Color.Lerp(c, Hex("#aab4c2"), 0.5f);
                    if (y == top) c *= 1.08f;
                    L[y * W + x] = Op(Color.Lerp(c, p.haze, 0.35f));
                }
            }
            // city ground
            for (int y = Horizon; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float n = Hash(x, y, 11);
                    Color c = n < 0.5f ? p.ground : p.groundAlt;
                    if (st == 1 && Hash(x, y, 12) < 0.25f) c = p.park;
                    float k = Mathf.Clamp01((y - Horizon) / 90f);
                    L[y * W + x] = Op(Color.Lerp(c, p.haze, (1f - k) * 0.4f));
                }
            foreach (var pk in _parks)
                for (int y = (int)(pk.cy - pk.ry); y <= pk.cy + pk.ry; y++)
                    for (int x = (int)(pk.cx - pk.rx); x <= pk.cx + pk.rx; x++)
                    {
                        if (x < 0 || x >= W || y < Horizon || y >= H) continue;
                        float dx = (x - pk.cx) / pk.rx, dy = (y - pk.cy) / pk.ry;
                        if (dx * dx + dy * dy > 1f) continue;
                        Color c = p.park * (Hash(x, y, 13) < 0.3f ? 0.9f : 1f);
                        L[y * W + x] = Op(c);
                    }
            // roads
            foreach (var rd in _roads)
                for (int y = rd.x; y < rd.x + rd.y && y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        Color c = p.road;
                        if (st == 0 && rd.y >= 2 && y == rd.x + rd.y / 2 && (x / 4) % 2 == 0) c = p.roadMark;
                        if (ruined && Hash(x, y, 14) < 0.08f) c *= 0.8f;
                        if (st == 2 && Hash(x, y, 15) < 0.12f) c = p.roadMark;
                        L[y * W + x] = Op(c);
                    }
            // buildings, back rows first
            foreach (var b in _blds) DrawBuilding(L, b, st);
            // foreground ridge + trees
            for (int x = 0; x < W; x++)
            {
                int top = RidgeTop(x);
                for (int y = Mathf.Max(0, top); y < H; y++)
                {
                    float n = Hash(x, y, 21);
                    Color c = n < 0.55f ? p.ridge : p.ridgeAlt;
                    if (y == top) c *= st == 2 ? 0.92f : 1.15f;
                    if (Hash(x / 3, y / 2, 22) < 0.05f) c = st == 2 ? Hex("#8f959c") : Hex("#5a5a58");
                    L[y * W + x] = Op(c);
                    if (st == 0) _emis[y * W + x] = Color.clear;
                }
            }
            foreach (var t in _trees) DrawTree(L, (int)t.x, RidgeTop((int)t.x), (int)t.y, st);
            return L;
        }

        void DrawBuilding(Color[] L, Bld b, int st)
        {
            var p = _pal[st];
            var r = new System.Random(b.seed);
            bool ruined = st > 0;
            bool collapsed = r.NextDouble() < 0.12;
            float cut = r.NextDouble() < 0.55 ? (float)r.NextDouble() * 0.3f : 0f;
            bool leftLow = r.NextDouble() < 0.5;
            int hEff = ruined && collapsed ? Mathf.Max(2, Mathf.RoundToInt(b.h * 0.3f)) : b.h;

            Color face = IntactColors[b.colorIdx];
            if (ruined) face = Color.Lerp(face, Hex("#7a7062"), 0.5f) * 0.88f;
            if (st == 2) face = Color.Lerp(face, Hex("#8f98a4"), 0.25f);
            if (st == 3) face = Color.Lerp(face, Hex("#c2a985"), 0.35f);
            Color roof = face * 1.18f, side = face * 0.7f;
            float haze = (1f - b.k) * 0.45f;
            int stepX = b.s > 0.7f ? 3 : 2, stepY = b.s > 0.7f ? 3 : 2;

            for (int cx = 0; cx < b.w; cx++)
            {
                int X = b.x + cx;
                if (X < 0 || X >= W) continue;
                float f = leftLow ? 1f - cx / (float)b.w : cx / (float)b.w;
                int jag = 0;
                if (ruined) jag = collapsed ? r.Next(0, 2) : Mathf.RoundToInt(cut * hEff * f * f / 2f) * 2 + (r.NextDouble() < 0.3 ? 1 : 0);
                int top = b.bl - hEff + jag;
                int start = ruined ? top : top - b.rd;
                bool isSide = cx >= b.w - b.sd;
                for (int y = start; y <= b.bl; y++)
                {
                    if (y < 0 || y >= H) continue;
                    Color c = (!ruined && y < top) ? roof : (isSide ? side : face);
                    if (y == start) c *= ruined ? 0.6f : 0.82f;
                    if (ruined && Hash(X, y, 31) < 0.14f) c *= 0.82f;

                    int wy = y - top;
                    bool window = !isSide && cx >= 1 && wy >= 2 && y <= b.bl - 2 && (cx - 1) % stepX == 0 && (wy - 2) % stepY == 0;
                    int idx = y * W + X;
                    if (st == 0) _emis[idx] = Color.clear;
                    if (window)
                    {
                        if (st == 0)
                        {
                            c = Hex("#1b2232");
                            float hv = Hash(X, y, 41);
                            if (hv < 0.55f)
                            {
                                _emis[idx] = hv < 0.4f ? Hex("#ffcf7a") : Hex("#9fd4ff");
                                _emisGroup[idx] = (byte)(Hash(X, y, 42) * 8f);
                            }
                        }
                        else c = Hash(X, y, 43) < 0.5f ? (st == 3 ? face * 0.6f : Hex("#24221f")) : face * (st == 3 ? 0.78f : 0.55f);
                    }
                    if (st == 1 && wy > hEff * 0.35f && Hash(X, y, 51) < 0.08f) c = Hex("#4f6b3a");   // vines
                    if (st == 3 && wy > hEff * 0.5f && Hash(X, y, 51) < 0.04f) c = Hex("#7a5e3a");   // dead vines
                    if (st == 2 && y <= start + (b.s > 0.7f ? 1 : 0)) c = Hex("#f2f6fa");           // snow on roofs
                    L[idx] = Op(Color.Lerp(c, p.haze, haze));
                }
                if (ruined && collapsed)
                    for (int k = 0; k < 2; k++)
                    {
                        int rx = X + r.Next(-1, 2), ry = b.bl - r.Next(0, 2);
                        if (rx >= 0 && rx < W && ry >= 0 && ry < H) L[ry * W + rx] = Op(Color.Lerp(face * 0.75f, p.haze, haze));
                    }
            }
        }

        void DrawTree(Color[] L, int x, int baseY, int h, int st)
        {
            var p = _pal[st];
            Color trunk = Hex("#3b2a1e");
            for (int y = baseY - h; y <= baseY; y++)
            {
                int dy = y - (baseY - h);
                if (st == 3)
                {
                    Set(L, x, y, trunk);
                    if (dy > 3 && dy % 4 == 0) { Set(L, x - 1 - dy / 8, y - 1, trunk); Set(L, x + 1 + dy / 8, y - 1, trunk); }
                    continue;
                }
                int half = Mathf.Max(0, (dy * 5) / Mathf.Max(1, h) - (dy % 4 == 0 ? 1 : 0));
                for (int dx = -half; dx <= half; dx++)
                {
                    Color c = p.tree * (dx < 0 ? 1.12f : 0.9f);
                    if (st == 2 && (dy % 4 == 1 || Hash(x + dx, y, 61) < 0.35f)) c = Hex("#eef2f6");
                    Set(L, x + dx, y, c);
                }
                if (dy > h - 3) Set(L, x, y, trunk);
            }
        }

        // ------------------------------------------------------------------ timeline
        public static int SceneOfSegment(int seg) => seg == 0 ? 0 : 1 + (seg - 1) % 3;

        public void Evaluate(float time, out int from, out int to, out float p)
        {
            float segLen = HoldTime + TransitionTime;
            int seg = Mathf.FloorToInt(time / segLen);
            float local = time - seg * segLen;
            from = SceneOfSegment(seg);
            to = SceneOfSegment(seg + 1);
            p = local < HoldTime ? 0f : (local - HoldTime) / TransitionTime;
        }

        // ------------------------------------------------------------------ per-frame render
        public void Render(float time)
        {
            Evaluate(time, out int a, out int b, out float p);
            int st; float light, sunY, sunR;
            const float hidden = 132f, darkLight = 0.03f;
            if (p <= 0f) { st = a; light = _pal[a].light; sunY = _pal[a].sunY; sunR = _pal[a].sunR; }
            else if (p < 0.5f)
            {
                float q = Smooth(p / 0.5f); st = a;
                light = Mathf.Lerp(_pal[a].light, darkLight, q); sunY = Mathf.Lerp(_pal[a].sunY, hidden, q); sunR = _pal[a].sunR;
            }
            else
            {
                float q = Smooth((p - 0.5f) / 0.5f); st = b;
                light = Mathf.Lerp(darkLight, _pal[b].light, q); sunY = Mathf.Lerp(hidden, _pal[b].sunY, q); sunR = _pal[b].sunR;
            }
            var pal = _pal[st];
            float dusk = p > 0f ? Mathf.Clamp01(1f - Mathf.Abs(sunY - 92f) / 26f) : 0f;
            float dayK = Mathf.Clamp01(light);

            // sky
            Color nightTop = Hex("#05071a"), nightBottom = st == 0 ? Hex("#4a1c2a") : Hex("#1a1a34");
            for (int y = 0; y < H; y++)
            {
                float t = Mathf.Clamp01(y / (float)Horizon);
                Color day = Color.Lerp(pal.skyTop, pal.skyBottom, t);
                Color night = Color.Lerp(nightTop, nightBottom, t);
                Color c = Color.Lerp(night, day, st == 0 ? 0f : dayK);
                c += new Color(1f, 0.42f, 0.18f) * (dusk * t * t * 0.75f);
                if (st == 0) c += new Color(0.5f, 0.08f, 0.08f) * (t * t * 0.18f * (0.8f + 0.2f * Mathf.Sin(time * 3f)));
                for (int x = 0; x < W; x++) _frame[y * W + x] = c;
            }
            float starA = Mathf.Clamp01((0.35f - (st == 0 ? 0.12f : dayK)) / 0.35f);
            if (starA > 0f)
                for (int i = 0; i < _stars.Count; i++)
                {
                    float tw = 0.6f + 0.4f * Mathf.Sin(time * (1.5f + i % 5) + i);
                    int idx = (int)_stars[i].y * W + (int)_stars[i].x;
                    _frame[idx] = Color.Lerp(_frame[idx], Color.white, starA * tw * (st == 0 ? 0.5f : 0.9f));
                }
            DrawSun(270f, sunY, sunR, st);

            // static layer with lighting
            Color amb = Color.Lerp(new Color(0.22f, 0.24f, 0.42f), pal.dayAmb, st == 0 ? 1f : dayK);
            if (st == 0) amb *= Mathf.Lerp(0.5f, 1f, light / Mathf.Max(0.001f, pal.light));
            amb += new Color(0.35f, 0.12f, 0f) * dusk;
            if (st == 0) amb += new Color(0.06f, 0f, 0f) * (0.5f + 0.5f * Mathf.Sin(time * 6f));
            var L = _layer[st];
            for (int y = 0; y < H; y++)
            {
                int shift = 0;
                if (st == 3 && y > Horizon - 20 && y < 180) shift = Mathf.RoundToInt(Mathf.Sin(y * 0.5f + time * 4f) * 0.9f);
                for (int x = 0; x < W; x++)
                {
                    int sx = Mathf.Clamp(x + shift, 0, W - 1);
                    Color c = L[y * W + sx];
                    if (c.a <= 0f) continue;
                    _frame[y * W + x] = new Color(c.r * amb.r, c.g * amb.g, c.b * amb.b, 1f);
                }
            }

            // emissive windows (scene 0 only, fade with daylight)
            if (st == 0)
            {
                float nightK = 1f - Mathf.Clamp01(light / 0.5f) * 0.5f;
                for (int i = 0; i < _emis.Length; i++)
                {
                    Color e = _emis[i];
                    if (e.a <= 0f) continue;
                    int g = _emisGroup[i];
                    float fl = 0.75f + 0.25f * Mathf.Sin(time * (1.3f + g * 0.6f) + g * 2f);
                    if (g == 7 && Mathf.Sin(time * 4.3f) < 0f) fl *= 0.15f;
                    _frame[i] += e * (fl * nightK * 0.9f);
                }
                for (int i = 0; i < _fires.Count; i++) DrawFire(_fires[i], time, i);
                for (int i = 0; i < _fires.Count; i += 2) DrawSmoke(_fires[i], time, i, true);
                for (int i = 0; i < _sirens.Count; i++) DrawSiren(_sirens[i], time, i);
            }
            if (st == 1) for (int i = 0; i < _smolder.Count; i++) DrawSmoke(_smolder[i], time, i, false);
            if (st == 2) DrawSnow(time);
            if (st == 3) DrawDust(time);

            for (int y = 0; y < H; y++)
            {
                int dst = (H - 1 - y) * W, src = y * W;
                for (int x = 0; x < W; x++)
                {
                    Color c = _frame[src + x];
                    _out[dst + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);
                }
            }
            Texture.SetPixels32(_out);
            Texture.Apply(false);
        }

        void DrawSun(float cx, float cy, float r, int st)
        {
            if (cy - r * 2.5f > Horizon + 4) return;
            float low = Mathf.Clamp01((cy - 40f) / 60f);
            Color core = Color.Lerp(st == 3 ? Hex("#fffbe8") : Hex("#fff3c4"), Hex("#ff7a3a"), low);
            Color halo = Color.Lerp(Hex("#ffe9a0"), Hex("#ff5a28"), low);
            float R2 = r * (st == 3 ? 3.2f : 2.4f);
            for (int y = Mathf.Max(0, (int)(cy - R2)); y <= Mathf.Min(H - 1, (int)(cy + R2)); y++)
                for (int x = Mathf.Max(0, (int)(cx - R2)); x <= Mathf.Min(W - 1, (int)(cx + R2)); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    int i = y * W + x;
                    if (d <= r) _frame[i] = st == 2 ? Color.Lerp(_frame[i], core, 0.3f) : core;
                    else
                    {
                        float k = 1f - (d - r) / (R2 - r);
                        if (k > 0f) _frame[i] += halo * (k * k * (st == 3 ? 0.55f : st == 2 ? 0.12f : 0.35f));
                    }
                }
        }

        void DrawFire(Fire f, float time, int i)
        {
            if (f.y >= RidgeTop((int)f.x) - 1) return;
            float fl = 0.75f + 0.25f * Mathf.Sin(time * 9f + i) * Mathf.Sin(time * 13.7f + i * 2.1f);
            float R = (5f + 11f * f.s) * fl;
            Glow(f.x, f.y, R, new Color(1f, 0.42f, 0.08f), 0.85f);
            int fh = Mathf.RoundToInt((3f + 5f * f.s) * fl);
            int q = Mathf.FloorToInt(time * 10f);
            for (int dy = 0; dy < fh; dy++)
            {
                int half = Mathf.Max(0, Mathf.RoundToInt((fh - dy) * 0.35f * (1f + f.s)));
                for (int dx = -half; dx <= half; dx++)
                {
                    if (Hash((int)f.x + dx, dy, q + i * 7) < 0.35f) continue;
                    Color c = dy < fh / 3 ? Hex("#fff1a8") : (dy < fh * 2 / 3 ? Hex("#ffae3a") : Hex("#e2481c"));
                    Add((int)f.x + dx, (int)f.y - dy, c, true);
                }
            }
        }

        void DrawSmoke(Fire f, float time, int i, bool night)
        {
            const int n = 7;
            for (int j = 0; j < n; j++)
            {
                float age = Mathf.Repeat(time * 0.11f + j / (float)n + i * 0.13f, 1f);
                float x = f.x + age * 34f * f.s + Mathf.Sin(age * 6f + j) * 2f;
                float y = f.y - age * 60f * f.s - 2f;
                float rad = 1.5f + age * 6f * f.s;
                float a = (1f - age) * (night ? 0.5f : 0.4f);
                Color c = night ? Color.Lerp(Hex("#5a2a20"), Hex("#1c1c22"), age) : Color.Lerp(Hex("#4a4744"), Hex("#9a9690"), age);
                for (int yy = (int)(y - rad); yy <= y + rad; yy++)
                    for (int xx = (int)(x - rad); xx <= x + rad; xx++)
                    {
                        if (xx < 0 || xx >= W || yy < 0 || yy >= H) continue;
                        float d = ((xx - x) * (xx - x) + (yy - y) * (yy - y)) / (rad * rad);
                        if (d > 1f) continue;
                        int idx = yy * W + xx;
                        _frame[idx] = Color.Lerp(_frame[idx], c, a * (1f - d * 0.5f));
                    }
            }
        }

        void DrawSiren(Siren s, float time, int i)
        {
            float x = s.still ? s.x0 : Mathf.Repeat(s.x0 + s.speed * time, W + 40f) - 20f;
            if (s.y >= RidgeTop(Mathf.Clamp((int)x, 0, W - 1)) - 1) return;
            bool red = Mathf.Repeat(time * 2.6f + i * 0.37f, 1f) < 0.5f;
            Color c = red ? new Color(1f, 0.12f, 0.1f) : new Color(0.15f, 0.35f, 1f);
            float R = 4f + 9f * s.s;
            Glow(x, s.y, R, c, red ? 0.9f : 0.7f);
            Add((int)x, (int)s.y, Color.white, true);
            Add((int)x + 1, (int)s.y, c, true);
        }

        void DrawSnow(float time)
        {
            for (int i = 0; i < 420; i++)
            {
                float sp = 10f + Hash(i, 1, 71) * 22f;
                float x = Mathf.Repeat(Hash(i, 2, 72) * W + time * 6f + Mathf.Sin(time * 1.3f + i) * 3f, W);
                float y = Mathf.Repeat(Hash(i, 3, 73) * H + time * sp, H);
                int idx = (int)y * W + (int)x;
                _frame[idx] = Color.Lerp(_frame[idx], Color.white, 0.85f);
                if (sp > 26f && x + 1 < W) _frame[idx + 1] = Color.Lerp(_frame[idx + 1], Color.white, 0.6f);
            }
        }

        void DrawDust(float time)
        {
            for (int i = 0; i < 90; i++)
            {
                float x = Mathf.Repeat(Hash(i, 4, 81) * W + time * (4f + Hash(i, 5, 82) * 8f), W);
                float y = Mathf.Repeat(Hash(i, 6, 83) * H + Mathf.Sin(time * 0.7f + i) * 4f, H);
                int idx = (int)y * W + (int)x;
                _frame[idx] = Color.Lerp(_frame[idx], new Color(1f, 0.92f, 0.72f), 0.35f);
            }
        }

        void Glow(float cx, float cy, float R, Color c, float strength)
        {
            for (int y = Mathf.Max(0, (int)(cy - R)); y <= Mathf.Min(H - 1, (int)(cy + R)); y++)
                for (int x = Mathf.Max(0, (int)(cx - R)); x <= Mathf.Min(W - 1, (int)(cx + R)); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / R;
                    if (d >= 1f) continue;
                    float k = (1f - d) * (1f - d);
                    // quantise glow into a few steps for a pixel-art look
                    k = Mathf.Floor(k * 4f) / 4f;
                    _frame[y * W + x] += c * (k * strength);
                }
        }

        void Add(int x, int y, Color c, bool replace)
        {
            if (x < 0 || x >= W || y < 0 || y >= H) return;
            if (replace) _frame[y * W + x] = c; else _frame[y * W + x] += c;
        }

        void Set(Color[] L, int x, int y, Color c)
        {
            if (x < 0 || x >= W || y < 0 || y >= H) return;
            L[y * W + x] = Op(c);
            _emis[y * W + x] = Color.clear;
        }

        static Color Op(Color c) { c.a = 1f; return c; }
        static float Smooth(float t) => t * t * (3f - 2f * t);

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
