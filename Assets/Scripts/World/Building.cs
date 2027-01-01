using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ZombieSurvival.World
{
    /// <summary>一栋建筑：多个楼层（每层有地板和墙两张 Tilemap），外加屋顶。</summary>
    public class Building
    {
        public class Level
        {
            public int index;
            public GameObject root;
            public Tilemap floor, walls;
            public TilemapRenderer floorR, wallsR;
            public TilemapCollider2D wallsCol;
            /// <summary>等距视角下的墙体模型（墙的 Tilemap 只用于碰撞和查询，不再显示）。</summary>
            public WallMesh wallMesh;
            public bool shown = true;
            public readonly Dictionary<Vector2Int, int> hp = new Dictionary<Vector2Int, int>();
            public readonly Dictionary<Vector2Int, int> maxHp = new Dictionary<Vector2Int, int>();
            public readonly HashSet<Vector2Int> up = new HashSet<Vector2Int>();
            public readonly HashSet<Vector2Int> down = new HashSet<Vector2Int>();
            /// <summary>楼梯格 → 入口方向（只能从这一侧走进楼梯，其余三面是栏杆）。</summary>
            public readonly Dictionary<Vector2Int, Vector2Int> stairEntry = new Dictionary<Vector2Int, Vector2Int>();
            public bool collapsed;
        }

        public string name;
        public RectInt rect;
        public WallMat mat;
        public GameObject root;
        public SpriteRenderer roof;
        /// <summary>从外面看这栋楼时，楼顶最高点的世界 Y 坐标（用于判断是否挡住了角色）。</summary>
        public float exteriorTop;
        public readonly List<Level> levels = new List<Level>();

        public bool Contains(Vector2Int c) => rect.Contains(c);

        public int WallCount(int lv)
        {
            int n = 0;
            foreach (var v in levels[lv].hp.Values) if (v > 0) n++;
            return n;
        }

        public int HighestStanding
        {
            get { int h = 0; for (int i = 0; i < levels.Count; i++) if (!levels[i].collapsed) h = i; return h; }
        }
    }
}
