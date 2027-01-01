using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using ZombieSurvival.Gameplay;

namespace ZombieSurvival.World
{
    /// <summary>
    /// 测试街区：一个被道路围起来的街区，5 栋建筑（木屋、商店、公寓、小屋、瞭望台），可进入、可破坏、带多楼层。
    /// - 走进建筑：屋顶淡出，只显示玩家所在楼层
    /// - 踩到上楼 / 下楼楼梯：切换楼层
    /// - 按 F：破坏面前的墙（临时操作，第四步做近战后改成用武器）
    /// - 某一层的墙全部被拆光 → 上面的楼层坍塌
    /// </summary>
    public class TestBlock : MonoBehaviour
    {
        public static TestBlock Instance { get; private set; }
        public const int MapW = 44, MapH = 32;

        public Transform player;
        public KeyCode breakKey = KeyCode.F;

        public Building CurrentBuilding => _agent != null ? _agent.building : null;
        public int CurrentLevel => _agent != null ? _agent.level : 0;
        public IReadOnlyList<Building> Buildings => _buildings;

        readonly List<Building> _buildings = new List<Building>();
        FloorAgent _agent;
        PlayerController _pc;
        Collider2D _playerCol;
        Transform _gridRoot;
        Vector2Int _lastCell = new Vector2Int(int.MinValue, int.MinValue);
        bool _built;

        Tile _grass, _road, _roadDash, _side, _rubble, _up, _down;
        readonly Dictionary<FloorKind, Tile> _floor = new Dictionary<FloorKind, Tile>();
        readonly Dictionary<int, Tile> _wall = new Dictionary<int, Tile>();

        static int Hp(WallMat m, bool window) => window ? 1 : m == WallMat.Wood ? 3 : m == WallMat.Brick ? 6 : 10;
        static float BreakNoise(WallMat m) => m == WallMat.Wood ? 6f : m == WallMat.Brick ? 9f : 12f;
        static Color DebrisColor(WallMat m) => m == WallMat.Wood ? new Color(0.45f, 0.33f, 0.22f) : m == WallMat.Brick ? new Color(0.55f, 0.3f, 0.24f) : new Color(0.6f, 0.6f, 0.58f);

        // ------------------------------------------------------------------ lifecycle
        void Awake()
        {
            Instance = this;
            FloorAgent.SetupCollisionMatrix();
            if (FindFirstObjectByType<GameClock>() == null) gameObject.AddComponent<GameClock>();
            if (FindFirstObjectByType<DayNight>() == null) gameObject.AddComponent<DayNight>();
            Build();
            var cam = Camera.main;
            if (cam != null)
            {
                cam.transparencySortMode = TransparencySortMode.Default;
                cam.orthographic = true;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 150f;
            }
        }

        void Start()
        {
            if (player == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) player = pc.transform;
            }
            if (player == null) return;
            _pc = player.GetComponent<PlayerController>();
            _playerCol = player.GetComponent<Collider2D>();
            _agent = player.GetComponent<FloorAgent>();
            if (_agent == null) _agent = player.gameObject.AddComponent<FloorAgent>();
            NoiseSystem.Player = player.gameObject;
            ZombieSurvival.Items.LootSpawner.SpawnAll(this, player.position);
            var sg = player.GetComponent<SortingGroup>();
            if (sg == null) sg = player.gameObject.AddComponent<SortingGroup>();
            sg.sortingOrder = 0;
            UpdateView(true);
        }

        void Update()
        {
            if (_agent == null) return;
            var cell = _agent.Cell;
            if (cell != _lastCell)
            {
                _lastCell = cell;
                OnCellChanged(cell);
            }
            if (Input.GetKeyDown(breakKey)) TryBreakInFront();
            UpdateView(false);
        }

        readonly HashSet<Vector2Int> _cutTmp = new HashSet<Vector2Int>();
        static readonly HashSet<Vector2Int> NoCut = new HashSet<Vector2Int>();

        /// <summary>
        /// 这栋楼从镜头看过来有没有挡住玩家：从玩家往镜头方向（西南）沿地面走，
        /// 在楼的高度投影范围内碰到楼的占地矩形就算挡住。
        /// </summary>
        bool Occludes(Building b, Vector2 p, int playerLevel)
        {
            float height = (b.HighestStanding + 1 - playerLevel) * WorldArt.WallHeightUnits;
            if (height <= 0f) return false;
            float reach = (height + 1.7f) / Mathf.Tan(IsoView.Elevation * Mathf.Deg2Rad);
            Vector2 dir = -IsoView.ScreenUp;
            for (float s = 0f; s <= reach; s += 0.25f)
            {
                var q = p + dir * s;
                if (q.x >= b.rect.xMin - 0.25f && q.x <= b.rect.xMax + 0.25f && q.y >= b.rect.yMin - 0.25f && q.y <= b.rect.yMax + 0.25f) return true;
            }
            return false;
        }

        void OnCellChanged(Vector2Int cell) { UpdateAgentFloor(_agent, cell, true); }

        // ------------------------------------------------------------------ floor logic (player and zombies)
        /// <summary>角色走到新格子时调用：处理进出建筑、上下楼、从楼上掉下去。</summary>
        public void UpdateAgentFloor(FloorAgent a, Vector2Int cell, bool isPlayer)
        {
            var b = a.level > 0 ? a.building : FindBuilding(cell);
            if (b != null && !b.Contains(cell))
            {
                b = FindBuilding(cell);
                if (a.level > 0) { if (isPlayer) PrototypeHUD.Toast("从 " + (a.level + 1) + " 楼掉了下去！"); a.level = 0; }
            }
            a.building = b;
            if (b == null) { a.level = 0; return; }
            if (a.level >= b.levels.Count || b.levels[a.level].collapsed) a.level = 0;

            var L = b.levels[a.level];
            if (L.up.Contains(cell) && a.level + 1 < b.levels.Count && !b.levels[a.level + 1].collapsed)
            {
                a.level++;
                if (isPlayer) PrototypeHUD.Toast("上楼：" + (a.level + 1) + " 楼");
            }
            else if (L.down.Contains(cell) && a.level > 0)
            {
                a.level--;
                if (isPlayer) PrototypeHUD.Toast("下楼：" + (a.level + 1) + " 楼");
            }
            else if (a.level > 0 && !L.floor.HasTile((Vector3Int)cell) && !L.walls.HasTile((Vector3Int)cell))
            {
                if (isPlayer) PrototypeHUD.Toast("脚下没有地板，掉到了 1 楼！");
                a.level = 0;
            }
        }

        /// <summary>走进这一格会上楼(+1)、下楼(-1)还是不变(0)。</summary>
        public int StairDelta(Vector2Int c, int level)
        {
            var b = FindBuilding(c);
            if (b == null || level >= b.levels.Count || b.levels[level].collapsed) return 0;
            var L = b.levels[level];
            if (L.up.Contains(c) && level + 1 < b.levels.Count && !b.levels[level + 1].collapsed) return 1;
            if (L.down.Contains(c) && level > 0) return -1;
            return 0;
        }

        /// <summary>玩家能不能看见这个角色（不在同一层、又在同一栋楼里的看不见）。</summary>
        public bool IsVisibleToPlayer(FloorAgent a)
        {
            if (_agent == null || a == null) return true;
            if (a.level == _agent.level) return a.level == 0 || a.building == _agent.building;
            if (a.level > 0) return false;
            var pb = _agent.building;
            return pb == null || !pb.Contains(a.Cell);
        }

        public Building FindBuilding(Vector2Int cell)
        {
            foreach (var b in _buildings) if (b.Contains(cell)) return b;
            return null;
        }

        /// <summary>某层某格的东西（地上的物品等）玩家能不能看见（规则同角色）。</summary>
        public bool IsVisibleToPlayer(Vector2Int cell, int level)
        {
            if (_agent == null) return true;
            var b = FindBuilding(cell);
            if (level == _agent.level) return level == 0 || b == _agent.building;
            if (level > 0) return false;
            var pb = _agent.building;
            return pb == null || !pb.Contains(cell);
        }

        // ------------------------------------------------------------------ queries for AI
        /// <summary>这一格在指定楼层是不是墙。</summary>
        public bool IsWall(Vector2Int cell, int level, out WallMat mat, out bool window)
        {
            mat = WallMat.Wood; window = false;
            var b = FindBuilding(cell);
            if (b == null || level >= b.levels.Count) return false;
            var L = b.levels[level];
            if (L.collapsed || !L.hp.ContainsKey(cell)) return false;
            mat = b.mat;
            window = L.maxHp[cell] == 1;
            return true;
        }

        public bool Walkable(Vector2Int c, int level)
        {
            if (c.x < 0 || c.y < 0 || c.x >= MapW || c.y >= MapH) return false;
            if (level == 0) return !IsWall(c, 0, out _, out _);
            var b = FindBuilding(c);
            if (b == null || level >= b.levels.Count || b.levels[level].collapsed) return false;
            var L = b.levels[level];
            return !L.hp.ContainsKey(c) && L.floor.HasTile((Vector3Int)c);
        }

        /// <summary>两点之间有没有实墙挡住视线（窗户可以看穿）。</summary>
        public bool LineOfSight(Vector2 a, Vector2 b, int level)
        {
            float d = Vector2.Distance(a, b);
            int n = Mathf.CeilToInt(d / 0.2f);
            var startCell = new Vector2Int(Mathf.FloorToInt(a.x), Mathf.FloorToInt(a.y));
            var endCell = new Vector2Int(Mathf.FloorToInt(b.x), Mathf.FloorToInt(b.y));
            for (int i = 1; i < n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                var c = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (c == startCell || c == endCell) continue;
                if (IsWall(c, level, out _, out bool win) && !win) return false;
            }
            return true;
        }

        /// <summary>声音穿过墙的衰减系数（1 = 不衰减）。木墙 0.75、砖墙 0.55、混凝土 0.4、窗户 0.85，每穿一面墙乘一次。</summary>
        public float SoundFactor(Vector2 a, Vector2 b, int level)
        {
            float f = 1f;
            float d = Vector2.Distance(a, b);
            int n = Mathf.CeilToInt(d / 0.25f);
            var seen = new HashSet<Vector2Int>();
            for (int i = 1; i < n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                var c = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (!seen.Add(c)) continue;
                if (IsWall(c, level, out var m, out bool win))
                    f *= win ? 0.85f : m == WallMat.Wood ? 0.75f : m == WallMat.Brick ? 0.55f : 0.4f;
            }
            return f;
        }

        /// <summary>楼上各层墙体的碰撞体（丧尸暂时不上楼，需要忽略这些碰撞）。</summary>
        public List<Collider2D> UpperFloorColliders()
        {
            var list = new List<Collider2D>();
            foreach (var b in _buildings)
                for (int i = 1; i < b.levels.Count; i++)
                    if (b.levels[i].wallsCol != null) list.Add(b.levels[i].wallsCol);
            return list;
        }

        /// <summary>子弹射线：从 a 沿 dir 前进，碰到的第一面墙（含窗户）。</summary>
        public bool RayWall(Vector2 a, Vector2 dir, float maxDist, int level, out float dist, out Vector2Int cell, out Building building)
        {
            var start = new Vector2Int(Mathf.FloorToInt(a.x), Mathf.FloorToInt(a.y));
            for (float t = 0.05f; t <= maxDist; t += 0.08f)
            {
                var p = a + dir * t;
                var c = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (c == start) continue;
                if (IsWall(c, level, out _, out _)) { dist = t; cell = c; building = FindBuilding(c); return true; }
            }
            dist = maxDist; cell = default; building = null;
            return false;
        }

        public Vector2Int RandomWalkableCell(System.Random rng, RectInt area, int level)
        {
            for (int i = 0; i < 200; i++)
            {
                var c = new Vector2Int(rng.Next(area.xMin, area.xMax), rng.Next(area.yMin, area.yMax));
                if (Walkable(c, level)) return c;
            }
            return new Vector2Int(area.xMin, area.yMin);
        }

        /// <summary>
        /// 等距视角的显示规则（和僵尸毁灭工程类似）：
        /// - 在楼里：只显示玩家所在楼层及以下，屋顶隐藏，玩家所在楼层中在玩家前面（镜头一侧）的墙切矮
        /// - 在楼外但被这栋楼挡住：同样处理（上层楼和屋顶隐藏，前面的墙切矮）
        /// - 其他楼：完整显示所有楼层和屋顶
        /// </summary>
        void UpdateView(bool instant)
        {
            var cur = _agent != null ? _agent.building : null;
            int lv = _agent != null ? _agent.level : 0;
            Vector2 p = player != null ? (Vector2)player.position : new Vector2(-999f, -999f);
            foreach (var b in _buildings)
            {
                bool inside = b == cur;
                bool occl = !inside && player != null && Occludes(b, p, lv);
                int showMax = inside || occl ? lv : int.MaxValue;
                int topShown = -1;
                for (int i = 0; i < b.levels.Count; i++)
                    if (!b.levels[i].collapsed && b.levels[i].root != null && i <= showMax) topShown = i;
                for (int i = 0; i < b.levels.Count; i++)
                {
                    var L = b.levels[i];
                    if (L.collapsed || L.root == null) continue;
                    bool show = i <= showMax;
                    ShowLevel(L, show, true);
                    if (L.wallMesh == null) continue;
                    if (show && (inside || occl) && i == topShown)
                    {
                        _cutTmp.Clear();
                        foreach (var c in L.hp.Keys)
                            if ((c.x + 0.5f - p.x) + (c.y + 0.5f - p.y) < 0.5f) _cutTmp.Add(c);
                        L.wallMesh.SetCut(_cutTmp);
                    }
                    else L.wallMesh.SetCut(NoCut);
                }
                if (b.roof != null)
                {
                    float target = inside || occl ? 0f : 1f;
                    var c = b.roof.color;
                    c.a = instant ? target : Mathf.MoveTowards(c.a, target, Time.deltaTime * 5f);
                    b.roof.color = c;
                    b.roof.enabled = c.a > 0.01f;
                }
            }
        }

        // ------------------------------------------------------------------ destruction
        void TryBreakInFront()
        {
            if (_pc == null) return;
            Vector2 p = (Vector2)player.position + new Vector2(0f, 0.1f) + _pc.Facing.normalized * 0.75f;
            var cell = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            var b = FindBuilding(cell);
            if (b == null) return;
            int level = _agent.building == b ? _agent.level : 0;
            if (_agent.level > 0 && _agent.building != b) return;
            HitWall(b, level, cell, 1, p, player.gameObject);
        }

        /// <summary>对某格墙造成伤害。返回 true 表示墙被打穿。</summary>
        public bool HitWall(Building b, int level, Vector2Int cell, int damage, Vector2 hitPoint, GameObject source = null)
        {
            var L = b.levels[level];
            if (L.collapsed || !L.hp.TryGetValue(cell, out int hp)) return false;
            hp -= damage;
            var c3 = (Vector3Int)cell;
            DebrisPiece.Burst(new Vector2(cell.x + 0.5f, cell.y + 0.3f), DebrisColor(b.mat), 4);
            NoiseSystem.Emit(hitPoint, BreakNoise(b.mat) * 0.6f, level, source);
            if (hp > 0)
            {
                L.hp[cell] = hp;
                float dmg = 1f - hp / (float)L.maxHp[cell];
                if (L.wallMesh != null) L.wallMesh.Flash(cell, Color.Lerp(Color.white, new Color(0.55f, 0.5f, 0.45f), dmg));
                return false;
            }
            L.hp.Remove(cell);
            L.walls.SetTile(c3, null);
            L.floor.SetTile(c3, _rubble);
            if (L.wallMesh != null) L.wallMesh.Rebuild();
            DebrisPiece.Burst(new Vector2(cell.x + 0.5f, cell.y + 0.3f), DebrisColor(b.mat), 14);
            NoiseSystem.Emit(hitPoint, BreakNoise(b.mat), level, source);
            CheckCollapse(b);
            return true;
        }


        void CheckCollapse(Building b)
        {
            for (int i = 0; i < b.levels.Count - 1; i++)
            {
                if (b.levels[i].collapsed || b.WallCount(i) > 0) continue;
                bool any = false;
                for (int j = i + 1; j < b.levels.Count; j++)
                {
                    var L = b.levels[j];
                    if (L.collapsed) continue;
                    L.collapsed = true;
                    any = true;
                    if (L.root != null) Destroy(L.root);
                    L.root = null;
                }
                if (!any) continue;
                SetExteriorFloors(b, i + 1);
                for (int k = 0; k < 40; k++)
                    DebrisPiece.Burst(new Vector2(Random.Range(b.rect.xMin, b.rect.xMax), Random.Range(b.rect.yMin, b.rect.yMax)), DebrisColor(b.mat), 1);
                NoiseSystem.Emit(b.rect.center, 18f, i);
                foreach (var ag in FindObjectsByType<FloorAgent>(FindObjectsSortMode.None))
                    if (ag != _agent && ag.building == b && ag.level > i) ag.level = i;
                if (_agent != null && _agent.building == b && _agent.level > i)
                {
                    _agent.level = i;
                    PrototypeHUD.Toast("楼层坍塌！你摔到了 " + (i + 1) + " 楼");
                }
                else PrototypeHUD.Toast(b.name + " 的楼上坍塌了！");
                return;
            }
        }

        void SetExteriorFloors(Building b, int floors)
        {
            if (b.roof != null) b.roof.transform.localPosition = new Vector3(0f, 0f, IsoView.LevelZ(floors) - 0.01f);
            b.exteriorTop = b.rect.yMax;
        }

        // ------------------------------------------------------------------ build
        struct Def
        {
            public string name; public int x, y; public WallMat mat; public FloorKind floor; public Color roof; public string[][] levels;
        }

        static Def[] Defs()
        {
            return new[]
            {
                new Def { name = "木屋", x = 5, y = 5, mat = WallMat.Wood, floor = FloorKind.Wood, roof = new Color(0.55f, 0.27f, 0.2f), levels = new[]
                {
                    new[] { "###W#W###", "#...#...#", "#...#..U#", "#...D...#", "#.......#", "W.......W", "#.......#", "####D####" },
                    new[] { "###W#W###", "#.......#", "#.....V.#", "#.......#", "#...#####", "W...#...W", "#...#...#", "#########" },
                }},
                new Def { name = "商店", x = 18, y = 5, mat = WallMat.Brick, floor = FloorKind.Tile, roof = new Color(0.32f, 0.36f, 0.42f), levels = new[]
                {
                    new[] { "############", "#..........#", "#..........#", "#..##..##..#", "#..........#", "#..........#", "#..........#", "##WW.DD.WW##" },
                }},
                new Def { name = "公寓", x = 32, y = 4, mat = WallMat.Concrete, floor = FloorKind.Concrete, roof = new Color(0.4f, 0.4f, 0.38f), levels = new[]
                {
                    new[] { "#########", "#...#...#", "#...#.U.#", "#.......#", "#...#...#", "###.#####", "#.......#", "#.......#", "W.......W", "####D####" },
                    new[] { "#########", "#...#...#", "#...#V..#", "#.......#", "#...#...#", "###.#####", "#.U.....#", "#.......#", "W.......W", "#########" },
                    new[] { "#########", "#.......#", "#.......#", "#.......#", "#...#...#", "###.#####", "#..V....#", "#.......#", "W.......W", "#########" },
                }},
                new Def { name = "小屋", x = 6, y = 18, mat = WallMat.Wood, floor = FloorKind.Wood, roof = new Color(0.42f, 0.3f, 0.18f), levels = new[]
                {
                    new[] { "#####", "#...#", "#...#", "#...#", "##D##" },
                }},
                new Def { name = "瞭望台", x = 14, y = 19, mat = WallMat.Wood, floor = FloorKind.Wood, roof = new Color(0.3f, 0.45f, 0.3f), levels = new[]
                {
                    new[] { "#U.#", "....", "....", "#..#" },
                    new[] { "#.V#", "#..#", "#..#", "####" },
                }},
                new Def { name = "砖楼", x = 28, y = 17, mat = WallMat.Brick, floor = FloorKind.Wood, roof = new Color(0.5f, 0.22f, 0.18f), levels = new[]
                {
                    new[] { "##########", "#....#...#", "#....#.U.#", "#........#", "W........W", "#........#", "#........#", "####DD####" },
                    new[] { "##########", "#....#...#", "#....#V..#", "#........#", "W........W", "#........#", "#........#", "##########" },
                }},
            };
        }

        static Tile T(Sprite s, bool collider)
        {
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = s;
            t.colliderType = collider ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            return t;
        }

        readonly Dictionary<int, Tile> _stairTiles = new Dictionary<int, Tile>();

        Tile StairTile(bool up, Vector2Int entry)
        {
            int key = (up ? 100 : 0) + (entry.x + 1) * 3 + (entry.y + 1);
            if (!_stairTiles.TryGetValue(key, out var t)) _stairTiles[key] = t = T(WorldArt.Stairs(up, entry), false);
            return t;
        }

        void AddRail(Building.Level L, int li, Vector2Int c, Vector2Int entry)
        {
            var go = new GameObject("StairRail");
            go.transform.SetParent(L.root.transform, false);
            go.layer = FloorAgent.WallLayerBase + Mathf.Min(li, FloorAgent.MaxLevels - 1);
            var bl = new Vector2(c.x, c.y); var br = new Vector2(c.x + 1, c.y);
            var tr = new Vector2(c.x + 1, c.y + 1); var tl = new Vector2(c.x, c.y + 1);
            Vector2[] pts;
            if (entry.y < 0) pts = new[] { br, tr, tl, bl };        // open to the south
            else if (entry.x > 0) pts = new[] { tr, tl, bl, br };   // open to the east
            else if (entry.y > 0) pts = new[] { tl, bl, br, tr };   // open to the north
            else pts = new[] { bl, br, tr, tl };                    // open to the west
            go.AddComponent<EdgeCollider2D>().points = pts;
        }

        /// <summary>寻路用：从 from 格能不能走进 to 格（楼梯只能从入口一侧进）。</summary>
        public bool CanEnter(Vector2Int from, Vector2Int to, int level)
        {
            var b = FindBuilding(to);
            if (b == null || level >= b.levels.Count) return true;
            var L = b.levels[level];
            if (!L.stairEntry.TryGetValue(to, out var entry)) return true;
            return from == to + entry;
        }

        Tile WallTile(WallMat m, bool window)
        {
            int key = (int)m * 2 + (window ? 1 : 0);
            if (!_wall.TryGetValue(key, out var t)) _wall[key] = t = T(WorldArt.Wall(m, window), true);
            return t;
        }

        Tile FloorTile(FloorKind k)
        {
            if (!_floor.TryGetValue(k, out var t)) _floor[k] = t = T(WorldArt.Floor(k), false);
            return t;
        }

        Tilemap NewTilemap(Transform parent, string name, int order, bool individual, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0f, 0f);
            var r = go.AddComponent<TilemapRenderer>();
            r.sharedMaterial = IsoView.SpriteMaterial;
            r.sortingOrder = order;
            r.mode = individual ? TilemapRenderer.Mode.Individual : TilemapRenderer.Mode.Chunk;
            if (collider) go.AddComponent<TilemapCollider2D>();
            return tm;
        }

        public void Build()
        {
            if (_built) return;
            _built = true;
            _grass = T(WorldArt.Grass(), false);
            _road = T(WorldArt.Road(false), false);
            _roadDash = T(WorldArt.Road(true), false);
            _side = T(WorldArt.Sidewalk(), false);
            _rubble = T(WorldArt.Floor(FloorKind.Rubble), false);

            var gridGo = new GameObject("Grid");
            gridGo.transform.SetParent(transform, false);
            gridGo.AddComponent<Grid>();
            _gridRoot = gridGo.transform;

            var ground = NewTilemap(_gridRoot, "Ground", -200, false, false);
            for (int x = -12; x < MapW + 12; x++)
                for (int y = -12; y < MapH + 12; y++)
                {
                    bool inMap = x >= 0 && x < MapW && y >= 0 && y < MapH;
                    Tile t = _grass;
                    if (inMap)
                    {
                        bool road = y <= 2 || y >= MapH - 3 || x <= 2 || x >= MapW - 3;
                        bool side = !road && (y == 3 || y == MapH - 4 || x == 3 || x == MapW - 4);
                        if (road)
                        {
                            bool hDash = (y == 1 || y == MapH - 2) && x > 2 && x < MapW - 3 && x % 2 == 0;
                            bool vDash = (x == 1 || x == MapW - 2) && y > 2 && y < MapH - 3 && y % 2 == 0;
                            t = hDash || vDash ? _roadDash : _road;
                        }
                        else if (side) t = _side;
                    }
                    ground.SetTile(new Vector3Int(x, y, 0), t);
                }

            // invisible map boundary
            var edge = gridGo.AddComponent<EdgeCollider2D>();
            edge.points = new[] { new Vector2(0, 0), new Vector2(MapW, 0), new Vector2(MapW, MapH), new Vector2(0, MapH), new Vector2(0, 0) };

            foreach (var d in Defs()) CreateBuilding(d);
        }

        void CreateBuilding(Def d)
        {
            int h = d.levels[0].Length, w = d.levels[0][0].Length;
            var b = new Building { name = d.name, rect = new RectInt(d.x, d.y, w, h), mat = d.mat };
            b.root = new GameObject("Building_" + d.name);
            b.root.transform.SetParent(_gridRoot, false);

            for (int li = 0; li < d.levels.Length; li++)
            {
                var L = new Building.Level { index = li };
                L.root = new GameObject("Level_" + (li + 1));
                L.root.transform.SetParent(b.root.transform, false);
                L.floor = NewTilemap(L.root.transform, "Floor", -100, false, false);
                L.walls = NewTilemap(L.root.transform, "Walls", 0, true, true);
                L.floorR = L.floor.GetComponent<TilemapRenderer>();
                L.wallsR = L.walls.GetComponent<TilemapRenderer>();
                L.wallsCol = L.walls.GetComponent<TilemapCollider2D>();
                var rows = d.levels[li];
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                    {
                        char ch = c < rows[r].Length ? rows[r][c] : ' ';
                        var cell = new Vector2Int(d.x + c, d.y + (h - 1 - r));
                        var c3 = (Vector3Int)cell;
                        switch (ch)
                        {
                            case '#':
                            case 'W':
                                bool win = ch == 'W';
                                L.walls.SetTile(c3, WallTile(d.mat, win));
                                L.hp[cell] = L.maxHp[cell] = Hp(d.mat, win);
                                break;
                            case 'U': L.up.Add(cell); break;
                            case 'V': L.down.Add(cell); break;
                            case '.':
                            case 'D': L.floor.SetTile(c3, FloorTile(d.floor)); break;
                        }
                    }
                // stairs: one open side (entry), railings on the other three
                foreach (var sc in new List<Vector2Int>(L.up).Concat(L.down))
                {
                    var entry = new Vector2Int(0, -1);
                    foreach (var dd in new[] { new Vector2Int(0, -1), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) })
                    {
                        int cc = sc.x + dd.x - d.x, rr = (h - 1) - (sc.y + dd.y - d.y);
                        if (rr < 0 || rr >= h || cc < 0 || cc >= w) continue;
                        char nch = cc < rows[rr].Length ? rows[rr][cc] : ' ';
                        if (nch == '.' || nch == 'D') { entry = dd; break; }
                    }
                    L.stairEntry[sc] = entry;
                    L.floor.SetTile((Vector3Int)sc, StairTile(L.up.Contains(sc), entry));
                    AddRail(L, li, sc, entry);
                }
                // 等距视角：第 li 层抬高到 z = -li × 层高；墙的 Tilemap 只用来碰撞，显示用方块模型
                L.root.transform.localPosition = new Vector3(0f, 0f, IsoView.LevelZ(li));
                L.wallsR.enabled = false;
                L.wallMesh = WallMesh.Create(b, L);
                if (li > 0) ShowLevel(L, false, true);
                L.walls.gameObject.layer = FloorAgent.WallLayerBase + Mathf.Min(li, FloorAgent.MaxLevels - 1);
                b.levels.Add(L);
            }

            // 屋顶：平铺在最高一层墙顶的高度
            int floors = d.levels.Length;
            var roofGroup = new GameObject("Exterior");
            roofGroup.transform.SetParent(b.root.transform, false);
            roofGroup.transform.position = new Vector3(d.x + w * 0.5f, d.y, 0f);
            var roofSprite = new GameObject("RoofSprite");
            roofSprite.transform.SetParent(roofGroup.transform, false);
            roofSprite.transform.localPosition = new Vector3(0f, 0f, IsoView.LevelZ(floors) - 0.01f);
            var sr = roofSprite.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = IsoView.SpriteMaterial;
            sr.sprite = WorldArt.RoofBase();
            sr.color = d.roof;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(w, h);
            sr.sortingOrder = 100;
            b.roof = sr;
            b.exteriorTop = d.y + h;

            _buildings.Add(b);
        }

        static void ShowLevel(Building.Level L, bool show, bool collide)
        {
            if (L.floorR != null && L.floorR.enabled != show) L.floorR.enabled = show;
            if (L.wallsR != null && L.wallsR.enabled) L.wallsR.enabled = false;
            if (L.wallMesh != null && L.wallMesh.Renderer.enabled != show) L.wallMesh.Renderer.enabled = show;
            if (L.wallsCol != null && L.wallsCol.enabled != collide) L.wallsCol.enabled = collide;
            L.shown = show;
        }
    }
}
