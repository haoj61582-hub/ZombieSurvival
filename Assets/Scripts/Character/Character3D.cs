using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvival.Gameplay;
using ZombieSurvival.World;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// 3D 低多边形人物（类似《僵尸毁灭工程》的人物风格）：身体各部位是用截面放样生成的圆润网格，
    /// 脸是一张贴图（可换脸），头发是单独网格（可换发型），衣服是套在身体外面的一层网格（可换装）。
    /// 外观数据见 <see cref="CharacterAppearance"/>，修改后调用 ApplyAppearance() 重建。
    ///
    /// 放在 2D 世界里：模型向镜头倾斜（斜俯视），可以 360° 平滑转向；动画全部用代码驱动关节。
    /// 深度被着色器压缩，配合 SortingGroup 按脚底 Y 坐标和 2D 建筑正确前后遮挡。
    /// </summary>
    public partial class Character3D : MonoBehaviour
    {
        [Header("外观")]
        public CharacterAppearance appearance;
        [Tooltip("有美术模型资源时优先使用（否则用代码生成的占位模型）")]
        public bool useArtModels = true;
        public float modelScale = 1.15f;
        [Tooltip("人物身高（格）。一层楼的墙高 2 格")]
        public float targetHeight = 1.5f;
        [HideInInspector] public float tilt = 90f;

        [Header("朝向（世界 2D 方向）")]
        public Vector2 facing = new Vector2(0f, -1f);
        public float turnSpeed = 14f;

        [Header("动画参数（由控制脚本驱动）")]
        public float phase, moveBlend, crouch, swing = 24f, bob = 0.03f;
        public float armRaise, aim, punch, punchFar, guard, charge, bite;
        public bool dead;

        public bool female => appearance != null && appearance.female;
        public bool zombie => appearance != null && appearance.zombie;

        // compatibility with the old 2D rig API (ignored)
        [HideInInspector] public bool externalDrive = true, showBack, faceLeft;

        Transform _tilt, _yaw, _pelvis, _spine, _neck, _shR, _shL, _elR, _elL, _wrR, _wrL, _hipR, _hipL, _knR, _knL, _anR, _anL, _gun;
        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Color> _baseColors = new List<Color>();
        readonly List<Texture> _textures = new List<Texture>();
        /// <summary>身体部位名 → (所在关节, 截面数据)。衣服按这里的部位名生成外壳。</summary>
        readonly Dictionary<string, (Transform parent, R[] rings, bool alongZ)> _parts = new Dictionary<string, (Transform, R[], bool)>();
        MaterialPropertyBlock _mpb;
        float _yawDeg, _flashT, _deadPitch;
        FloorAgent _floorAgent;
        Vector2 _deadDir;

        static Material _mat;
        static Mesh _cube;
        static Sprite _shadow;
        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Texture2D> FaceCache = new Dictionary<string, Texture2D>();

        /// <summary>给角色根节点挂上 3D 模型。</summary>
        public static Character3D Attach(Transform root, bool female, bool zombie)
        {
            var old = root.Find("Rig");   // 旧场景里残留的 2D 拼装角色节点
            if (old != null)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            var go = new GameObject("Model3D");
            go.transform.SetParent(root, false);
            var c = go.AddComponent<Character3D>();
            c.appearance = CharacterAppearance.Default(female, zombie);
            c.ApplyAppearance();
            if (root.GetComponent<SortingGroup>() == null) root.gameObject.AddComponent<SortingGroup>();
            return c;
        }

        // ================================================================== body shape data
        /// <summary>放样截面：a = 沿轴位置，rx/rz = 椭圆半径，cz/cx = 截面中心偏移。</summary>
        public struct R
        {
            public float a, rx, rz, cz, cx;
            public R(float a, float rx, float rz, float cz = 0f, float cx = 0f) { this.a = a; this.rx = rx; this.rz = rz; this.cz = cz; this.cx = cx; }
        }

        static readonly R[] UpperArm = { new R(0.02f, .058f, .056f), new R(-.05f, .068f, .064f), new R(-.15f, .058f, .055f), new R(-.27f, .049f, .047f), new R(-.31f, .044f, .043f) };
        static readonly R[] Forearm = { new R(0.01f, .049f, .047f), new R(-.06f, .055f, .05f), new R(-.2f, .041f, .037f), new R(-.275f, .033f, .029f) };
        static readonly R[] Hand = { new R(0.005f, .033f, .024f), new R(-.04f, .043f, .022f), new R(-.085f, .040f, .02f), new R(-.11f, .024f, .015f) };
        static readonly R[] Thigh = { new R(0.03f, .086f, .086f), new R(-.08f, .09f, .088f), new R(-.25f, .071f, .07f), new R(-.42f, .055f, .055f), new R(-.45f, .05f, .05f) };
        static readonly R[] Shin = { new R(0.01f, .055f, .055f), new R(-.12f, .061f, .064f, -.01f), new R(-.31f, .044f, .044f), new R(-.42f, .036f, .036f) };
        static readonly R[] Foot = { new R(-.065f, .036f, .03f, -.035f), new R(-.03f, .045f, .042f, -.03f), new R(.05f, .048f, .035f, -.045f), new R(.14f, .044f, .025f, -.055f), new R(.17f, .028f, .014f, -.058f) };
        static readonly R[] Pelvis = { new R(-.13f, .09f, .075f), new R(-.07f, .15f, .1f), new R(.02f, .163f, .105f), new R(.08f, .155f, .1f) };
        static readonly R[] TorsoM = { new R(-.02f, .155f, .1f), new R(.1f, .14f, .095f), new R(.2f, .15f, .105f, .005f), new R(.32f, .175f, .115f, .01f), new R(.42f, .185f, .108f), new R(.49f, .168f, .095f), new R(.535f, .085f, .068f), new R(.56f, .05f, .05f) };
        static readonly R[] TorsoF = { new R(-.02f, .16f, .1f), new R(.1f, .125f, .085f), new R(.2f, .133f, .093f), new R(.29f, .148f, .118f, .022f), new R(.36f, .148f, .118f, .022f), new R(.43f, .158f, .1f), new R(.49f, .148f, .09f), new R(.535f, .078f, .064f), new R(.56f, .048f, .048f) };
        static readonly R[] Neck = { new R(-.02f, .05f, .05f), new R(.07f, .047f, .047f) };
        static readonly R[] Head = { new R(.04f, .04f, .045f), new R(.07f, .075f, .08f, .015f), new R(.12f, .095f, .105f, .01f), new R(.19f, .103f, .115f), new R(.26f, .098f, .11f, -.005f), new R(.31f, .075f, .085f, -.01f), new R(.335f, .035f, .04f, -.01f) };

        // ================================================================== build
        /// <summary>按 appearance 重建整个模型（换脸、换发型、换衣服后调用）。</summary>
        public void ApplyAppearance()
        {
            if (appearance == null) appearance = CharacterAppearance.Default(false, false);
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _renderers.Clear(); _baseColors.Clear(); _textures.Clear(); _parts.Clear();
            if (_mat == null)
            {
                var sh = Shader.Find("ZombieSurvival/CharacterToon");
                _mat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            }
            if (_cube == null) _cube = MakeCube();
            _mpb = new MaterialPropertyBlock();
            var a = appearance;
            bool fem = a.female;
            Color skin = a.skin, skinDark = a.skin * 0.93f;
            skinDark.a = 1f;

            // blob shadow
            var sgo = new GameObject("Shadow");
            sgo.transform.SetParent(transform, false);
            var ssr = sgo.AddComponent<SpriteRenderer>();
            sgo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            ssr.sprite = _shadow != null ? _shadow : (_shadow = MakeShadow());
            ssr.color = new Color(0f, 0f, 0f, 0.35f);
            ssr.sortingOrder = -5;

            _tilt = Node("Tilt", transform, Vector3.zero);
            // 等距世界里高度朝 -Z：模型的 +Y（头顶方向）转到 -Z，模型的 +Z（正前方）转到世界 +Y（北）
            _tilt.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            modelScale = targetHeight / 1.75f;
            _tilt.localScale = Vector3.one * modelScale;
            _yaw = Node("Yaw", _tilt, Vector3.zero);

            // real artist-made model + animations when the character library is available
            var lib = CharacterLibrary.Instance;
            if (useArtModels && lib != null && (fem ? lib.femaleModel : lib.maleModel) != null && BuildFromLibrary(lib))
            {
                _yawDeg = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg;
                return;
            }
            _useLib = false;

            _pelvis = Node("Pelvis", _yaw, new Vector3(0f, 0.95f, 0f));
            Part("Pelvis", _pelvis, Pelvis, false, skin);
            _spine = Node("Spine", _pelvis, new Vector3(0f, 0.06f, 0f));
            var torso = fem ? TorsoF : TorsoM;
            Part("Torso", _spine, torso, false, skin);
            _parts["Chest"] = (_spine, Slice(torso, fem ? .25f : .26f, .41f), false);
            if (a.zombie) Box(_spine, new Vector3(0.07f, 0.22f, 0.105f), new Vector3(0.09f, 0.07f, 0.01f), new Color(0.42f, 0.1f, 0.08f));

            _neck = Node("Neck", _spine, new Vector3(0f, 0.53f, 0f));
            Part("Neck", _neck, Neck, false, skin);
            Part("Head", _neck, Head, false, skin);
            // nose and ears
            Box(_neck, new Vector3(0f, 0.165f, 0.118f), new Vector3(0.03f, 0.045f, 0.03f), skinDark);
            Box(_neck, new Vector3(0.102f, 0.17f, 0f), new Vector3(0.022f, 0.05f, 0.035f), skinDark);
            Box(_neck, new Vector3(-0.102f, 0.17f, 0f), new Vector3(0.022f, 0.05f, 0.035f), skinDark);
            // face (swappable texture)
            FaceQuad(_neck, a);
            BuildHair(a);

            float sw = fem ? 0.21f : 0.235f;
            _shR = Node("ShoulderR", _spine, new Vector3(sw, 0.465f, 0f));
            _shL = Node("ShoulderL", _spine, new Vector3(-sw, 0.465f, 0f));
            foreach (var sh in new[] { _shR, _shL })
            {
                string side = sh == _shR ? "R" : "L";
                Part("UpperArm" + side, sh, UpperArm, false, skin);
                var el = Node("Elbow", sh, new Vector3(0f, -0.30f, 0f));
                Part("Forearm" + side, el, Forearm, false, skin);
                var wr = Node("Wrist", el, new Vector3(0f, -0.27f, 0f));
                Part("Hand" + side, wr, Hand, false, skin);
                Box(wr, new Vector3(side == "R" ? -0.03f : 0.03f, -0.035f, 0.02f), new Vector3(0.022f, 0.05f, 0.024f), skin);   // thumb
                if (sh == _shR)
                {
                    _elR = el; _wrR = wr;
                    _gun = Node("Pistol", wr, new Vector3(0f, -0.06f, 0.03f));
                    Box(_gun, new Vector3(0f, -0.1f, 0f), new Vector3(0.045f, 0.22f, 0.065f), new Color(0.14f, 0.14f, 0.16f));
                    Box(_gun, new Vector3(0f, 0.0f, -0.045f), new Vector3(0.04f, 0.06f, 0.09f), new Color(0.2f, 0.2f, 0.22f));
                    _gun.gameObject.SetActive(false);
                }
                else { _elL = el; _wrL = wr; }
            }

            _hipR = Node("HipR", _pelvis, new Vector3(0.09f, -0.06f, 0f));
            _hipL = Node("HipL", _pelvis, new Vector3(-0.09f, -0.06f, 0f));
            foreach (var hp in new[] { _hipR, _hipL })
            {
                string side = hp == _hipR ? "R" : "L";
                Part("Thigh" + side, hp, Thigh, false, skin);
                var kn = Node("Knee", hp, new Vector3(0f, -0.43f, 0f));
                Part("Shin" + side, kn, Shin, false, skin);
                var an = Node("Ankle", kn, new Vector3(0f, -0.42f, 0f));
                Part("Foot" + side, an, Foot, true, skinDark);
                if (hp == _hipR) { _knR = kn; _anR = an; } else { _knL = kn; _anL = an; }
            }

            // clothes: one shell per covered body part
            foreach (var item in a.clothes)
            {
                if (item == null || item.covers == null) continue;
                foreach (var partName in item.covers)
                {
                    if (!_parts.TryGetValue(partName, out var p)) continue;
                    var rings = p.rings;
                    if (item.slot == ClothingSlot.Underwear && partName == "Pelvis") rings = Slice(Pelvis, -.14f, .05f);
                    AddMesh(p.parent, Loft(item.name + partName + fem, rings, p.alongZ, 12, item.thickness), item.color, null);
                }
                // boxer legs for the male underwear
                if (item.slot == ClothingSlot.Underwear && !fem)
                    foreach (var side in new[] { "R", "L" })
                        if (_parts.TryGetValue("Thigh" + side, out var t))
                            AddMesh(t.parent, Loft("boxer" + side, Slice(Thigh, -.16f, .03f), false, 12, item.thickness), item.color, null);
            }

            _yawDeg = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg;
            LateUpdate();
        }

        void BuildHair(CharacterAppearance a)
        {
            if (a.hairStyle == HairStyle.Bald) return;
            Color hc = a.hair;
            // cap over the top of the head
            var cap = new[] { new R(.235f, .108f, .121f, -.004f), new R(.28f, .1f, .113f, -.008f), new R(.315f, .08f, .09f, -.012f), new R(.345f, .035f, .04f, -.012f) };
            AddMesh(_neck, Loft("hairCap", cap, false, 12, 0.006f), hc, null);
            // back of the head (half shell, behind the ears)
            float bottom = a.hairStyle == HairStyle.Long ? -0.06f : 0.1f;
            var back = new[] { new R(bottom, .1f, .1f, -.03f), new R(.14f, .108f, .118f, -.012f), new R(.2f, .111f, .123f, -.004f), new R(.25f, .107f, .12f, -.006f) };
            AddMesh(_neck, LoftArc("hairBack" + a.hairStyle, back, 0.006f, 160f, 380f), hc, null);
            if (a.hairStyle == HairStyle.Ponytail)
            {
                var tail = Node("Ponytail", _neck, new Vector3(0f, 0.22f, -0.12f));
                tail.localRotation = Quaternion.Euler(25f, 0f, 0f);
                AddMesh(tail, Loft("ponytail", new[] { new R(0.02f, .025f, .025f), new R(-.06f, .035f, .03f), new R(-.15f, .024f, .022f), new R(-.19f, .01f, .01f) }, false, 8, 0f), hc, null);
            }
            if (a.hairStyle == HairStyle.Messy)
            {
                Box(_neck, new Vector3(0.05f, 0.33f, 0.02f), new Vector3(0.05f, 0.04f, 0.06f), hc);
                Box(_neck, new Vector3(-0.06f, 0.32f, -0.03f), new Vector3(0.05f, 0.04f, 0.05f), hc);
            }
            // fringe so the forehead isn't bald
            if (a.hairStyle != HairStyle.Messy)
                AddMesh(_neck, LoftArc("fringe", new[] { new R(.24f, .104f, .117f, -.004f), new R(.275f, .1f, .113f, -.008f) }, 0.008f, 20f, 160f), hc, null);
        }

        void FaceQuad(Transform parent, CharacterAppearance a)
        {
            var key = $"{a.faceId}_{a.zombie}_{a.female}_{ColorUtility.ToHtmlStringRGB(a.skin)}_{ColorUtility.ToHtmlStringRGB(a.hair)}";
            if (!FaceCache.TryGetValue(key, out var tex)) FaceCache[key] = tex = MakeFaceTexture(a);
            var go = new GameObject("Face");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.185f, 0.122f);
            go.transform.localScale = new Vector3(0.17f, 0.13f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            _renderers.Add(mr); _baseColors.Add(Color.white); _textures.Add(tex);
        }

        static R[] Slice(R[] src, float from, float to)
        {
            var list = new List<R>();
            for (int i = 0; i < src.Length; i++) if (src[i].a >= from - 1e-4f && src[i].a <= to + 1e-4f) list.Add(src[i]);
            if (list.Count < 2) list = new List<R>(src);
            return list.ToArray();
        }

        Transform Node(string n, Transform parent, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        void Part(string name, Transform parent, R[] rings, bool alongZ, Color color)
        {
            _parts[name] = (parent, rings, alongZ);
            AddMesh(parent, Loft(name + "_" + (rings == TorsoF ? "f" : "m"), rings, alongZ, 12, 0f), color, null);
        }

        void AddMesh(Transform parent, Mesh mesh, Color color, Texture tex)
        {
            var go = new GameObject("Mesh");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _renderers.Add(mr); _baseColors.Add(color); _textures.Add(tex);
        }

        void Box(Transform parent, Vector3 pos, Vector3 size, Color color)
        {
            var go = new GameObject("Box");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            _renderers.Add(mr); _baseColors.Add(color); _textures.Add(null);
        }

        // ================================================================== public api
        public void SetHandItem(bool pistol)
        {
            if (_useLib) { LibSetHeld(pistol ? 1 : 0, 0f, default); return; }
            if (_gun != null && _gun.gameObject.activeSelf != pistol) _gun.gameObject.SetActive(pistol);
        }

        /// <summary>手上拿的东西：kind 0 = 空手，1 = 手枪，2 = 近战武器（length = 长度，格）。</summary>
        public void SetHeld(int kind, float length, Color color)
        {
            if (_useLib) { LibSetHeld(kind, length, color); return; }
            if (_gun != null && _gun.gameObject.activeSelf != (kind == 1)) _gun.gameObject.SetActive(kind == 1);
        }

        /// <summary>播放一次挥动武器的动作。</summary>
        public void PlaySwing(float duration) { if (_useLib) LibPlaySwing(duration); }

        /// <summary>左手拿的东西：0 = 空手，1 = 手电筒（lit = 开着）。</summary>
        public void SetLeftHeld(int kind, bool lit) { if (_useLib) LibSetLeft(kind, lit); }

        [Header("穿着（由物品栏设置）")]
        [Tooltip("上衣臃肿程度：越大躯干和手臂越粗")] public float topBulk;
        [Tooltip("下装臃肿程度：越大腿越粗")] public float bottomBulk;
        [Tooltip("拿着近战武器的战斗架势")] public float meleeGuard;
        [Tooltip("正在做事（穿脱衣服、捡东西……）：播放双手忙活的动作")] public float busy;
        public void Flash(float time) { _flashT = Mathf.Max(_flashT, time); if (_useLib) LibHitReact(); }

        /// <summary>死亡：朝被打的方向倒在地上。</summary>
        public void SetDead(Vector2 hitDir)
        {
            dead = true;
            _deadDir = hitDir.sqrMagnitude > 0.01f ? hitDir.normalized : Vector2.down;
            moveBlend = 0f; punch = punchFar = guard = charge = bite = aim = 0f; armRaise = 0.3f; crouch = 0f;
        }

        // ================================================================== update
        void LateUpdate()
        {
            if (_yaw == null) return;
            float dt = Time.deltaTime;
            Vector2 f = dead ? _deadDir : facing;
            if (f.sqrMagnitude > 0.0001f)
            {
                float target = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg;
                _yawDeg = Mathf.LerpAngle(_yawDeg, target, 1f - Mathf.Exp(-turnSpeed * dt));
            }
            _yaw.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);
            _deadPitch = Mathf.MoveTowards(_deadPitch, dead ? 1f : 0f, dt * 3f);
            if (_useLib) LibUpdate(dt); else ApplyPose();

            float baseZ = IsoView.LevelZ(_floorAgent != null ? _floorAgent.level : 0);
            if (_floorAgent == null) _floorAgent = GetComponentInParent<FloorAgent>();
            var p = transform.position; p.z = baseZ; transform.position = p;
            _flashT = Mathf.Max(0f, _flashT - dt);
            if (_useLib) { LibApplyMaterials(baseZ); return; }
            for (int i = 0; i < _renderers.Count; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                _mpb.Clear();
                _mpb.SetColor("_Color", _baseColors[i]);
                _mpb.SetTexture("_MainTex", _textures[i] != null ? _textures[i] : Texture2D.whiteTexture);
                _mpb.SetFloat("_Flash", _flashT > 0f ? 0.8f : 0f);
                _mpb.SetFloat("_BaseZ", baseZ);
                _mpb.SetFloat("_Darken", dead ? 1f : 0f);
                r.SetPropertyBlock(_mpb);
            }
        }

        static void Pitch(Transform t, float forwardDeg, float roll = 0f, float twist = 0f)
        {
            if (t != null) t.localRotation = Quaternion.Euler(-forwardDeg, twist, roll);
        }

        void ApplyPose()
        {
            float b = moveBlend;
            float s = Mathf.Sin(phase) * b, c = Mathf.Cos(phase);
            float k = crouch;

            float thR = s * swing + 45f * k, thL = -s * swing + 45f * k;
            float knR = -Mathf.Max(0f, c) * b * swing * 1.3f - 80f * k;
            float knL = -Mathf.Max(0f, -c) * b * swing * 1.3f - 80f * k;

            float uaR = -s * swing * 0.8f + 4f, uaL = s * swing * 0.8f + 4f;
            float faR = 12f * b + 8f, faL = 12f * b + 8f;
            float rollR = 5f, rollL = -5f;
            float spinePitch = 5f * b + 18f * k, spineTwist = 0f, neckPitch = -3f * b;

            if (armRaise > 0f)
            {
                uaR = Mathf.Lerp(uaR, 80f + Mathf.Sin(phase * 0.5f) * 5f, armRaise);
                uaL = Mathf.Lerp(uaL, 76f + Mathf.Cos(phase * 0.5f) * 5f, armRaise);
                faR = Mathf.Lerp(faR, 6f, armRaise); faL = Mathf.Lerp(faL, 6f, armRaise);
            }
            if (guard > 0f)
            {
                uaR = Mathf.Lerp(uaR, 42f, guard); faR = Mathf.Lerp(faR, 115f, guard); rollR = Mathf.Lerp(rollR, -18f, guard);
                uaL = Mathf.Lerp(uaL, 48f, guard); faL = Mathf.Lerp(faL, 110f, guard); rollL = Mathf.Lerp(rollL, 18f, guard);
                spineTwist = Mathf.Lerp(spineTwist, -12f, guard);
            }
            if (aim > 0f)
            {
                uaR = Mathf.Lerp(uaR, 88f, aim); faR = Mathf.Lerp(faR, 2f, aim); rollR = Mathf.Lerp(rollR, -6f, aim);
                uaL = Mathf.Lerp(uaL, 70f, aim); faL = Mathf.Lerp(faL, 25f, aim); rollL = Mathf.Lerp(rollL, 30f, aim);
            }
            if (charge > 0f)
            {
                uaR = Mathf.Lerp(uaR, 15f, charge); faR = Mathf.Lerp(faR, 135f, charge);
                spineTwist = Mathf.Lerp(spineTwist, -32f, charge);
            }
            if (punch > 0f)
            {
                uaR = Mathf.Lerp(uaR, 88f, punch); faR = Mathf.Lerp(faR, 4f, punch); rollR = Mathf.Lerp(rollR, -8f, punch);
                spineTwist = Mathf.Lerp(spineTwist, 22f, punch);
            }
            if (punchFar > 0f)
            {
                uaL = Mathf.Lerp(uaL, 88f, punchFar); faL = Mathf.Lerp(faL, 4f, punchFar); rollL = Mathf.Lerp(rollL, 8f, punchFar);
                spineTwist = Mathf.Lerp(spineTwist, -22f, punchFar);
            }
            if (bite > 0f) { spinePitch += 22f * bite; neckPitch += 18f * bite; }

            Pitch(_hipR, thR); Pitch(_hipL, thL);
            Pitch(_knR, knR); Pitch(_knL, knL);
            Pitch(_anR, -(thR + knR) * 0.6f); Pitch(_anL, -(thL + knL) * 0.6f);
            Pitch(_shR, uaR, rollR); Pitch(_shL, uaL, rollL);
            Pitch(_elR, faR); Pitch(_elL, faL);
            Pitch(_spine, spinePitch, 0f, spineTwist);
            Pitch(_neck, neckPitch);
            _pelvis.localPosition = new Vector3(0f, 0.95f + Mathf.Abs(c) * bob * b - 0.28f * k, 0f);

            if (_deadPitch > 0f)
            {
                _pelvis.localPosition = Vector3.Lerp(_pelvis.localPosition, new Vector3(0f, 0.12f, 0f), _deadPitch);
                _pelvis.localRotation = Quaternion.Euler(95f * _deadPitch, 0f, 0f);
            }
            else _pelvis.localRotation = Quaternion.identity;
        }

        // ================================================================== mesh generation
        /// <summary>沿 Y（或 Z）轴放样一组椭圆截面，生成圆润的低多边形网格。inflate = 整体外扩（用于衣服、头发）。</summary>
        static Mesh Loft(string key, R[] rings, bool alongZ, int seg, float inflate)
        {
            key = key + "|" + inflate.ToString("0.000") + "|" + rings.Length + "|" + rings[0].a.ToString("0.000");
            if (MeshCache.TryGetValue(key, out var cached)) return cached;
            var m = BuildLoft(rings, alongZ, seg, inflate, 0f, 360f, true);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>只生成一段弧（角度从前方 +Z 为 90° 开始计），用于后脑勺头发、刘海。</summary>
        static Mesh LoftArc(string key, R[] rings, float inflate, float a0, float a1)
        {
            key = "arc|" + key + "|" + a0 + "|" + a1;
            if (MeshCache.TryGetValue(key, out var cached)) return cached;
            var m = BuildLoft(rings, false, 14, inflate, a0, a1, false);
            MeshCache[key] = m;
            return m;
        }

        static Mesh BuildLoft(R[] rings, bool alongZ, int seg, float inflate, float a0, float a1, bool caps)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int rc = rings.Length;
            for (int i = 0; i < rc; i++)
            {
                var r = rings[i];
                float rx = r.rx + inflate, rz = r.rz + inflate;
                for (int j = 0; j <= seg; j++)
                {
                    float ang = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, j / (float)seg);
                    float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    if (!alongZ)
                    {
                        v.Add(new Vector3(r.cx + cs * rx, r.a, r.cz + sn * rz));
                        n.Add(new Vector3(cs / rx, 0f, sn / rz).normalized);
                    }
                    else
                    {
                        v.Add(new Vector3(r.cx + cs * rx, r.cz + sn * rz, r.a));
                        n.Add(new Vector3(cs / rx, sn / rz, 0f).normalized);
                    }
                    uv.Add(new Vector2(j / (float)seg, i / (float)(rc - 1)));
                }
            }
            for (int i = 0; i < rc - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * (seg + 1) + j, b = a + 1, c = a + seg + 1, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
            if (caps)
            {
                for (int end = 0; end < 2; end++)
                {
                    int ri = end == 0 ? 0 : rc - 1;
                    var r = rings[ri];
                    Vector3 axis = alongZ ? Vector3.forward : Vector3.up;
                    if (end == 0) axis = -axis;
                    int center = v.Count;
                    v.Add(alongZ ? new Vector3(r.cx, r.cz, r.a) : new Vector3(r.cx, r.a, r.cz));
                    n.Add(axis); uv.Add(new Vector2(0.5f, end));
                    int start = v.Count;
                    for (int j = 0; j <= seg; j++) { v.Add(v[ri * (seg + 1) + j]); n.Add(axis); uv.Add(new Vector2(j / (float)seg, end)); }
                    for (int j = 0; j < seg; j++)
                    {
                        if (end == 0) { t.Add(center); t.Add(start + j); t.Add(start + j + 1); }
                        else { t.Add(center); t.Add(start + j + 1); t.Add(start + j); }
                    }
                }
            }
            var m = new Mesh { name = "Loft" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh _quad;
        static Mesh QuadMesh()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "FaceQuad" };
            _quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            _quad.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            return _quad;
        }

        /// <summary>生成脸部贴图（32x24，透明背景，只画眉毛、眼睛、鼻影、嘴）。faceId 不同 → 五官略有不同。</summary>
        static Texture2D MakeFaceTexture(CharacterAppearance a)
        {
            const int w = 32, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            void P(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
            var rng = new System.Random(a.faceId * 7919 + 13);
            int eyeY = 13 + rng.Next(-1, 2), eyeGap = 6 + rng.Next(0, 2);
            Color white = a.zombie ? new Color(0.85f, 0.8f, 0.55f) : new Color(0.97f, 0.97f, 0.95f);
            Color pupil = a.zombie ? new Color(0.75f, 0.08f, 0.06f) : new Color(0.18f, 0.12f, 0.1f);
            Color brow = a.hair * 0.9f; brow.a = 1f;
            Color shade = a.skin * 0.82f; shade.a = 1f;
            Color lips = a.zombie ? new Color(0.25f, 0.08f, 0.07f) : Color.Lerp(a.skin, new Color(0.7f, 0.3f, 0.3f), a.female ? 0.6f : 0.35f);
            foreach (int side in new[] { -1, 1 })
            {
                int cx = 16 + side * eyeGap;
                for (int x = cx - 2; x <= cx + 1; x++) { P(x, eyeY, white); P(x, eyeY + 1, white); }
                P(side < 0 ? cx : cx - 1, eyeY, pupil); P(side < 0 ? cx : cx - 1, eyeY + 1, pupil);
                for (int x = cx - 2; x <= cx + 1; x++) P(x, eyeY + 3 + (x == cx - 2 || x == cx + 1 ? 0 : 1) - 1, brow);
                if (a.female) { P(cx - 3, eyeY + 1, brow); P(cx + 2, eyeY + 1, brow); }
            }
            P(16, 9, shade); P(15, 8, shade); P(16, 8, shade);
            int mw = 3 + rng.Next(0, 2);
            for (int x = 16 - mw; x < 16 + mw; x++) P(x, 4, lips);
            if (a.zombie) { P(14, 3, lips); P(17, 2, new Color(0.45f, 0.05f, 0.04f)); P(17, 1, new Color(0.45f, 0.05f, 0.04f)); }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        static Mesh MakeCube()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return m;
        }

        static Sprite MakeShadow()
        {
            const int w = 48, h = 20;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - h / 2f) / (h / 2f);
                    px[y * w + x] = dx * dx + dy * dy <= 1f ? Color.white : Color.clear;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 72f);
        }
    }
}
