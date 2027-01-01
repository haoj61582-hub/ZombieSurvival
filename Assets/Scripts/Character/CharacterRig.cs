using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvival.Character
{
    [Serializable] public class PartJoint { public string name; public int x; public int y; }
    [Serializable] public class PartEntry { public string name; public int w; public int h; public int pivotX; public int pivotY; public PartJoint[] joints; }
    [Serializable] public class PartDatabase { public int scale; public PartEntry[] parts; }

    /// <summary>
    /// 拼装式角色：躯干 + 大胳膊 + 小胳膊 + 大腿 + 小腿 + 脚（+ 临时头部），各部件独立 Sprite，
    /// 换装时只需替换对应部件的 Sprite。根节点 = 脖子。
    /// 两个朝向：正侧面（默认朝右下）和背侧面（默认朝右上），左边用水平镜像。
    /// </summary>
    public class CharacterRig : MonoBehaviour
    {
        [Header("部件 Sprite（正侧面）")]
        public Sprite torso;
        public Sprite upperArm;
        public Sprite foreArm;
        public Sprite thigh;
        public Sprite shin;
        public Sprite foot;

        [Header("背侧面专用（为空则用正侧面）")]
        public Sprite torsoBack;
        public Sprite footBack;

        [Header("头部（临时占位，可为空）")]
        public Sprite headFront;
        public Sprite headBack;
        public Vector2 headOffset = new Vector2(0f, 0.16f);

        [Header("关节位置（Unity 单位，相对父部件轴心）")]
        public Vector2 shoulderNear;
        public Vector2 shoulderFar;
        public Vector2 hipNear;
        public Vector2 hipFar;
        public Vector2 upperArmEnd;
        public Vector2 foreArmEnd;
        public Vector2 thighEnd;
        public Vector2 shinEnd;

        [Header("显示")]
        [Range(0.5f, 1f)] public float farTint = 0.78f;
        [Tooltip("整体肤色染色（丧尸用偏绿的颜色）")]
        public Color skinTint = Color.white;
        public bool faceLeft;
        public bool showBack;

        [Header("动画")]
        [Tooltip("勾选后由其他脚本（如 PlayerController）驱动 phase / moveBlend / crouch")]
        public bool externalDrive;
        public bool walk = true;
        public float walkSpeed = 7f;
        public float swing = 24f;
        public float bob = 0.02f;
        [HideInInspector] public float phase;
        [HideInInspector] public float moveBlend;
        [HideInInspector] public float crouch;
        [HideInInspector] public float armRaise;

        Transform _torso, _uaN, _faN, _uaF, _faF, _thN, _shN, _thF, _shF, _ftN, _ftF;
        SpriteRenderer _torsoR, _ftNR, _ftFR, _headR, _faNR;
        bool _builtBack;

        void Awake() { Rebuild(); }

        public void Rebuild()
        {
            Clear();
            if (GetComponent<SortingGroup>() == null) gameObject.AddComponent<SortingGroup>();

            _torso = Part("Torso", torso, transform, Vector2.zero, 10, 1f, out _torsoR);
            _uaF = Part("UpperArm_Far", upperArm, _torso, shoulderFar, 0, farTint, out _);
            _faF = Part("ForeArm_Far", foreArm, _uaF, upperArmEnd, 1, farTint, out _);
            _thF = Part("Thigh_Far", thigh, _torso, hipFar, 2, farTint, out _);
            _shF = Part("Shin_Far", shin, _thF, thighEnd, 3, farTint, out _);
            _ftF = Part("Foot_Far", foot, _shF, shinEnd, 4, farTint, out _ftFR);
            _thN = Part("Thigh_Near", thigh, _torso, hipNear, 5, 1f, out _);
            _shN = Part("Shin_Near", shin, _thN, thighEnd, 6, 1f, out _);
            _ftN = Part("Foot_Near", foot, _shN, shinEnd, 7, 1f, out _ftNR);
            _uaN = Part("UpperArm_Near", upperArm, _torso, shoulderNear, 11, 1f, out _);
            _faN = Part("ForeArm_Near", foreArm, _uaN, upperArmEnd, 12, 1f, out _faNR);
            _headR = null;
            if (headFront != null) Part("Head", headFront, _torso, headOffset, 13, 1f, out _headR);
            _builtBack = !showBack;
            ApplyView();
            ApplyPose(0f, 0f, 0f);
        }

        /// <summary>删除已生成的部件（包括之前保存在场景里的）。</summary>
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (!c.name.StartsWith("Torso")) continue;
                c.name = "Torso_removed";
                c.SetParent(null, false);
                if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject);
            }
            _torso = null;
        }

        Transform Part(string n, Sprite s, Transform parent, Vector2 localPos, int order, float tint, out SpriteRenderer sr)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = new Color(tint * skinTint.r, tint * skinTint.g, tint * skinTint.b, 1f);
            return go.transform;
        }

        public void ApplyView()
        {
            if (_builtBack == showBack || _torsoR == null) return;
            _builtBack = showBack;
            _torsoR.sprite = showBack && torsoBack != null ? torsoBack : torso;
            var f = showBack && footBack != null ? footBack : foot;
            if (_ftNR != null) _ftNR.sprite = f;
            if (_ftFR != null) _ftFR.sprite = f;
            if (_headR != null) _headR.sprite = showBack && headBack != null ? headBack : headFront;
            // 背对镜头时（朝右上），靠近镜头的是屏幕右侧的肩和胯：
            // 躯干水平镜像，近侧四肢挂到右边，远侧四肢挂到左边（脚尖仍朝右）。
            _torsoR.flipX = showBack;
            if (_uaN != null) _uaN.localPosition = Mirror(shoulderNear);
            if (_uaF != null) _uaF.localPosition = Mirror(shoulderFar);
            if (_thN != null) _thN.localPosition = Mirror(hipNear);
            if (_thF != null) _thF.localPosition = Mirror(hipFar);
        }

        Vector3 Mirror(Vector2 v) { return showBack ? new Vector3(-v.x, v.y, 0f) : new Vector3(v.x, v.y, 0f); }

        void Update()
        {
            var sc = transform.localScale;
            sc.x = Mathf.Abs(sc.x) * (faceLeft ? -1f : 1f);
            transform.localScale = sc;
            ApplyView();
            if (_torso == null) return;
            if (!externalDrive)
            {
                phase = Time.time * walkSpeed;
                moveBlend = walk ? 1f : 0f;
            }
            ApplyPose(phase, moveBlend, crouch);
        }

        /// <summary>按相位（弧度）摆出走路姿势，编辑器截图用。</summary>
        public void SampleWalk(float ph) { ApplyPose(ph, 1f, 0f); }

        public void ApplyPose(float ph, float blend, float crouchAmount)
        {
            if (_torso == null) return;
            float s = Mathf.Sin(ph) * blend, c = Mathf.Cos(ph);
            float cN = Mathf.Max(0f, c) * blend, cF = Mathf.Max(0f, -c) * blend;
            float k = crouchAmount;
            Rot(_thN, s * swing + 28f * k);
            Rot(_shN, -cN * swing * 1.2f - 50f * k);
            Rot(_thF, -s * swing + 22f * k);
            Rot(_shF, -cF * swing * 1.2f - 46f * k);
            float ar = armRaise * 72f;
            Rot(_uaN, Mathf.Lerp(-s * swing * 0.8f + 4f * (1f - blend) + 18f * k, ar + Mathf.Sin(ph * 0.5f) * 4f, armRaise));
            Rot(_faN, Mathf.Lerp(10f * blend + Mathf.Max(0f, -s) * 15f + 20f * k - 2f * (1f - blend), 6f, armRaise));
            Rot(_uaF, Mathf.Lerp(s * swing * 0.8f - 4f * (1f - blend) + 14f * k, ar - 6f + Mathf.Cos(ph * 0.5f) * 4f, armRaise));
            Rot(_faF, Mathf.Lerp(10f * blend + Mathf.Max(0f, s) * 15f + 20f * k + 2f * (1f - blend), 6f, armRaise));
            _torso.localPosition = new Vector3(0f, Mathf.Abs(c) * bob * blend - 0.17f * k, 0f);
            _torso.localRotation = Quaternion.Euler(0f, 0f, -8f * k);
            if (_ftN != null) _ftN.rotation = transform.rotation;
            if (_ftF != null) _ftF.rotation = transform.rotation;
        }

        static void Rot(Transform t, float z) { if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, z); }
    }
}
