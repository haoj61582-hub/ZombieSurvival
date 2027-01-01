using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvival.World
{
    /// <summary>
    /// 一栋楼某一层的墙体模型（等距视角）：每个墙格是一个 1 × 1 × 层高 的方块，贴像素贴图。
    /// 只生成镜头能看到的面（顶面、南面、西面）。挡住玩家的墙可以"切矮"成一小截（cutaway）。
    /// 墙被打坏 / 被拆 / 切矮状态变化时重新生成网格。
    /// </summary>
    public class WallMesh : MonoBehaviour
    {
        public const float StubHeight = 0.3f;

        public Building building;
        public Building.Level level;
        public MeshRenderer Renderer { get; private set; }

        Mesh _mesh;
        readonly HashSet<Vector2Int> _cut = new HashSet<Vector2Int>();
        readonly Dictionary<Vector2Int, Color> _tint = new Dictionary<Vector2Int, Color>();
        static readonly Dictionary<WallMat, Material> Mats = new Dictionary<WallMat, Material>();

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();

        public static WallMesh Create(Building b, Building.Level L)
        {
            var go = new GameObject("WallMesh");
            go.transform.SetParent(L.root.transform, false);
            var wm = go.AddComponent<WallMesh>();
            wm.building = b;
            wm.level = L;
            go.AddComponent<MeshFilter>().sharedMesh = wm._mesh = new Mesh { name = "Walls" };
            wm._mesh.MarkDynamic();
            wm.Renderer = go.AddComponent<MeshRenderer>();
            wm.Renderer.sharedMaterial = MatFor(b.mat);
            wm.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            wm.Renderer.receiveShadows = false;
            wm.Rebuild();
            return wm;
        }

        static Material MatFor(WallMat m)
        {
            if (!Mats.TryGetValue(m, out var mat) || mat == null)
            {
                var sh = Shader.Find("ZombieSurvival/IsoWall");
                mat = new Material(sh != null ? sh : Shader.Find("Unlit/Texture")) { name = "IsoWall_" + m };
                mat.mainTexture = WorldArt.WallAtlas(m);
                Mats[m] = mat;
            }
            return mat;
        }

        /// <summary>设置被切矮的墙格。返回是否有变化。</summary>
        public bool SetCut(HashSet<Vector2Int> cut)
        {
            if (_cut.SetEquals(cut)) return false;
            _cut.Clear();
            _cut.UnionWith(cut);
            Rebuild();
            return true;
        }

        public void SetTint(Vector2Int c, Color col)
        {
            _tint[c] = col;
            Rebuild();
        }

        public void Flash(Vector2Int c, Color settle) => StartCoroutine(FlashCo(c, settle));

        IEnumerator FlashCo(Vector2Int c, Color settle)
        {
            SetTint(c, new Color(1f, 0.55f, 0.5f));
            yield return new WaitForSeconds(0.08f);
            SetTint(c, settle);
        }

        float HeightAt(Vector2Int c)
        {
            if (level == null || !level.hp.ContainsKey(c)) return 0f;
            return _cut.Contains(c) ? StubHeight : WorldArt.WallHeightUnits;
        }

        public void Rebuild()
        {
            if (_mesh == null || level == null) return;
            _v.Clear(); _n.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
            float H = WorldArt.WallHeightUnits;
            const float third = 1f / 3f;
            foreach (var kv in level.hp)
            {
                var c = kv.Key;
                float h = HeightAt(c);
                bool win = level.maxHp.TryGetValue(c, out int mh) && mh == 1;
                Color tint = _tint.TryGetValue(c, out var tc) ? tc : Color.white;
                float u0 = win ? third : 0f, u1 = u0 + third;

                // top
                Quad(new Vector3(c.x, c.y, -h), new Vector3(c.x + 1, c.y, -h), new Vector3(c.x + 1, c.y + 1, -h), new Vector3(c.x, c.y + 1, -h),
                     new Vector2(2f * third, 0f), new Vector2(1f, 0.5f), Vector3.back, tint);

                // south face (seen from the camera), only the part not hidden by a neighbouring wall
                float hs = HeightAt(c + Vector2Int.down);
                if (hs < h)
                    Quad(new Vector3(c.x, c.y, -hs), new Vector3(c.x + 1, c.y, -hs), new Vector3(c.x + 1, c.y, -h), new Vector3(c.x, c.y, -h),
                         new Vector2(u0, hs / H), new Vector2(u1, h / H), Vector3.down, tint * 0.86f);

                // west face
                float hw = HeightAt(c + Vector2Int.left);
                if (hw < h)
                    Quad(new Vector3(c.x, c.y + 1, -hw), new Vector3(c.x, c.y, -hw), new Vector3(c.x, c.y, -h), new Vector3(c.x, c.y + 1, -h),
                         new Vector2(u0, hw / H), new Vector2(u1, h / H), Vector3.left, tint * 0.72f);
            }
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetNormals(_n);
            _mesh.SetUVs(0, _uv);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_t, 0);
            _mesh.RecalculateBounds();
        }

        /// <summary>a b c d = 左下 右下 右上 左上（贴图 uvMin 在左下，uvMax 在右上）。</summary>
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvMin, Vector2 uvMax, Vector3 normal, Color col)
        {
            col.a = 1f;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) { _n.Add(normal); _c.Add(col); }
            _uv.Add(new Vector2(uvMin.x, uvMin.y));
            _uv.Add(new Vector2(uvMax.x, uvMin.y));
            _uv.Add(new Vector2(uvMax.x, uvMax.y));
            _uv.Add(new Vector2(uvMin.x, uvMax.y));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }
    }
}
