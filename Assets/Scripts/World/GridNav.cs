using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>网格 A* 寻路（8 方向，不允许斜穿墙角）。地图很小，直接用简单实现。</summary>
    public static class GridNav
    {
        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        public static List<Vector2> FindPath(Vector2Int start, Vector2Int goal, System.Func<Vector2Int, bool> walkable, int maxNodes = 3000)
        {
            if (start == goal) return new List<Vector2> { goal + new Vector2(0.5f, 0.5f) };
            if (!walkable(goal)) return null;
            var open = new List<Vector2Int> { start };
            var came = new Dictionary<Vector2Int, Vector2Int>();
            var g = new Dictionary<Vector2Int, float> { [start] = 0f };
            var f = new Dictionary<Vector2Int, float> { [start] = H(start, goal) };
            var closed = new HashSet<Vector2Int>();
            int expanded = 0;
            while (open.Count > 0 && expanded < maxNodes)
            {
                int bi = 0;
                for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[open[bi]]) bi = i;
                var cur = open[bi];
                open.RemoveAt(bi);
                if (cur == goal) return Reconstruct(came, cur);
                closed.Add(cur);
                expanded++;
                foreach (var d in Dirs)
                {
                    var n = cur + d;
                    if (closed.Contains(n) || !walkable(n)) continue;
                    if (d.x != 0 && d.y != 0 && (!walkable(new Vector2Int(cur.x + d.x, cur.y)) || !walkable(new Vector2Int(cur.x, cur.y + d.y)))) continue;
                    float ng = g[cur] + (d.x != 0 && d.y != 0 ? 1.4142f : 1f);
                    if (g.TryGetValue(n, out float og) && ng >= og) continue;
                    came[n] = cur; g[n] = ng; f[n] = ng + H(n, goal);
                    if (!open.Contains(n)) open.Add(n);
                }
            }
            return null;
        }

        /// <summary>
        /// 跨楼层寻路。节点 = (x, y, 楼层)。走进"上楼"格会自动到上一层，走进"下楼"格会自动到下一层（和角色实际规则一致）。
        /// 返回的点：x, y = 格子中心，z = 楼层。
        /// </summary>
        public static List<Vector3> FindPath3D(Vector3Int start, Vector3Int goal,
            System.Func<Vector2Int, int, bool> walkable, System.Func<Vector2Int, int, int> stairDelta, int maxNodes = 4000,
            System.Func<Vector2Int, Vector2Int, int, bool> canEnter = null)
        {
            if (start == goal) return new List<Vector3> { new Vector3(goal.x + 0.5f, goal.y + 0.5f, goal.z) };
            if (!walkable(new Vector2Int(goal.x, goal.y), goal.z)) return null;
            var open = new List<Vector3Int> { start };
            var inOpen = new HashSet<Vector3Int> { start };
            var came = new Dictionary<Vector3Int, Vector3Int>();
            var g = new Dictionary<Vector3Int, float> { [start] = 0f };
            var f = new Dictionary<Vector3Int, float> { [start] = H3(start, goal) };
            var closed = new HashSet<Vector3Int>();
            int expanded = 0;
            while (open.Count > 0 && expanded < maxNodes)
            {
                int bi = 0;
                for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[open[bi]]) bi = i;
                var cur = open[bi];
                open.RemoveAt(bi); inOpen.Remove(cur);
                if (cur == goal) return Reconstruct3(came, cur);
                closed.Add(cur);
                expanded++;
                int lv = cur.z;
                foreach (var d in Dirs)
                {
                    var c2 = new Vector2Int(cur.x + d.x, cur.y + d.y);
                    if (!walkable(c2, lv)) continue;
                    if (canEnter != null && !canEnter(new Vector2Int(cur.x, cur.y), c2, lv)) continue;
                    if (d.x != 0 && d.y != 0 && (!walkable(new Vector2Int(cur.x + d.x, cur.y), lv) || !walkable(new Vector2Int(cur.x, cur.y + d.y), lv))) continue;
                    int nl = lv + stairDelta(c2, lv);
                    if (nl != lv && !walkable(c2, nl)) continue;
                    var n = new Vector3Int(c2.x, c2.y, nl);
                    if (closed.Contains(n)) continue;
                    float ng = g[cur] + (d.x != 0 && d.y != 0 ? 1.4142f : 1f) + (nl != lv ? 1f : 0f);
                    if (g.TryGetValue(n, out float og) && ng >= og) continue;
                    came[n] = cur; g[n] = ng; f[n] = ng + H3(n, goal);
                    if (inOpen.Add(n)) open.Add(n);
                }
            }
            return null;
        }

        static float H3(Vector3Int a, Vector3Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy) + Mathf.Abs(a.z - b.z) * 2f;
        }

        static List<Vector3> Reconstruct3(Dictionary<Vector3Int, Vector3Int> came, Vector3Int cur)
        {
            var list = new List<Vector3>();
            while (came.ContainsKey(cur)) { list.Add(new Vector3(cur.x + 0.5f, cur.y + 0.5f, cur.z)); cur = came[cur]; }
            list.Reverse();
            return list;
        }

        static float H(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
        }

        static List<Vector2> Reconstruct(Dictionary<Vector2Int, Vector2Int> came, Vector2Int cur)
        {
            var list = new List<Vector2>();
            while (came.ContainsKey(cur)) { list.Add(cur + new Vector2(0.5f, 0.5f)); cur = came[cur]; }
            list.Reverse();
            return list;
        }
    }
}
