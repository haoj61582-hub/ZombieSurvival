using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// 美术模型模式：使用 Quaternius 的人物模型（人形骨骼、蒙皮）+ 动作库。
    /// - 下半身/全身：待机、走、慢跑、蹲着待机、蹲走、死亡（按移动速度自动混合）
    /// - 上半身（遮罩层）：拳击架势、左直拳、右直拳、举枪瞄准、受击
    /// - 代码叠加：丧尸举手、咬人前倾、蓄力扭腰
    /// 发型、眉毛是单独的蒙皮网格，按骨骼名字绑到身体骨架上（换发型 = 换这个网格）。
    /// </summary>
    public partial class Character3D
    {
        bool _useLib;
        [Tooltip("美术模型的朝向修正（度）。如果人物背对鼠标，改成 0 或 180。")]
        public float libYawOffset = 180f;
        [Tooltip("待机时肩膀往前收的角度")] public float relaxShoulder = 14f;
        [Tooltip("待机时胸口前倾的角度")] public float relaxChest = 6f;
        Transform _bRSh, _bLSh;
        float _idleW;
        Animator _anim;
        PlayableGraph _graph;
        AnimationMixerPlayable _loco, _upper;
        AnimationLayerMixerPlayable _layers;
        AnimationClipPlayable[] _locoClips, _upperClips;
        readonly List<(Renderer r, int index, Texture tex, Color color)> _subs = new List<(Renderer, int, Texture, Color)>();
        Transform _bRUA, _bLUA, _bRLA, _bLLA, _bSpine, _bChest, _bHead, _bRHand;
        GameObject _libGun;
        Vector3 _lastRootPos;
        float _speed, _prevPunch, _prevPunchFar, _jabLeft, _crossLeft, _hitLeft, _deathT;
        bool _deathStarted;

        enum Loco { Idle, Walk, Jog, CrouchIdle, CrouchFwd, Death }
        enum Upper { Guard, Jab, Cross, Aim, Hit, Swing, SwordIdle, Interact }

        static readonly string[] LocoClips = { "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Crouch_Idle_Loop", "Crouch_Fwd_Loop", "Death01" };
        static readonly string[] UpperClips = { "Punch_Jab", "Punch_Jab", "Punch_Cross", "Pistol_Aim_Neutral", "Hit_Chest", "Sword_Attack", "Sword_Idle", "Interact" };
        float _swingLeft;
        int _heldKind; float _heldLen; Transform _tip;
        Transform _bNeck, _bLHand, _bLThigh, _bRThigh, _bLFoot, _bRFoot;
        int _axSpine = 1, _axNeck = 1, _axLHand = 1, _axRHand = 1, _axLThigh = 1, _axRThigh = 1, _axLFoot = 1, _axRFoot = 1;

        void OnDestroy() { if (_graph.IsValid()) _graph.Destroy(); }

        bool BuildFromLibrary(CharacterLibrary lib)
        {
            if (_graph.IsValid()) _graph.Destroy();
            _subs.Clear();
            var a = appearance;
            var prefab = a.female ? lib.femaleModel : lib.maleModel;
            var body = Instantiate(prefab, _yaw);
            body.name = "Body";
            body.transform.localPosition = Vector3.zero;
            // 动作库里的动作是背对 +Z 做的，模型整体转 180° 才能面朝鼠标
            body.transform.localRotation = Quaternion.Euler(0f, libYawOffset, 0f);
            body.transform.localScale = Vector3.one;
            _anim = body.GetComponent<Animator>();
            if (_anim == null || _anim.avatar == null || !_anim.avatar.isHuman) { Destroy(body); return false; }
            _anim.applyRootMotion = false;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _anim.runtimeAnimatorController = null;
            _useLib = true;

            Texture2D skinTex = a.female ? (a.zombie ? lib.femaleSkinDark : lib.femaleSkinLight) : (a.zombie ? lib.maleSkinDark : lib.maleSkinLight);
            Color skinTint = a.zombie ? new Color(0.72f, 0.88f, 0.62f) : Color.white;
            Color hairTint = a.zombie ? new Color(0.6f, 0.58f, 0.5f) : new Color(Mathf.Clamp01(a.hair.r * 2.6f), Mathf.Clamp01(a.hair.g * 2.6f), Mathf.Clamp01(a.hair.b * 2.6f));

            // bone map (before attaching hair, so hair bones aren't in it)
            var bones = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true)) Register(r, skinTex, lib, skinTint, hairTint);
            _bodySmr = null; _bodyInfo = null; _bodyInfoFailed = false; _clothObjs.Clear();
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null && (_bodySmr == null || smr.sharedMesh.vertexCount > _bodySmr.sharedMesh.vertexCount)) _bodySmr = smr;

            string hair = a.hairStyle switch
            {
                HairStyle.Short => "Hair_SimpleParted",
                HairStyle.Ponytail => "Hair_Buns",
                HairStyle.Long => "Hair_Long",
                HairStyle.Messy => "Hair_Buzzed",
                _ => null
            };
            if (hair != null) AttachSkinned(lib.Hair(hair), body.transform, bones, skinTex, lib, skinTint, hairTint);
            AttachSkinned(lib.Hair(a.female ? "Eyebrows_Female" : "Eyebrows_Regular"), body.transform, bones, skinTex, lib, skinTint, hairTint);

            _bRUA = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _bLUA = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _bRLA = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _bLLA = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _bSpine = _anim.GetBoneTransform(HumanBodyBones.Spine);
            _bChest = _anim.GetBoneTransform(HumanBodyBones.Chest);
            _bHead = _anim.GetBoneTransform(HumanBodyBones.Head);
            _bRHand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            _bRSh = _anim.GetBoneTransform(HumanBodyBones.RightShoulder);
            _bLSh = _anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            _bNeck = _anim.GetBoneTransform(HumanBodyBones.Neck);
            _bLHand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _bLThigh = _anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _bRThigh = _anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _bLFoot = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            _bRFoot = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
            _axSpine = LengthAxis(_bSpine, _bChest);
            _axNeck = LengthAxis(_bNeck, _bHead);
            _axLHand = LengthAxis(_bLHand, _anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal));
            _axRHand = LengthAxis(_bRHand, _anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal));
            _axLThigh = LengthAxis(_bLThigh, _anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
            _axRThigh = LengthAxis(_bRThigh, _anim.GetBoneTransform(HumanBodyBones.RightLowerLeg));
            _axLFoot = LengthAxis(_bLFoot, _anim.GetBoneTransform(HumanBodyBones.LeftToes));
            _axRFoot = LengthAxis(_bRFoot, _anim.GetBoneTransform(HumanBodyBones.RightToes));
            _heldKind = 0; _heldLen = 0f; _libGun = null; _tip = null; _leftObj = null; _leftKind = 0;

            // 按头部骨骼高度把模型缩放到 targetHeight（格）
            if (_bHead != null)
            {
                float headY = _yaw.InverseTransformPoint(_bHead.position).y;   // 未缩放的模型单位
                if (headY > 0.1f)
                {
                    modelScale = targetHeight / (headY * 1.1f);
                    _tilt.localScale = Vector3.one * modelScale;
                }
            }

            ApplyBodyShape();
            BuildGraph(lib);
            _lastRootPos = transform.position;
            if (_outfitLayers != null) _outfitPending = true;
            return true;
        }

        // ================================================================== clothing
        SkinnedMeshRenderer _bodySmr;
        ClothingMesh.BodyInfo _bodyInfo;
        bool _bodyInfoFailed;
        readonly List<GameObject> _clothObjs = new List<GameObject>();
        List<ClothingLayer> _outfitLayers;
        List<ClothingAttachment> _outfitAtts;

        /// <summary>换上一套衣服（里→外排好的衣物层 + 硬质配件）。传 null 表示全部脱掉。</summary>
        public void SetOutfit(List<ClothingLayer> layers, List<ClothingAttachment> atts)
        {
            _outfitLayers = layers != null ? new List<ClothingLayer>(layers) : new List<ClothingLayer>();
            _outfitAtts = atts != null ? new List<ClothingAttachment>(atts) : new List<ClothingAttachment>();
            _outfitPending = true;   // 等这一帧动作算完再生成（硬质配件按当前姿势摆放）
        }
        bool _outfitPending;

        /// <summary>身材：复制一份身体网格，按 appearance.build / fat 变瘦或变胖。衣服也从变形后的身体生成，所以跟着变。</summary>
        void ApplyBodyShape()
        {
            if (_bodySmr == null || _anim == null) return;
            _bodyInfo = ClothingMesh.Analyze(_bodySmr, _anim);
            _bodyInfoFailed = _bodyInfo == null;
            if (_bodyInfo == null || appearance == null) return;
            float build = Mathf.Clamp01(appearance.build), fat = Mathf.Clamp01(appearance.fat);
            if (build > 0.999f && fat < 0.001f) return;
            var mesh = Instantiate(_bodySmr.sharedMesh);
            mesh.name = _bodySmr.sharedMesh.name + "_Shape";
            var verts = ClothingMesh.Deform(_bodyInfo, build, fat);
            mesh.vertices = verts;
            mesh.RecalculateBounds();
            _bodySmr.sharedMesh = mesh;
            _bodyInfo.mesh = mesh;
            _bodyInfo.verts = verts;
        }

        /// <summary>改身材并重建模型（build 0 = 骨瘦如柴，1 = 壮汉；fat 0 = 正常，1 = 大肚腩）。</summary>
        public void SetBody(float build, float fat)
        {
            if (appearance == null) return;
            appearance.build = build;
            appearance.fat = fat;
            ApplyAppearance();
        }

        void LibBuildOutfit()
        {
            foreach (var go in _clothObjs)
            {
                if (go == null) continue;
                var rs = new HashSet<Renderer>(go.GetComponentsInChildren<Renderer>(true));
                _subs.RemoveAll(s => s.r == null || rs.Contains(s.r));
                var mf = go.GetComponent<SkinnedMeshRenderer>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                Destroy(go);
            }
            _clothObjs.Clear();
            if (_bodySmr == null || _outfitLayers == null) return;
            if (_bodyInfo == null && !_bodyInfoFailed)
            {
                _bodyInfo = ClothingMesh.Analyze(_bodySmr, _anim);
                _bodyInfoFailed = _bodyInfo == null;
            }
            if (_bodyInfo != null)
            {
                foreach (var layer in _outfitLayers)
                {
                    var mesh = ClothingMesh.Build(_bodyInfo, layer);
                    if (mesh == null) continue;
                    var go = new GameObject("Cloth_" + layer.mask);
                    go.transform.SetParent(_bodySmr.transform.parent, false);
                    go.transform.localPosition = _bodySmr.transform.localPosition;
                    go.transform.localRotation = _bodySmr.transform.localRotation;
                    go.transform.localScale = _bodySmr.transform.localScale;
                    var smr = go.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = mesh;
                    smr.bones = _bodySmr.bones;
                    smr.rootBone = _bodySmr.rootBone;
                    smr.updateWhenOffscreen = true;
                    smr.sharedMaterial = _mat;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                    var col = layer.color; col.a = 1f;
                    if (appearance != null && appearance.zombie) col = Color.Lerp(col, new Color(0.35f, 0.3f, 0.22f), 0.35f);
                    _subs.Add((smr, 0, ClothingMesh.Pattern(layer.pattern), col));
                    _clothObjs.Add(go);
                }
            }
            if (_outfitAtts != null) foreach (var a in _outfitAtts) BuildAttachment(a);
        }

        /// <summary>硬质配件：按当前姿势的世界方向摆好，再挂到骨骼上（尺寸是世界单位，身高约 1.5 格）。</summary>
        void BuildAttachment(ClothingAttachment a)
        {
            if (_yaw == null) return;
            float k = targetHeight / 1.5f;
            Vector3 up = _yaw.TransformDirection(Vector3.up), fwd = _yaw.TransformDirection(Vector3.forward);
            Quaternion rot = Quaternion.LookRotation(fwd, up);
            var head = _bHead;
            Vector3 hc = head != null ? head.position + up * 0.09f * k : Vector3.zero;
            var root = new GameObject("Attach_" + a.kind);
            _clothObjs.Add(root);
            Transform parent = head;
            var dark = new Color(0.12f, 0.12f, 0.14f);
            void P(PrimitiveType type, Vector3 pos, Vector3 size, Color c, Quaternion? extra = null)
            {
                var g = GameObject.CreatePrimitive(type);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.position = pos;
                g.transform.rotation = extra.HasValue ? rot * extra.Value : rot;
                g.transform.localScale = size * k;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = _mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                _subs.Add((r, 0, null, c));
            }
            switch (a.kind)
            {
                case AttachKind.HardHat:
                    P(PrimitiveType.Sphere, hc + up * 0.05f * k, new Vector3(0.25f, 0.17f, 0.27f), a.color);
                    P(PrimitiveType.Cylinder, hc + up * 0.02f * k, new Vector3(0.31f, 0.006f, 0.33f), a.color * 0.9f);
                    break;
                case AttachKind.FullHelmet:
                    P(PrimitiveType.Sphere, hc + up * 0.01f * k, new Vector3(0.27f, 0.3f, 0.29f), a.color);
                    P(PrimitiveType.Cube, hc + fwd * 0.12f * k + up * 0.01f * k, new Vector3(0.18f, 0.08f, 0.05f), dark);
                    break;
                case AttachKind.Glasses:
                    P(PrimitiveType.Cube, hc + fwd * 0.105f * k + up * 0.012f * k, new Vector3(0.16f, 0.035f, 0.02f), dark);
                    break;
                case AttachKind.Mask:
                    P(PrimitiveType.Cube, hc + fwd * 0.1f * k - up * 0.045f * k, new Vector3(0.12f, 0.07f, 0.03f), a.color);
                    break;
                case AttachKind.GasMask:
                    P(PrimitiveType.Cube, hc + fwd * 0.1f * k - up * 0.02f * k, new Vector3(0.17f, 0.14f, 0.05f), a.color);
                    P(PrimitiveType.Cylinder, hc + fwd * 0.14f * k - up * 0.07f * k, new Vector3(0.06f, 0.03f, 0.06f), dark);
                    break;
                case AttachKind.Backpack:
                case AttachKind.HikingPack:
                {
                    parent = _bChest != null ? _bChest : _bSpine;
                    if (parent == null) break;
                    bool big = a.kind == AttachKind.HikingPack;
                    Vector3 right = _yaw.TransformDirection(Vector3.right);
                    Quaternion side = Quaternion.Euler(0f, 0f, 90f);          // 圆柱横放（沿左右）
                    Color trim = Color.Lerp(a.color, Color.black, 0.45f), light = Color.Lerp(a.color, Color.white, 0.25f);
                    float bw = big ? 0.3f : 0.26f, bh = big ? 0.46f : 0.32f, bd = big ? 0.16f : 0.12f;
                    Vector3 c = parent.position - fwd * (0.07f + bd * 0.5f) * k - up * (big ? 0.06f : 0.03f) * k;
                    // 主体 + 圆顶
                    P(PrimitiveType.Cube, c, new Vector3(bw, bh, bd), a.color);
                    P(PrimitiveType.Cylinder, c + up * bh * 0.5f * k, new Vector3(bd, bw * 0.5f, bd), a.color, side);
                    // 前袋 + 拉链
                    Vector3 pocket = c - fwd * bd * 0.55f * k - up * bh * 0.18f * k;
                    P(PrimitiveType.Cube, pocket, new Vector3(bw * 0.75f, bh * 0.4f, bd * 0.35f), trim);
                    P(PrimitiveType.Cube, pocket + up * bh * 0.2f * k - fwd * bd * 0.18f * k, new Vector3(bw * 0.7f, 0.008f, 0.01f), light);
                    // 侧袋
                    P(PrimitiveType.Cube, c + right * (bw * 0.5f + 0.02f) * k - up * bh * 0.15f * k, new Vector3(0.04f, bh * 0.4f, bd * 0.7f), trim);
                    P(PrimitiveType.Cube, c - right * (bw * 0.5f + 0.02f) * k - up * bh * 0.15f * k, new Vector3(0.04f, bh * 0.4f, bd * 0.7f), trim);
                    // 肩带：肩上一段 + 胸前一段
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        Vector3 sh = parent.position + right * sgn * 0.075f * k;
                        P(PrimitiveType.Cube, sh + up * 0.12f * k - fwd * 0.02f * k, new Vector3(0.045f, 0.018f, 0.2f), trim);
                        P(PrimitiveType.Cube, sh + fwd * 0.095f * k - up * 0.02f * k, new Vector3(0.04f, 0.24f, 0.016f), trim);
                    }
                    if (big)
                    {
                        // 登山包：顶上的防潮垫卷 + 腰带
                        P(PrimitiveType.Cylinder, c + up * (bh * 0.5f + 0.09f) * k, new Vector3(0.1f, bw * 0.55f, 0.1f), new Color(0.3f, 0.45f, 0.3f), side);
                        P(PrimitiveType.Cube, c - up * bh * 0.5f * k + fwd * 0.05f * k, new Vector3(bw * 1.2f, 0.05f, bd * 1.4f), trim);
                    }
                    break;
                }
                case AttachKind.WaistPack:
                    parent = _anim != null ? _anim.GetBoneTransform(HumanBodyBones.Hips) : null;
                    if (parent != null) P(PrimitiveType.Cube, parent.position + fwd * 0.12f * k, new Vector3(0.18f, 0.08f, 0.07f), a.color);
                    break;
            }
            if (parent != null) root.transform.SetParent(parent, true);
            else Destroy(root);
        }

        void Register(Renderer r, Texture2D skinTex, CharacterLibrary lib, Color skinTint, Color hairTint)
        {
            var mats = r.sharedMaterials;
            var newMats = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                newMats[i] = _mat;
                string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                Texture tex; Color col;
                if (n.Contains("eye") && !n.Contains("brow"))
                {
                    tex = lib.eyeTexture;
                    col = appearance.zombie ? new Color(1f, 0.35f, 0.3f) : Color.white;
                }
                else if (n.Contains("hair") || n.Contains("brow") || n.Contains("beard"))
                {
                    var main = mats[i] != null && mats[i].HasProperty("_MainTex") ? mats[i].mainTexture as Texture2D : null;
                    tex = main != null ? main : (n.Contains("2") ? lib.hairTexture2 : lib.hairTexture1);
                    col = hairTint;
                }
                else { tex = skinTex; col = skinTint; }
                _subs.Add((r, i, tex, col));
            }
            r.sharedMaterials = newMats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        void AttachSkinned(GameObject prefab, Transform body, Dictionary<string, Transform> bones, Texture2D skinTex, CharacterLibrary lib, Color skinTint, Color hairTint)
        {
            if (prefab == null) return;
            var h = Instantiate(prefab, body);
            h.transform.localPosition = Vector3.zero;
            h.transform.localRotation = Quaternion.identity;
            h.transform.localScale = Vector3.one;
            foreach (var smr in h.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bs = smr.bones;
                for (int i = 0; i < bs.Length; i++)
                    if (bs[i] != null && bones.TryGetValue(bs[i].name, out var t)) bs[i] = t;
                smr.bones = bs;
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
                Register(smr, skinTex, lib, skinTint, hairTint);
            }
            foreach (var mr in h.GetComponentsInChildren<MeshRenderer>(true)) Register(mr, skinTex, lib, skinTint, hairTint);
            var anim = h.GetComponent<Animator>();
            if (anim != null) Destroy(anim);
        }

        void BuildGraph(CharacterLibrary lib)
        {
            _graph = PlayableGraph.Create("Character_" + GetInstanceID());
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", _anim);

            _loco = AnimationMixerPlayable.Create(_graph, LocoClips.Length);
            _locoClips = new AnimationClipPlayable[LocoClips.Length];
            for (int i = 0; i < LocoClips.Length; i++)
            {
                var clip = lib.Clip(LocoClips[i]) ?? lib.Clip("Idle_Loop");
                _locoClips[i] = AnimationClipPlayable.Create(_graph, clip);
                _graph.Connect(_locoClips[i], 0, _loco, i);
            }
            _loco.SetInputWeight((int)Loco.Idle, 1f);

            _upper = AnimationMixerPlayable.Create(_graph, UpperClips.Length);
            _upperClips = new AnimationClipPlayable[UpperClips.Length];
            for (int i = 0; i < UpperClips.Length; i++)
            {
                var clip = lib.Clip(UpperClips[i]) ?? lib.Clip("Idle_Loop");
                _upperClips[i] = AnimationClipPlayable.Create(_graph, clip);
                _graph.Connect(_upperClips[i], 0, _upper, i);
            }
            // the guard is the boxing stance at the start of the jab
            _upperClips[(int)Upper.Guard].SetTime(0.02);
            _upperClips[(int)Upper.Guard].SetSpeed(0);
            _upperClips[(int)Upper.SwordIdle].SetTime(0.3);
            _upperClips[(int)Upper.SwordIdle].SetSpeed(0);
            foreach (var u in new[] { Upper.Jab, Upper.Cross, Upper.Hit, Upper.Swing }) _upperClips[(int)u].SetSpeed(0);

            _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
            _graph.Connect(_loco, 0, _layers, 0);
            _graph.Connect(_upper, 0, _layers, 1);
            _layers.SetInputWeight(0, 1f);
            _layers.SetInputWeight(1, 0f);
            _layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
            output.SetSourcePlayable(_layers);
            _graph.Play();
        }

        static AvatarMask _upperMask;
        static AvatarMask UpperBodyMask()
        {
            if (_upperMask != null) return _upperMask;
            _upperMask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var p = (AvatarMaskBodyPart)i;
                bool on = p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head || p == AvatarMaskBodyPart.LeftArm ||
                          p == AvatarMaskBodyPart.RightArm || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers;
                _upperMask.SetHumanoidBodyPartActive(p, on);
            }
            return _upperMask;
        }

        void Restart(Upper u, float duration)
        {
            var cp = _upperClips[(int)u];
            var len = cp.GetAnimationClip() != null ? cp.GetAnimationClip().length : 0.5f;
            cp.SetTime(0);
            cp.SetSpeed(len / Mathf.Max(0.05f, duration));
        }

        /// <summary>
        /// 拳头在地面（2D 世界）上的位置，用于拳头碰撞判定。left = 左手。
        /// 用手部骨骼在模型水平面（前/右）的实际位置换算，所以只有拳头真的伸到敌人身上才算打中。
        /// </summary>
        public bool TryGetFistGround(bool left, out Vector2 pos, out float height)
        {
            pos = default; height = 0f;
            Transform hand = null;
            if (_useLib && _anim != null) hand = _anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            else hand = left ? _wrL : _wrR;
            if (hand == null || _yaw == null) return false;
            pos = ToGround(hand.position, out height);
            return true;
        }

        /// <summary>武器在地面上的位置：握把（右手）和武器尖端。用于近战武器的碰撞判定。</summary>
        public bool TryGetWeaponGround(out Vector2 hand, out Vector2 tip)
        {
            hand = tip = default;
            if (_tip == null || _bRHand == null || _yaw == null) return false;
            hand = ToGround(_bRHand.position, out _);
            tip = ToGround(_tip.position, out _);
            return true;
        }

        Vector2 ToGround(Vector3 world, out float height)
        {
            Vector3 local = _yaw.InverseTransformPoint(world) * modelScale;
            float yaw = _yawDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            Vector2 right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            Vector2 root = transform.parent != null ? (Vector2)transform.parent.position : (Vector2)transform.position;
            height = local.y;
            return root + right * local.x + fwd * local.z;
        }

        static int LengthAxis(Transform bone, Transform child)
        {
            if (bone == null || child == null) return 1;
            var p = child.localPosition;
            float ax = Mathf.Abs(p.x), ay = Mathf.Abs(p.y), az = Mathf.Abs(p.z);
            return ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
        }

        static Vector3 Thick(int axis, float k)
        {
            var s = new Vector3(k, k, k);
            s[axis] = 1f;
            return s;
        }

        /// <summary>穿得越多越臃肿：加粗躯干 / 大腿骨骼（只在垂直于骨骼的方向上），头、手、脚反向缩回来。</summary>
        void LibApplyBulk()
        {
            float kt = 1f + Mathf.Min(0.45f, Mathf.Max(0f, topBulk) * 0.06f);
            float kb = 1f + Mathf.Min(0.4f, Mathf.Max(0f, bottomBulk) * 0.07f);
            if (_bSpine != null) _bSpine.localScale = Thick(_axSpine, kt);
            if (_bNeck != null) _bNeck.localScale = Thick(_axNeck, 1f / kt);
            if (_bLHand != null) _bLHand.localScale = Thick(_axLHand, 1f / kt);
            if (_bRHand != null) _bRHand.localScale = Thick(_axRHand, 1f / kt);
            if (_bLThigh != null) _bLThigh.localScale = Thick(_axLThigh, kb);
            if (_bRThigh != null) _bRThigh.localScale = Thick(_axRThigh, kb);
            if (_bLFoot != null) _bLFoot.localScale = Thick(_axLFoot, 1f / kb);
            if (_bRFoot != null) _bRFoot.localScale = Thick(_axRFoot, 1f / kb);
        }

        void LibPlaySwing(float duration)
        {
            if (_upperClips == null || dead) return;
            Restart(Upper.Swing, duration);
            _swingLeft = duration;
        }

        void LibHitReact()
        {
            if (!_useLib || dead || _upperClips == null) return;
            Restart(Upper.Hit, 0.35f);
            _hitLeft = 0.35f;
        }

        /// <summary>
        /// 手上的物品模型（用方块拼的占位）。握把方向按手指骨骼算：沿“小指根 → 食指根”的方向穿过拳头。
        /// 尺寸按世界单位（格）换算。
        /// </summary>
        void LibSetHeld(int kind, float length, Color color)
        {
            if (kind == _heldKind && Mathf.Abs(length - _heldLen) < 0.001f && ((_libGun != null) == (kind != 0))) return;
            if (_libGun != null)
            {
                var old = new HashSet<Renderer>(_libGun.GetComponentsInChildren<Renderer>(true));
                _subs.RemoveAll(s => s.r == null || old.Contains(s.r));
                Destroy(_libGun);
                _libGun = null;
                _tip = null;
            }
            _heldKind = kind; _heldLen = length;
            if (kind == 0 || _bRHand == null || _anim == null) return;

            var hand = _bRHand;
            var idx = _anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var lit = _anim.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            Vector3 a = idx != null ? hand.InverseTransformPoint(idx.position) : new Vector3(0.08f, 0f, 0.03f);
            Vector3 b = lit != null ? hand.InverseTransformPoint(lit.position) : new Vector3(0.08f, 0f, -0.03f);
            Vector3 axis = (a - b).sqrMagnitude > 1e-8f ? (a - b).normalized : Vector3.up;
            Vector3 knuckle = (a + b) * 0.5f;
            Vector3 fingers = knuckle.sqrMagnitude > 1e-8f ? knuckle.normalized : Vector3.forward;
            fingers = Vector3.ProjectOnPlane(fingers, axis).normalized;
            float s = Mathf.Max(1e-5f, hand.lossyScale.x);
            float w = 1f / s;   // 世界单位 → 手部局部单位

            _libGun = new GameObject(kind == 1 ? "Pistol" : "Melee");
            _libGun.transform.SetParent(hand, false);
            _libGun.transform.localPosition = knuckle * 0.7f;
            _libGun.transform.localRotation = Quaternion.LookRotation(fingers, axis);   // z = 手指方向，y = 握把方向

            if (kind == 1)
            {
                var dark = new Color(0.15f, 0.15f, 0.17f);
                Piece(new Vector3(0f, 0f, 0f), new Vector3(0.028f, 0.075f, 0.04f), w, dark);
                Piece(new Vector3(0f, 0.05f, 0.045f), new Vector3(0.028f, 0.038f, 0.14f), w, dark);
                var t = new GameObject("Tip").transform;
                t.SetParent(_libGun.transform, false);
                t.localPosition = new Vector3(0f, 0.05f, 0.12f) * w;
                _tip = null;   // 手枪不做近战判定
            }
            else
            {
                float L = Mathf.Max(0.2f, length);
                Piece(new Vector3(0f, L * 0.38f, 0f), new Vector3(0.03f, L, 0.03f), w, color);
                Piece(new Vector3(0f, L * 0.78f, 0f), new Vector3(0.045f, L * 0.3f, 0.045f), w, Color.Lerp(color, Color.black, 0.25f));
                var t = new GameObject("Tip").transform;
                t.SetParent(_libGun.transform, false);
                t.localPosition = new Vector3(0f, L * 0.88f, 0f) * w;
                _tip = t;
            }
        }

        void Piece(Vector3 posWorld, Vector3 sizeWorld, float w, Color color)
        {
            PieceOn(_libGun.transform, posWorld, sizeWorld, w, color, PrimitiveType.Cube);
        }

        void PieceOn(Transform parent, Vector3 posWorld, Vector3 sizeWorld, float w, Color color, PrimitiveType type)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = posWorld * w;
            g.transform.localScale = sizeWorld * w;
            if (type == PrimitiveType.Cylinder) g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // 圆柱沿手指方向
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            _subs.Add((r, 0, null, color));
        }

        GameObject _leftObj;
        int _leftKind;
        bool _leftLit;

        /// <summary>左手拿的东西：0 = 空，1 = 手电筒（lit = 开着，灯头发亮）。</summary>
        void LibSetLeft(int kind, bool lit)
        {
            if (kind == _leftKind && lit == _leftLit && ((_leftObj != null) == (kind != 0))) return;
            if (_leftObj != null)
            {
                var old = new HashSet<Renderer>(_leftObj.GetComponentsInChildren<Renderer>(true));
                _subs.RemoveAll(s => s.r == null || old.Contains(s.r));
                Destroy(_leftObj);
                _leftObj = null;
            }
            _leftKind = kind; _leftLit = lit;
            if (kind == 0 || _anim == null) return;
            var hand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (hand == null) return;
            var idx = _anim.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            var lit2 = _anim.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            Vector3 a = idx != null ? hand.InverseTransformPoint(idx.position) : new Vector3(0.08f, 0f, 0.03f);
            Vector3 b = lit2 != null ? hand.InverseTransformPoint(lit2.position) : new Vector3(0.08f, 0f, -0.03f);
            Vector3 axis = (a - b).sqrMagnitude > 1e-8f ? (a - b).normalized : Vector3.up;
            Vector3 knuckle = (a + b) * 0.5f;
            Vector3 fingers = knuckle.sqrMagnitude > 1e-8f ? knuckle.normalized : Vector3.forward;
            fingers = Vector3.ProjectOnPlane(fingers, axis).normalized;
            float w = 1f / Mathf.Max(1e-5f, hand.lossyScale.x);
            _leftObj = new GameObject("LeftHeld");
            _leftObj.transform.SetParent(hand, false);
            _leftObj.transform.localPosition = knuckle * 0.7f;
            // 手电筒穿过拳头，灯头朝拇指一侧（往前）
            _leftObj.transform.localRotation = Quaternion.LookRotation(axis, fingers);
            PieceOn(_leftObj.transform, new Vector3(0f, 0f, 0.02f), new Vector3(0.035f, 0.07f, 0.035f), w, new Color(0.22f, 0.24f, 0.27f), PrimitiveType.Cylinder);
            PieceOn(_leftObj.transform, new Vector3(0f, 0f, 0.1f), new Vector3(0.05f, 0.02f, 0.05f), w, lit ? new Color(1f, 0.97f, 0.7f) : new Color(0.5f, 0.5f, 0.45f), PrimitiveType.Cylinder);
        }

        // ------------------------------------------------------------------ per frame
        void LibUpdate(float dt)
        {
            if (!_graph.IsValid()) return;
            if (_outfitPending) { _outfitPending = false; LibBuildOutfit(); }
            Vector3 root = transform.parent != null ? transform.parent.position : transform.position;
            float inst = dt > 0f ? Vector2.Distance(root, _lastRootPos) / dt : 0f;
            _lastRootPos = root;
            _speed = Mathf.Lerp(_speed, inst, 1f - Mathf.Exp(-10f * dt));

            float scale = Mathf.Max(0.01f, modelScale);
            float[] lw = new float[LocoClips.Length];
            if (dead)
            {
                lw[(int)Loco.Death] = 1f;
                var dc = _locoClips[(int)Loco.Death];
                if (!_deathStarted) { _deathStarted = true; dc.SetTime(0); dc.SetSpeed(1); _deathT = 0f; }
                _deathT += dt;
                var clip = dc.GetAnimationClip();
                if (clip != null && dc.GetTime() >= clip.length - 0.03f) dc.SetSpeed(0);
                _layers.SetInputWeight(1, 0f);
            }
            else
            {
                _deathStarted = false;
                float m = Mathf.Clamp01(moveBlend);
                float kc = crouch > 0.45f ? Mathf.InverseLerp(0.45f, 1f, crouch) : 0f;
                bool run = swing > 30f;
                float stand = 1f - kc;
                lw[(int)Loco.Idle] = (1f - m) * stand;
                _idleW = lw[(int)Loco.Idle];
                lw[(int)Loco.Walk] = m * stand * (run ? 0f : 1f);
                lw[(int)Loco.Jog] = m * stand * (run ? 1f : 0f);
                lw[(int)Loco.CrouchIdle] = (1f - m) * kc;
                lw[(int)Loco.CrouchFwd] = m * kc;
                _locoClips[(int)Loco.Walk].SetSpeed(Mathf.Clamp(_speed / (1.35f * scale), 0.4f, 2.2f));
                _locoClips[(int)Loco.Jog].SetSpeed(Mathf.Clamp(_speed / (3.4f * scale), 0.5f, 2f));
                _locoClips[(int)Loco.CrouchFwd].SetSpeed(Mathf.Clamp(_speed / (1.0f * scale), 0.4f, 2f));

                // upper body
                if (punch > 0.05f && _prevPunch <= 0.05f) { Restart(Upper.Cross, 0.4f); _crossLeft = 0.4f; }
                if (punchFar > 0.05f && _prevPunchFar <= 0.05f) { Restart(Upper.Jab, 0.3f); _jabLeft = 0.3f; }
                _prevPunch = punch; _prevPunchFar = punchFar;
                {
                    // 忙活的动作循环播放
                    var ic = _upperClips[(int)Upper.Interact];
                    var icl = ic.GetAnimationClip();
                    if (busy <= 0.01f) ic.SetTime(0);
                    else if (icl != null && ic.GetTime() > icl.length - 0.05f) ic.SetTime(0);
                }
                _crossLeft -= dt; _jabLeft -= dt; _hitLeft -= dt; _swingLeft -= dt;
                float[] uw = new float[UpperClips.Length];
                uw[(int)Upper.Guard] = Mathf.Max(guard, charge);
                uw[(int)Upper.SwordIdle] = meleeGuard;
                uw[(int)Upper.Aim] = aim;
                if (busy > 0.01f)
                {
                    for (int i = 0; i < uw.Length; i++) uw[i] *= 1f - busy;
                    uw[(int)Upper.Interact] = busy;
                }
                // 出拳时独占上半身（不和架势平均混合，否则手臂只能伸出一半）
                if (_jabLeft > 0f || _crossLeft > 0f || _swingLeft > 0f)
                {
                    for (int i = 0; i < uw.Length; i++) uw[i] = 0f;
                    if (_swingLeft > 0f) uw[(int)Upper.Swing] = 1f;
                    else if (_jabLeft > 0f) uw[(int)Upper.Jab] = 1f;
                    else uw[(int)Upper.Cross] = 1f;
                }
                if (_hitLeft > 0f && guard < 0.5f && aim < 0.5f) uw[(int)Upper.Hit] = 1f;
                float total = 0f; foreach (var w in uw) total += w;
                if (total > 0.001f) for (int i = 0; i < uw.Length; i++) _upper.SetInputWeight(i, uw[i] / total);
                _layers.SetInputWeight(1, Mathf.Clamp01(total));
            }
            float lt = 0f; foreach (var w in lw) lt += w;
            for (int i = 0; i < lw.Length; i++) _loco.SetInputWeight(i, lt > 0.001f ? lw[i] / lt : (i == 0 ? 1f : 0f));
            LibBoneOverrides();
        }

        /// <summary>在动画结果之上叠加：丧尸举手、咬人前倾、蓄力扭腰、丧尸驼背。</summary>
        void LibBoneOverrides()
        {
            if (dead || _yaw == null) return;
            Vector3 right = _yaw.TransformDirection(Vector3.right);
            Vector3 up = _yaw.TransformDirection(Vector3.up);
            // 自然站姿：动作库的待机是“超级英雄”挺胸姿势，把肩膀往前收、胸口稍微放松
            float relax = _idleW * (1f - Mathf.Clamp01(guard + aim + charge));
            if (relax > 0.01f)
            {
                if (_bRSh != null) _bRSh.rotation = Quaternion.AngleAxis(-relaxShoulder * relax, up) * _bRSh.rotation;
                if (_bLSh != null) _bLSh.rotation = Quaternion.AngleAxis(relaxShoulder * relax, up) * _bLSh.rotation;
                if (_bChest != null) _bChest.rotation = Quaternion.AngleAxis(relaxChest * relax, right) * _bChest.rotation;
            }
            if (armRaise > 0.01f && aim < 0.5f && guard < 0.5f)
            {
                float a = -78f * armRaise;
                if (_bRUA != null) _bRUA.rotation = Quaternion.AngleAxis(a + Mathf.Sin(phase * 0.5f) * 5f, right) * _bRUA.rotation;
                if (_bLUA != null) _bLUA.rotation = Quaternion.AngleAxis(a + Mathf.Cos(phase * 0.5f) * 5f, right) * _bLUA.rotation;
            }
            float hunch = zombie ? Mathf.Clamp01(crouch) * 40f : 0f;
            float lean = 22f * bite + hunch * 0.5f;
            if (lean > 0.1f && _bSpine != null) _bSpine.rotation = Quaternion.AngleAxis(lean, right) * _bSpine.rotation;
            if (bite > 0.01f && _bHead != null) _bHead.rotation = Quaternion.AngleAxis(16f * bite, right) * _bHead.rotation;
            if (charge > 0.01f && _bChest != null) _bChest.rotation = Quaternion.AngleAxis(-28f * charge, up) * _bChest.rotation;
        }

        void LibApplyMaterials(float baseZ)
        {
            for (int i = 0; i < _subs.Count; i++)
            {
                var s = _subs[i];
                if (s.r == null) continue;
                _mpb.Clear();
                _mpb.SetColor("_Color", s.color);
                _mpb.SetTexture("_MainTex", s.tex != null ? s.tex : Texture2D.whiteTexture);
                _mpb.SetFloat("_Flash", _flashT > 0f ? 0.8f : 0f);
                _mpb.SetFloat("_BaseZ", baseZ);
                _mpb.SetFloat("_Darken", dead ? 1f : 0f);
                s.r.SetPropertyBlock(_mpb, s.index);
            }
        }
    }
}
