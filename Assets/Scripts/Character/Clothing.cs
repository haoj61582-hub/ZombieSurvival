using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>衣服覆盖的身体区域（按骨骼划分）。</summary>
    [System.Flags]
    public enum ClothRegion
    {
        None = 0, Torso = 1, UpperArm = 2, Forearm = 4, Hand = 8, Hips = 16, Thigh = 32, Shin = 64, Foot = 128, Neck = 256, Head = 512
    }

    public enum ClothPattern { Plain, Denim, Plaid, Stripe, Knit, Quilted, Leather }
    public enum AttachKind { HardHat, FullHelmet, Glasses, Mask, GasMask, Backpack, WaistPack, HikingPack }

    /// <summary>一层贴身衣物（从身体模型自动生成的"壳"）。</summary>
    public struct ClothingLayer
    {
        public ClothRegion mask;
        /// <summary>腿部最下面那段覆盖到多少（0~1），比如短裤 = 大腿的 60%。</summary>
        public float legCut;
        /// <summary>下摆筒子（风衣 / 裙子）长度：0 = 没有，0.5 = 到膝盖，1 = 到脚踝。</summary>
        public float skirtTo;
        /// <summary>离皮肤的距离（身高的比例）。外层比里层大，所以叠穿不会穿模。</summary>
        public float offset;
        public Color color;
        public ClothPattern pattern;
    }

    /// <summary>硬质配件（头盔、眼镜、背包……），用简单方块拼成，挂在骨骼上。</summary>
    public struct ClothingAttachment
    {
        public AttachKind kind;
        public Color color;
    }

    /// <summary>
    /// 衣服生成器：从人物的身体蒙皮网格里，按骨骼权重切出衣服覆盖的部分，沿法线往外撑开，
    /// 用同一套骨骼蒙皮，所以动作完全跟随身体。风衣 / 裙子的下摆另外生成一个把两条腿包在一起的筒子。
    /// </summary>
    public static class ClothingMesh
    {
        public class BodyInfo
        {
            public SkinnedMeshRenderer smr;
            public Mesh mesh;
            public Vector3[] verts, normals;
            public BoneWeight[] weights;
            public int[] tris;
            public ClothRegion[] boneRegion;
            public Vector3[] boneBindPos;
            public int[] boneChild;
            public float height;
            public Vector3 up, lateral, forward;
            public int hips = -1, thighL = -1, thighR = -1, calfL = -1, calfR = -1, footL = -1, footR = -1, armUpL = -1, armUpR = -1, foreL = -1, foreR = -1, handL = -1, handR = -1;
        }

        public static BodyInfo Analyze(SkinnedMeshRenderer smr, Animator anim)
        {
            if (smr == null || smr.sharedMesh == null || anim == null) return null;
            var mesh = smr.sharedMesh;
            var info = new BodyInfo { smr = smr, mesh = mesh };
            try
            {
                info.verts = mesh.vertices;
                info.normals = mesh.normals;
                info.weights = mesh.boneWeights;
                info.tris = mesh.triangles;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Clothing] 读不到身体网格数据（需要开启 Read/Write）：" + e.Message);
                return null;
            }
            if (info.verts.Length == 0 || info.weights.Length != info.verts.Length) return null;

            var bones = smr.bones;
            var bind = mesh.bindposes;
            var map = new Dictionary<Transform, ClothRegion>();
            void M(HumanBodyBones hb, ClothRegion r) { var t = anim.GetBoneTransform(hb); if (t != null) map[t] = r; }
            M(HumanBodyBones.Hips, ClothRegion.Hips);
            M(HumanBodyBones.Spine, ClothRegion.Torso); M(HumanBodyBones.Chest, ClothRegion.Torso); M(HumanBodyBones.UpperChest, ClothRegion.Torso);
            M(HumanBodyBones.LeftShoulder, ClothRegion.Torso); M(HumanBodyBones.RightShoulder, ClothRegion.Torso);
            M(HumanBodyBones.Neck, ClothRegion.Neck); M(HumanBodyBones.Head, ClothRegion.Head);
            M(HumanBodyBones.LeftUpperArm, ClothRegion.UpperArm); M(HumanBodyBones.RightUpperArm, ClothRegion.UpperArm);
            M(HumanBodyBones.LeftLowerArm, ClothRegion.Forearm); M(HumanBodyBones.RightLowerArm, ClothRegion.Forearm);
            M(HumanBodyBones.LeftHand, ClothRegion.Hand); M(HumanBodyBones.RightHand, ClothRegion.Hand);
            M(HumanBodyBones.LeftUpperLeg, ClothRegion.Thigh); M(HumanBodyBones.RightUpperLeg, ClothRegion.Thigh);
            M(HumanBodyBones.LeftLowerLeg, ClothRegion.Shin); M(HumanBodyBones.RightLowerLeg, ClothRegion.Shin);
            M(HumanBodyBones.LeftFoot, ClothRegion.Foot); M(HumanBodyBones.RightFoot, ClothRegion.Foot);
            M(HumanBodyBones.LeftToes, ClothRegion.Foot); M(HumanBodyBones.RightToes, ClothRegion.Foot);

            info.boneRegion = new ClothRegion[bones.Length];
            info.boneBindPos = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var t = bones[i];
                var r = ClothRegion.None;
                for (int k = 0; k < 8 && t != null; k++, t = t.parent)
                    if (map.TryGetValue(t, out r)) break;
                info.boneRegion[i] = r;
                info.boneBindPos[i] = i < bind.Length ? bind[i].inverse.MultiplyPoint3x4(Vector3.zero) : Vector3.zero;
            }

            int Idx(HumanBodyBones hb) { var t = anim.GetBoneTransform(hb); return t != null ? System.Array.IndexOf(bones, t) : -1; }
            info.hips = Idx(HumanBodyBones.Hips);
            info.thighL = Idx(HumanBodyBones.LeftUpperLeg); info.thighR = Idx(HumanBodyBones.RightUpperLeg);
            info.calfL = Idx(HumanBodyBones.LeftLowerLeg); info.calfR = Idx(HumanBodyBones.RightLowerLeg);
            info.footL = Idx(HumanBodyBones.LeftFoot); info.footR = Idx(HumanBodyBones.RightFoot);
            info.armUpL = Idx(HumanBodyBones.LeftUpperArm); info.armUpR = Idx(HumanBodyBones.RightUpperArm);
            info.foreL = Idx(HumanBodyBones.LeftLowerArm); info.foreR = Idx(HumanBodyBones.RightLowerArm);
            info.handL = Idx(HumanBodyBones.LeftHand); info.handR = Idx(HumanBodyBones.RightHand);
            int head = Idx(HumanBodyBones.Head);
            if (info.hips < 0 || head < 0 || info.thighL < 0 || info.thighR < 0 || info.footL < 0 || info.footR < 0) return null;

            Vector3 H = info.boneBindPos[info.hips], HD = info.boneBindPos[head];
            Vector3 F = (info.boneBindPos[info.footL] + info.boneBindPos[info.footR]) * 0.5f;
            info.up = (HD - H).normalized;
            info.height = Vector3.Distance(HD, F) * 1.15f;
            var lat = info.boneBindPos[info.thighR] - info.boneBindPos[info.thighL];
            info.lateral = Vector3.ProjectOnPlane(lat, info.up).normalized;
            info.forward = Vector3.Cross(info.lateral, info.up).normalized;

            // 每节骨骼的"延续"子骨骼（用来确定骨骼的轴线）：选方向和父→自己最一致的那个子骨骼
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && !index.ContainsKey(bones[i])) index[bones[i]] = i;
            info.boneChild = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                info.boneChild[i] = -1;
                if (bones[i] == null) continue;
                Vector3 pos = info.boneBindPos[i];
                Vector3 dirIn = info.up;
                if (bones[i].parent != null && index.TryGetValue(bones[i].parent, out int pi)) { var d = pos - info.boneBindPos[pi]; if (d.sqrMagnitude > 1e-10f) dirIn = d.normalized; }
                float best = -2f;
                foreach (Transform c in bones[i])
                {
                    if (!index.TryGetValue(c, out int ci)) continue;
                    var d = info.boneBindPos[ci] - pos;
                    if (d.sqrMagnitude < 1e-10f) continue;
                    float s = Vector3.Dot(d.normalized, dirIn);
                    if (s > best) { best = s; info.boneChild[i] = ci; }
                }
            }
            return info;
        }

        static int Dominant(BoneWeight w)
        {
            int b = w.boneIndex0; float m = w.weight0;
            if (w.weight1 > m) { m = w.weight1; b = w.boneIndex1; }
            if (w.weight2 > m) { m = w.weight2; b = w.boneIndex2; }
            if (w.weight3 > m) { b = w.boneIndex3; }
            return b;
        }

        /// <summary>沿骨骼的位置（0 = 骨骼起点，1 = 下一节骨骼起点）。</summary>
        static float Along(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float l2 = ab.sqrMagnitude;
            return l2 < 1e-10f ? 0f : Vector3.Dot(p - a, ab) / l2;
        }

        public static Mesh Build(BodyInfo info, ClothingLayer layer)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var bws = new List<BoneWeight>();
            var tris = new List<int>();
            float off = info.height * layer.offset;
            float h = info.height;
            float cut = layer.legCut <= 0f ? 1f : layer.legCut;
            bool cutShin = (layer.mask & ClothRegion.Shin) != 0, cutThigh = !cutShin && (layer.mask & ClothRegion.Thigh) != 0;

            // ---- 贴身部分：按骨骼区域挑出顶点
            var mask = layer.mask;
            if (layer.skirtTo > 0f) mask &= ~(ClothRegion.Thigh | ClothRegion.Shin);   // 下摆由筒子负责
            var remap = new int[info.verts.Length];
            for (int i = 0; i < remap.Length; i++)
            {
                remap[i] = -1;
                int b = Dominant(info.weights[i]);
                if (b < 0 || b >= info.boneRegion.Length) continue;
                var r = info.boneRegion[b];
                if ((mask & r) == 0) continue;
                var p = info.verts[i];
                if (cut < 0.999f)
                {
                    if (cutThigh && r == ClothRegion.Thigh)
                    {
                        bool left = b == info.thighL;
                        float t = Along(p, info.boneBindPos[left ? info.thighL : info.thighR], info.boneBindPos[left ? info.calfL : info.calfR]);
                        if (t > cut) continue;
                    }
                    if (cutShin && r == ClothRegion.Shin)
                    {
                        bool left = b == info.calfL;
                        float t = Along(p, info.boneBindPos[left ? info.calfL : info.calfR], info.boneBindPos[left ? info.footL : info.footR]);
                        if (t > cut) continue;
                    }
                }
                remap[i] = verts.Count;
                var n = i < info.normals.Length ? info.normals[i] : Vector3.zero;
                verts.Add(p + n * off);
                norms.Add(n);
                float side = Vector3.Dot(p, info.lateral), front = Vector3.Dot(p, info.forward), up = Vector3.Dot(p, info.up);
                uvs.Add(new Vector2((side + front) / h * 9f, up / h * 14f));
                bws.Add(info.weights[i]);
            }
            for (int i = 0; i + 2 < info.tris.Length; i += 3)
            {
                int a = remap[info.tris[i]], b = remap[info.tris[i + 1]], c = remap[info.tris[i + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
            }

            // ---- 下摆筒子：把两条腿包在一起（裆部连着），左半边跟左腿、右半边跟右腿
            if (layer.skirtTo > 0f && info.calfL >= 0 && info.calfR >= 0) AddSkirt(info, layer, off, verts, norms, uvs, bws, tris);

            if (tris.Count == 0) return null;
            var mesh = new Mesh { name = "Cloth_" + layer.mask };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = bws.ToArray();
            mesh.bindposes = info.mesh.bindposes;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddSkirt(BodyInfo info, ClothingLayer layer, float off, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> bws, List<int> tris)
        {
            const int N = 22;
            float h = info.height;
            Vector3 L0 = info.boneBindPos[info.thighL], L1 = info.boneBindPos[info.calfL], L2 = info.boneBindPos[info.footL];
            Vector3 R0 = info.boneBindPos[info.thighR], R1 = info.boneBindPos[info.calfR], R2 = info.boneBindPos[info.footR];
            Vector3 LegPoint(Vector3 a0, Vector3 a1, Vector3 a2, float f)
            {
                if (f < 0f) return a0 + (a0 - a1) * (-f * 2f);
                return f <= 0.5f ? Vector3.Lerp(a0, a1, f / 0.5f) : Vector3.Lerp(a1, a2, (f - 0.5f) / 0.5f);
            }
            float start = -0.1f, end = Mathf.Clamp(layer.skirtTo, 0.2f, 1f);
            int rings = Mathf.Max(2, Mathf.CeilToInt((end - start) / 0.05f) + 1);
            int baseIndex = verts.Count;
            for (int k = 0; k < rings; k++)
            {
                float f = Mathf.Lerp(start, end, k / (float)(rings - 1));
                Vector3 pl = LegPoint(L0, L1, L2, f), pr = LegPoint(R0, R1, R2, f);
                Vector3 c = (pl + pr) * 0.5f;
                float flare = Mathf.Max(0f, f) * 0.05f * h;
                float rx = Vector3.Distance(pl, pr) * 0.5f + 0.075f * h + off + flare;
                float rz = 0.085f * h + off + flare * 0.8f;
                float wh = Mathf.Clamp01(1f - (f - start) / 0.3f);
                float calf = Mathf.Clamp01((f - 0.5f) / 0.3f) * 0.6f;
                for (int j = 0; j < N; j++)
                {
                    float a = j / (float)N * Mathf.PI * 2f;
                    float s = Mathf.Cos(a);
                    Vector3 dir = info.lateral * s + info.forward * Mathf.Sin(a);
                    verts.Add(c + info.lateral * (s * rx) + info.forward * (Mathf.Sin(a) * rz));
                    norms.Add(dir.normalized);
                    uvs.Add(new Vector2(j / (float)N * 5f, -f * 6f));
                    float wr = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.6f, 0.6f, s)), wl = 1f - wr;
                    var list = new List<(int b, float w)>
                    {
                        (info.hips, wh),
                        (info.thighR, wr * (1f - wh) * (1f - calf)), (info.thighL, wl * (1f - wh) * (1f - calf)),
                        (info.calfR, wr * (1f - wh) * calf), (info.calfL, wl * (1f - wh) * calf),
                    };
                    list.Sort((x, y) => y.w.CompareTo(x.w));
                    float sum = 0f; for (int q = 0; q < 4; q++) sum += list[q].w;
                    if (sum <= 1e-5f) sum = 1f;
                    bws.Add(new BoneWeight
                    {
                        boneIndex0 = list[0].b, weight0 = list[0].w / sum,
                        boneIndex1 = list[1].b, weight1 = list[1].w / sum,
                        boneIndex2 = list[2].b, weight2 = list[2].w / sum,
                        boneIndex3 = list[3].b, weight3 = list[3].w / sum,
                    });
                }
            }
            for (int k = 0; k < rings - 1; k++)
                for (int j = 0; j < N; j++)
                {
                    int a = baseIndex + k * N + j, b = baseIndex + k * N + (j + 1) % N;
                    int c = a + N, d = b + N;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
        }

        // ------------------------------------------------------------------ body shape
        /// <summary>各部位粗细：build 0 = 骨瘦如柴，1 = 壮汉（原模型）；fat 让肚子、大腿变粗。</summary>
        static float Factor(ClothRegion r, float build, float fat)
        {
            switch (r)
            {
                case ClothRegion.Torso: return Mathf.Lerp(0.78f, 1f, build) + 0.12f * fat;
                case ClothRegion.Hips: return Mathf.Lerp(0.86f, 1f, build) + 0.15f * fat;
                case ClothRegion.UpperArm: return Mathf.Lerp(0.58f, 1f, build) + 0.15f * fat;
                case ClothRegion.Forearm: return Mathf.Lerp(0.66f, 1f, build) + 0.08f * fat;
                case ClothRegion.Thigh: return Mathf.Lerp(0.7f, 1f, build) + 0.2f * fat;
                case ClothRegion.Shin: return Mathf.Lerp(0.78f, 1f, build) + 0.08f * fat;
                case ClothRegion.Neck: return Mathf.Lerp(0.78f, 1f, build) + 0.1f * fat;
                default: return 1f;
            }
        }

        /// <summary>
        /// 改变身材：每个顶点按蒴皮权重，朝各自骨骼的轴线缩进 / 放出（权重混合，关节处平滑过渡）。
        /// 胖的时候肚子往前多鼓一些。返回新的顶点数组。
        /// </summary>
        public static Vector3[] Deform(BodyInfo info, float build, float fat)
        {
            var src = info.verts;
            var dst = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var p = src[i];
                var w = info.weights[i];
                Vector3 sum = Vector3.zero; float ws = 0f;
                void Add(int b, float ww)
                {
                    if (ww <= 0f || b < 0 || b >= info.boneRegion.Length) return;
                    var r = info.boneRegion[b];
                    float f = Factor(r, build, fat);
                    Vector3 q;
                    int c = info.boneChild[b];
                    Vector3 a = info.boneBindPos[b];
                    if (c >= 0)
                    {
                        Vector3 e = info.boneBindPos[c];
                        float t = Mathf.Clamp01(Along(p, a, e));
                        q = a + (e - a) * t;
                    }
                    else q = a;
                    var d = p - q;
                    var np = q + d * f;
                    if (fat > 0f && (r == ClothRegion.Torso || r == ClothRegion.Hips))
                    {
                        float fw = Vector3.Dot(d, info.forward);
                        if (fw > 0f) np += info.forward * fw * 0.45f * fat;
                    }
                    sum += np * ww; ws += ww;
                }
                Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                dst[i] = ws > 0f ? sum / ws : p;
            }
            return dst;
        }

        // ------------------------------------------------------------------ fabric patterns
        static readonly Dictionary<ClothPattern, Texture2D> Patterns = new Dictionary<ClothPattern, Texture2D>();

        /// <summary>布料花纹（白底灰度图，着色器里乘以衣服颜色）。</summary>
        public static Texture2D Pattern(ClothPattern p)
        {
            if (Patterns.TryGetValue(p, out var t) && t != null) return t;
            const int n = 32;
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Cloth_" + p };
            var px = new Color[n * n];
            var rng = new System.Random((int)p * 31 + 7);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 1f;
                    float noise = (float)rng.NextDouble();
                    switch (p)
                    {
                        case ClothPattern.Denim: v = ((x + y) % 4 == 0 ? 0.8f : 1f) - (noise < 0.15f ? 0.08f : 0f); break;
                        case ClothPattern.Plaid: v = (x % 16 < 3 ? 0.72f : 1f) * (y % 16 < 3 ? 0.72f : 1f) * (x % 8 == 5 || y % 8 == 5 ? 1.12f : 1f); break;
                        case ClothPattern.Stripe: v = y % 8 < 3 ? 0.75f : 1f; break;
                        case ClothPattern.Knit: v = x % 4 == 0 ? 0.8f : (y % 2 == 0 && x % 4 == 2 ? 0.92f : 1f); break;
                        case ClothPattern.Quilted: v = y % 10 == 0 ? 0.65f : y % 10 == 1 ? 0.82f : y % 10 == 5 ? 1.08f : 1f; break;
                        case ClothPattern.Leather: v = noise < 0.12f ? 0.88f : noise > 0.95f ? 1.08f : 1f; break;
                        default: v = noise < 0.1f ? 0.94f : 1f; break;
                    }
                    px[y * n + x] = new Color(v, v, v, 1f);
                }
            t.SetPixels(px);
            t.Apply();
            Patterns[p] = t;
            return t;
        }
    }
}
