using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 玩家视野：以鼠标指针方向为中心，左右各 45°（共 90°），被墙挡住的地方看不到（窗户能看穿）。
    /// 身边很近的一圈（nearRadius）总能感知到。视野外的区域盖一层暗色迷雾，视野外的丧尸会被隐藏。
    /// 夜晚 / 手电筒 / 天赋以后通过修改 fov 和 range 来实现。
    /// </summary>
    public class PlayerVision : MonoBehaviour
    {
        public static PlayerVision Instance { get; private set; }

        [Header("视野")]
        public float fov = 90f;
        public float range = 40f;
        [Tooltip("夜里没有手电筒时能看多远")]
        public float nightRange = 3.5f;
        /// <summary>当前实际视野距离（白天 = range，夜里 = 手电筒照明距离或 nightRange）。</summary>
        public float EffectiveRange { get; private set; } = 40f;
        float _lightRange;
        public float nearRadius = 1.3f;

        [Header("迷雾")]
        [Tooltip("去过但当前看不到的地方（记忆区域）的暗度")]
        [Range(0f, 1f)] public float darkness = 0.5f;
        public int texelsPerUnit = 6;
        const int Margin = 14;
        const int MemTpu = 4;
        int _tpu;

        // explored memory: one grid per floor
        readonly System.Collections.Generic.Dictionary<int, bool[]> _explored = new System.Collections.Generic.Dictionary<int, bool[]>();
        int _ew, _eh;
        bool[,] _wallAny;

        public Vector2 Eye { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.right;
        public Vector2 MouseWorld { get; private set; }

        FloorAgent _agent;
        Texture2D _tex;
        Color32[] _px;
        int _tw, _th;
        bool[,] _block;
        int _blockLevel = -1;
        float _blockT;

        void Awake()
        {
            Instance = this;
            _agent = GetComponent<FloorAgent>();
        }

        void OnDestroy() { Shader.SetGlobalFloat("_IsoFogOn", 0f); }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            int level = _agent != null ? _agent.level : 0;
            Eye = transform.position;
            MouseWorld = IsoView.MouseOnPlane(cam, IsoView.LevelZ(level));
            var d = MouseWorld - Eye;
            if (d.sqrMagnitude > 0.01f) AimDir = d.normalized;

            var light = ZombieSurvival.Items.PlayerInventory.Instance != null ? ZombieSurvival.Items.PlayerInventory.Instance.ActiveLight : null;
            _lightRange = light != null ? light.def.lightRange * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(light.charge * 4f)) : 0f;
            EffectiveRange = Mathf.Lerp(range, Mathf.Max(nightRange, _lightRange), DayNight.Night01);
            _blockT -= Time.deltaTime;
            if (_block == null || level != _blockLevel || _blockT <= 0f) RebuildBlockGrid(level);
            UpdateFog(cam);
        }

        void RebuildBlockGrid(int level)
        {
            _blockLevel = level;
            _blockT = 0.2f;
            var tb = TestBlock.Instance;
            if (_block == null) _block = new bool[TestBlock.MapW, TestBlock.MapH];
            if (_wallAny == null) _wallAny = new bool[TestBlock.MapW, TestBlock.MapH];
            for (int x = 0; x < TestBlock.MapW; x++)
                for (int y = 0; y < TestBlock.MapH; y++)
                {
                    bool win = false;
                    bool wall = tb != null && tb.IsWall(new Vector2Int(x, y), level, out _, out win);
                    _block[x, y] = wall && !win;
                    _wallAny[x, y] = wall;
                }
        }

        bool WallAt(Vector2 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            if (_wallAny == null || x < 0 || y < 0 || x >= TestBlock.MapW || y >= TestBlock.MapH) return false;
            return _wallAny[x, y];
        }


        bool Blocked(int x, int y)
        {
            if (_block == null || x < 0 || y < 0 || x >= TestBlock.MapW || y >= TestBlock.MapH) return false;
            if (_ignore.width > 0 && _ignore.Contains(new Vector2Int(x, y))) return false;
            return _block[x, y];
        }

        RectInt _ignore;

        /// <summary>网格射线（DDA）：从 a 到 b 之间有没有墙。终点所在的格子不算（这样墙本身能被看到）。</summary>
        bool LineOfSight(Vector2 a, Vector2 b)
        {
            int x = Mathf.FloorToInt(a.x), y = Mathf.FloorToInt(a.y);
            int ex = Mathf.FloorToInt(b.x), ey = Mathf.FloorToInt(b.y);
            Vector2 d = b - a;
            int sx = d.x > 0 ? 1 : -1, sy = d.y > 0 ? 1 : -1;
            float tdx = d.x != 0 ? Mathf.Abs(1f / d.x) : float.MaxValue;
            float tdy = d.y != 0 ? Mathf.Abs(1f / d.y) : float.MaxValue;
            float tmx = d.x != 0 ? (sx > 0 ? (x + 1 - a.x) : (a.x - x)) * tdx : float.MaxValue;
            float tmy = d.y != 0 ? (sy > 0 ? (y + 1 - a.y) : (a.y - y)) * tdy : float.MaxValue;
            int guard = 0;
            while ((x != ex || y != ey) && guard++ < 256)
            {
                if (tmx < tmy) { tmx += tdx; x += sx; } else { tmy += tdy; y += sy; }
                if (x == ex && y == ey) return true;
                if (Blocked(x, y)) return false;
            }
            return true;
        }

        public bool IsVisible(Vector2 p) => IsVisible(p, Mathf.Cos(fov * 0.5f * Mathf.Deg2Rad));

        bool IsVisible(Vector2 p, float cosHalf)
        {
            Vector2 d = p - Eye;
            float d2 = d.sqrMagnitude;
            if (d2 > EffectiveRange * EffectiveRange) return false;
            if (d2 > nearRadius * nearRadius)
            {
                float dist = Mathf.Sqrt(d2);
                if (Vector2.Dot(d / dist, AimDir) < cosHalf) return false;
            }
            // a building the player is not inside is seen from outside (its roof / facade): its own walls don't block the view of it
            _ignore = default;
            var tb = TestBlock.Instance;
            if (tb != null && (_agent == null || _agent.level == 0))
            {
                var cur = _agent != null ? _agent.building : null;
                foreach (var b in tb.Buildings)
                {
                    if (b == cur || b.roof == null || !b.roof.enabled) continue;
                    if (p.x >= b.rect.xMin && p.x < b.rect.xMax && p.y >= b.rect.yMin && p.y < b.exteriorTop) { _ignore = b.rect; break; }
                }
            }
            bool los = LineOfSight(Eye, p);
            _ignore = default;
            return los;
        }

        bool VisibleOrWallTop(Vector2 p, float cosHalf) => IsVisible(p, cosHalf);

        /// <summary>
        /// 计算玩家周围一块正方形区域的迷雾贴图，交给世界着色器（地面 / 墙 / 屋顶按自己的世界坐标采样）。
        /// 等距镜头看到的地面是斜的菱形，所以区域按屏幕对角线估算，并往镜头背后（东北）多留一些给高楼。
        /// </summary>
        void UpdateFog(Camera cam)
        {
            float size = cam.orthographicSize;
            float sw = size * 2f * cam.aspect, sh = size * 2f / Mathf.Sin(IsoView.Elevation * Mathf.Deg2Rad);
            float half = (sw + sh) * 0.5f * 0.7072f + 3f;
            Vector2 center = (Vector2)transform.position + IsoView.ScreenUp * 2f;
            float side = half * 2f;
            int tpu = Mathf.Clamp(Mathf.FloorToInt(Mathf.Sqrt(22000f / (side * side))), 2, texelsPerUnit);
            int tw = Mathf.CeilToInt(side * tpu), th = tw;
            if (_tex == null || tw != _tw || th != _th || tpu != _tpu)
            {
                _tw = tw; _th = th; _tpu = tpu;
                _tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _px = new Color32[tw * th];
            }
            float inv = 1f / tpu;
            float ox = Mathf.Floor((center.x - half) * tpu) * inv;
            float oy = Mathf.Floor((center.y - half) * tpu) * inv;
            Shader.SetGlobalTexture("_IsoFogTex", _tex);
            Shader.SetGlobalVector("_IsoFogRect", new Vector4(ox, oy, 1f / (tw * inv), 1f / (th * inv)));
            Shader.SetGlobalFloat("_IsoFogOn", 1f);
            float cosHalf = Mathf.Cos(fov * 0.5f * Mathf.Deg2Rad);
            byte dark = (byte)(darkness * 255f);
            int level = _agent != null ? _agent.level : 0;
            _ew = (TestBlock.MapW + Margin * 2) * MemTpu;
            _eh = (TestBlock.MapH + Margin * 2) * MemTpu;
            if (!_explored.TryGetValue(level, out var mem)) _explored[level] = mem = new bool[_ew * _eh];
            for (int y = 0; y < th; y++)
            {
                float py = oy + (y + 0.5f) * inv;
                int gy = Mathf.FloorToInt((py + Margin) * MemTpu);
                for (int x = 0; x < tw; x++)
                {
                    float px = ox + (x + 0.5f) * inv;
                    int gx = Mathf.FloorToInt((px + Margin) * MemTpu);
                    bool inGrid = gx >= 0 && gy >= 0 && gx < _ew && gy < _eh;
                    bool vis = VisibleOrWallTop(new Vector2(px, py), cosHalf);
                    byte a, lit = 0;
                    if (vis)
                    {
                        a = 0;
                        if (inGrid) mem[gy * _ew + gx] = true;
                        if (_lightRange > 0f)
                        {
                            float ddx = px - Eye.x, ddy = py - Eye.y;
                            float dist = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                            if (dist < _lightRange && (dist <= nearRadius || (ddx * AimDir.x + ddy * AimDir.y) >= cosHalf * dist))
                                lit = (byte)(255f * Mathf.Sqrt(1f - dist / _lightRange));
                        }
                    }
                    else a = inGrid && mem[gy * _ew + gx] ? dark : (byte)255;
                    _px[y * tw + x] = new Color32(lit, 0, 0, a);
                }
            }
            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }
    }
}
