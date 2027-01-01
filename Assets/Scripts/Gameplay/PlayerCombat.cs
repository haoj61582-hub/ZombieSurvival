using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using ZombieSurvival.Character;
using ZombieSurvival.Items;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    public enum WeaponType { Fists, Melee, Pistol }

    /// <summary>
    /// 玩家战斗：
    /// - 按住右键：战斗模式（不能跑步，角色始终面朝鼠标），出现准星
    /// - 战斗模式下单击左键：空手 = 出拳，近战武器 = 挥击，手枪 = 开枪
    /// - 武器由物品栏里装备在“主手”的物品决定；R = 换弹（从身上拿子弹）
    /// - 拳头 / 武器都是碰撞判定：真的打到丧尸才算命中
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        public WeaponType weapon = WeaponType.Fists;

        [Header("拳头")]
        public float punchCooldown = 0.5f;
        public float punchRange = 1.05f;
        public float punchAngle = 50f;
        public float punchStamina = 7f;
        public Vector2 punchDamage = new Vector2(7f, 12f);
        [Range(0f, 1f)] public float handInjuryChance = 0.25f;

        [Header("手枪")]
        public int magSize = 12;
        /// <summary>当前手枪弹匣里的子弹。</summary>
        public int mag => HeldItem != null && HeldItem.def.weapon == WeaponKind.Pistol ? HeldItem.ammo : 0;
        /// <summary>身上的备用子弹。</summary>
        public int reserve => _inv != null ? _inv.Count("ammo9") : 0;
        public float reloadTime = 1.6f;
        public float shootCooldown = 0.28f;
        public float pistolDamage = 34f;
        public float pistolNoise = 20f;
        public float pistolRange = 18f;

        public bool InCombat { get; private set; }
        public bool Reloading => _reloadT > 0f;
        public bool IsCharging => _charging && _chargeT > 0.15f;
        public float Charge01 => Mathf.Clamp01(_chargeT / chargeTime);

        [Header("蓄力拳")]
        public float chargeTime = 1f;
        public float chargedDamageMul = 2.5f;
        public float pushStamina = 8f;

        bool _charging;
        bool _nextFar, _punchFar;
        float _chargeT, _guard;

        PlayerController _pc;
        PlayerInventory _inv;
        bool _rmbFromUI;
        float _rmbDownT;
        Vector2 _rmbDownPos;

        /// <summary>鼠标是不是指着自己（屏幕上离人物身体中心很近）。</summary>
        bool MouseOnSelf()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var p = transform.position;
            var s = cam.WorldToScreenPoint(new Vector3(p.x, p.y, IsoView.LevelZ(Level) - 0.75f));
            return ((Vector2)Input.mousePosition - (Vector2)s).magnitude < Screen.height * 0.06f;
        }
        /// <summary>主手拿着的物品。</summary>
        public Item HeldItem => _inv != null ? _inv.MainHand : null;
        BodyStatus _body;
        FloorAgent _agent;
        Health _health;
        Character3D _rig;
        float _cd, _reloadT, _punchT, _aim;
        Sprite _gunSprite;
        SpriteRenderer _crosshair;
        static Material _lineMat;

        void Awake()
        {
            _pc = GetComponent<PlayerController>();
            _inv = GetComponent<PlayerInventory>();
            _body = GetComponent<BodyStatus>();
            _agent = GetComponent<FloorAgent>();
            _health = GetComponent<Health>();
            _rig = GetComponentInChildren<Character3D>();
            _gunSprite = MakePistolSprite();
            var ch = new GameObject("Crosshair");
            _crosshair = ch.AddComponent<SpriteRenderer>();
            _crosshair.sprite = MakeCrosshair();
            _crosshair.sortingOrder = 32000;
            _crosshair.enabled = false;
        }

        void OnDestroy() { if (_crosshair != null) Destroy(_crosshair.gameObject); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_health != null && _health.IsDead) { InCombat = false; _crosshair.enabled = false; return; }
            if (_inv == null) _inv = GetComponent<PlayerInventory>();
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (Input.GetMouseButtonDown(1)) { _rmbFromUI = overUI; _rmbDownT = Time.time; _rmbDownPos = Input.mousePosition; }
            // 右键单击自己：打开手上物品的互动菜单
            if (Input.GetMouseButtonUp(1) && !_rmbFromUI && Time.time - _rmbDownT < 0.3f
                && ((Vector2)Input.mousePosition - _rmbDownPos).magnitude < 10f && MouseOnSelf())
                ZombieSurvival.UI.ItemUI.Instance?.ShowHandsMenu();
            InCombat = Input.GetMouseButton(1) && !_rmbFromUI;
            var held = HeldItem;
            var prevWeapon = weapon;
            weapon = held == null || held.def.weapon == WeaponKind.None ? WeaponType.Fists : held.def.weapon == WeaponKind.Pistol ? WeaponType.Pistol : WeaponType.Melee;
            if (weapon != prevWeapon) { _reloadT = 0f; _charging = false; }
            if (Input.GetKeyDown(KeyCode.R)) StartReload();
            bool lmbDown = Input.GetMouseButtonDown(0) && !overUI;
            if (lmbDown && InCombat && _inv != null && (_inv.Busy || _inv.QueuedCount > 0)) _inv.CancelActions("动作被打断");

            _cd -= dt;
            if (_reloadT > 0f)
            {
                _reloadT -= dt;
                if (_reloadT <= 0f && held != null && held.def.weapon == WeaponKind.Pistol)
                {
                    int got = _inv != null ? _inv.Take("ammo9", magSize - held.ammo) : 0;
                    held.ammo += got;
                    PrototypeHUD.Toast("换弹完成");
                }
            }

            bool grabbed = _pc != null && _pc.GrabbedBy != null;
            if (grabbed && lmbDown && _cd <= 0f)
            {
                Push();
                _charging = false;
            }
            else if (InCombat && weapon == WeaponType.Fists)
            {
                if (lmbDown && _cd <= 0f) { _charging = true; _chargeT = 0f; }
                if (_charging)
                {
                    _chargeT += dt;
                    if (!Input.GetMouseButton(0))
                    {
                        _charging = false;
                        Punch(_chargeT < 0.15f ? 0f : Charge01);
                    }
                }
            }
            else if (InCombat && weapon == WeaponType.Melee)
            {
                _charging = false;
                if (lmbDown && _cd <= 0f) MeleeSwing(held);
            }
            else
            {
                _charging = false;
                if (InCombat && weapon == WeaponType.Pistol && lmbDown && _cd <= 0f) Shoot();
            }

            UpdateSwing(dt);
            UpdateMelee(dt);

            // visuals
            if (_rig == null) _rig = GetComponentInChildren<Character3D>();
            if (_rig != null)
            {
                if (weapon == WeaponType.Melee) _rig.SetHeld(2, held.def.reach, held.def.color);
                else _rig.SetHeld(weapon == WeaponType.Pistol ? 1 : 0, 0f, default);
                var off = _inv != null ? _inv.GetSlot(EquipSlot.OffHand) : null;
                _rig.SetLeftHeld(off != null && off.def.isLight && off != held ? 1 : 0, off != null && off.on && off.charge > 0f);
                _rig.meleeGuard = Mathf.MoveTowards(_rig.meleeGuard, InCombat && weapon == WeaponType.Melee ? 1f : 0f, dt * 8f);
                _aim = Mathf.MoveTowards(_aim, InCombat && weapon == WeaponType.Pistol && !Reloading ? 1f : 0f, dt * 8f);
                _rig.aim = _aim;
                _punchT = Mathf.Max(0f, _punchT - dt);
                float pa = _punchT > 0f ? Mathf.Sin((1f - _punchT / _punchDur) * Mathf.PI) : 0f;
                _rig.punch = _punchFar ? 0f : pa;
                _rig.punchFar = _punchFar ? pa : 0f;
                _guard = Mathf.MoveTowards(_guard, InCombat && weapon == WeaponType.Fists ? 1f : 0f, dt * 8f);
                _rig.guard = _guard;
                _rig.charge = IsCharging ? Charge01 : 0f;
            }
            _crosshair.enabled = InCombat;
            if (InCombat && PlayerVision.Instance != null)
            {
                Vector2 m = PlayerVision.Instance.MouseWorld;
                _crosshair.transform.position = new Vector3(m.x, m.y, IsoView.LevelZ(Level) - 0.02f);
                _crosshair.transform.rotation = Quaternion.identity;
            }
        }

        Vector2 AimDir => PlayerVision.Instance != null ? PlayerVision.Instance.AimDir : (_pc != null ? _pc.Facing : Vector2.right);
        /// <summary>戴了手套，出拳不容易伤手。</summary>
        float GloveFactor => _inv != null && _inv.GetSlot(EquipSlot.Hands) != null ? 0.3f : 1f;
        int Level => _agent != null ? _agent.level : 0;

        void StartReload()
        {
            if (weapon != WeaponType.Pistol || Reloading || mag >= magSize) return;
            if (reserve <= 0) { PrototypeHUD.Toast("没有备用子弹了"); return; }
            _reloadT = reloadTime;
            PrototypeHUD.Toast("换弹中……");
            NoiseSystem.Emit(transform.position, 2f, Level, gameObject);
        }

        float _punchDur = 0.22f;

        /// <summary>被抓住时左键：把丧尸推开。</summary>
        void Push()
        {
            var z = _pc.GrabbedBy;
            _cd = 0.5f;
            _punchDur = 0.25f; _punchT = _punchDur; _punchFar = false;
            if (_body != null) _body.Spend(pushStamina, BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.Torso);
            Vector2 dir = ((Vector2)z.transform.position - (Vector2)transform.position).normalized;
            z.PushedAway(dir);
            NoiseSystem.Emit(transform.position, 3f, Level, gameObject);
            PrototypeHUD.Toast("把丧尸推开了！");
        }

        // ------------------------------------------------------------------ punch
        /// <summary>出拳。charge = 0 是快速直拳，0~1 是蓄力直拳（蓄满 1 秒）。</summary>
        void Punch(float charge)
        {
            bool power = charge > 0f;
            bool exhausted = _body != null && _body.Stamina <= 0.01f;
            float sm = _inv != null ? _inv.SwingMul : 1f;
            _cd = (power ? 0.65f : punchCooldown * 0.8f) * (exhausted ? 1.6f : 1f) / sm;
            _punchDur = power ? 0.3f : 0.2f;
            _punchT = _punchDur;
            // quick jabs alternate left / right; the charged straight is always the rear (near) hand
            _punchFar = !power && _nextFar;
            if (!power) _nextFar = !_nextFar;
            var hand = _punchFar ? BodyPart.HandL : BodyPart.HandR;
            var fore = _punchFar ? BodyPart.ForearmL : BodyPart.ForearmR;
            var upper = _punchFar ? BodyPart.UpperArmL : BodyPart.UpperArmR;
            if (_body != null) _body.Spend((power ? punchStamina * 2f : punchStamina) * (_inv != null ? _inv.StaminaMul : 1f), upper, fore, BodyPart.Torso);
            // 不在这里直接判定命中：开始一次“挥拳”，之后每帧检测拳头碰撞箱有没有碰到丧尸 / 墙
            _swing = new Swing
            {
                active = true,
                t = 0f,
                dur = power ? 0.4f : (_punchFar ? 0.3f : 0.4f),
                power = power,
                charge = charge,
                exhausted = exhausted,
                hand = hand,
                hasPrev = false,
                wallDone = false,
            };
            _swingHit.Clear();
        }

        // ------------------------------------------------------------------ fist hitbox
        struct Swing
        {
            public bool active, power, exhausted, hasPrev, wallDone;
            public float t, dur, charge;
            public BodyPart hand;
            public Vector2 prevL, prevR;
        }
        Swing _swing;
        readonly System.Collections.Generic.HashSet<Zombie> _swingHit = new System.Collections.Generic.HashSet<Zombie>();

        [Header("拳头碰撞箱")]
        public float fistRadius = 0.12f;
        public float zombieBodyRadius = 0.3f;
        public bool debugFist;

        /// <summary>
        /// 挥拳过程中每帧取左右拳骨骼的位置（换算到 2D 地面），
        /// 只有拳头扫过的线段真的碰到丧尸身体（圆）才算打中，每次挥拳每只丧尸最多打一次。
        /// </summary>
        void UpdateSwing(float dt)
        {
            if (!_swing.active) return;
            _swing.t += dt;
            if (_swing.t > _swing.dur || _rig == null) { _swing.active = false; return; }
            if (!_rig.TryGetFistGround(true, out var fl, out _) || !_rig.TryGetFistGround(false, out var fr, out _)) { _swing.active = false; return; }
            if (!_swing.hasPrev) { _swing.prevL = fl; _swing.prevR = fr; _swing.hasPrev = true; return; }

            // 用伸得更远（沿瞄准方向）的那只拳头作为打击拳
            Vector2 root = transform.position;
            Vector2 dir = AimDir;
            bool useL = Vector2.Dot(fl - root, dir) > Vector2.Dot(fr - root, dir);
            Vector2 a = useL ? _swing.prevL : _swing.prevR;
            Vector2 b = useL ? fl : fr;
            _swing.prevL = fl; _swing.prevR = fr;
            float k = _swing.t / _swing.dur;
            if (debugFist) Debug.DrawLine(new Vector3(a.x, a.y, -1f), new Vector3(b.x, b.y, -1f), Color.red, 0.5f);
            if (k < 0.1f || k > 0.8f) return;   // 收拳阶段不算

            bool any = false;
            foreach (var z in Zombie.All.ToArray())
            {
                if (z == null || z.IsDead || z.Level != Level || _swingHit.Contains(z)) continue;
                Vector2 c = z.transform.position;
                if (DistPointSegment(c, a, b) > zombieBodyRadius + fistRadius) continue;
                _swingHit.Add(z);
                any = true;
                float mul = _swing.power ? Mathf.Lerp(1.2f, chargedDamageMul, _swing.charge) : 1f;
                float dmg = Random.Range(punchDamage.x, punchDamage.y) * mul * (_body != null ? _body.RightArmFactor : 1f) * (_swing.exhausted ? 0.6f : 1f);
                Vector2 hitDir = (c - root).sqrMagnitude > 0.0001f ? (c - root).normalized : dir;
                z.TakeHit(dmg, hitDir, _swing.power ? Mathf.Lerp(2f, 4.5f, _swing.charge) : 1.6f, gameObject);
                NoiseSystem.Emit(transform.position, _swing.power ? 4f : 3f, Level, gameObject);
                if (_body != null && Random.value < handInjuryChance * (_swing.power ? 1.4f : 1f) * GloveFactor)
                {
                    _body.Injure(_swing.hand, Random.Range(4f, 10f) * (_swing.power ? 1.5f : 1f));
                    PrototypeHUD.Toast("拳头打伤了");
                }
            }
            if (any) return;

            // 拳头碰到墙：手受伤（每次挥拳一次）
            var tb = TestBlock.Instance;
            var cell = new Vector2Int(Mathf.FloorToInt(b.x), Mathf.FloorToInt(b.y));
            if (!_swing.wallDone && _swingHit.Count == 0 && tb != null && tb.IsWall(cell, Level, out _, out _))
            {
                _swing.wallDone = true;
                NoiseSystem.Emit(transform.position, 3f, Level, gameObject);
                if (_body != null) _body.Injure(_swing.hand, Random.Range(6f, 14f) * (_swing.power ? 1.6f : 1f) * GloveFactor);
                PrototypeHUD.Toast("一拳打在墙上，手受伤了");
            }
        }

        static float DistPointSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }

        // ------------------------------------------------------------------ melee weapon
        struct MeleeState
        {
            public bool active, hasPrev, wallDone;
            public float t, dur;
            public Item item;
            public Vector2 prevTip;
        }
        MeleeState _melee;
        readonly System.Collections.Generic.HashSet<Zombie> _meleeHit = new System.Collections.Generic.HashSet<Zombie>();

        /// <summary>挥动近战武器：越重越累，衣服太臃肿会挥得更慢。</summary>
        void MeleeSwing(Item item)
        {
            var d = item.def;
            bool exhausted = _body != null && _body.Stamina <= 0.01f;
            float sm = _inv != null ? _inv.SwingMul : 1f;
            float dur = d.swingTime / sm * (exhausted ? 1.4f : 1f);
            _cd = dur + 0.08f;
            if (_body != null) _body.Spend((4f + d.weight * 3f) * (_inv != null ? _inv.StaminaMul : 1f), BodyPart.UpperArmR, BodyPart.ForearmR, BodyPart.Torso);
            _rig?.PlaySwing(dur);
            _melee = new MeleeState { active = true, t = 0f, dur = dur, item = item };
            _meleeHit.Clear();
            NoiseSystem.Emit(transform.position, 2f, Level, gameObject);
        }

        /// <summary>武器碰撞判定：握把→尖端这一段，加上尖端这一帧扫过的轨迹，碰到丧尸身体才算打中。</summary>
        void UpdateMelee(float dt)
        {
            if (!_melee.active) return;
            _melee.t += dt;
            if (_melee.t > _melee.dur || _rig == null || _melee.item == null) { _melee.active = false; return; }
            if (!_rig.TryGetWeaponGround(out var hand, out var tip)) return;
            Vector2 prev = _melee.hasPrev ? _melee.prevTip : tip;
            _melee.prevTip = tip; _melee.hasPrev = true;
            if (debugFist) Debug.DrawLine(new Vector3(hand.x, hand.y, -1f), new Vector3(tip.x, tip.y, -1f), Color.yellow, 0.5f);
            float k = _melee.t / _melee.dur;
            if (k < 0.25f || k > 0.85f) return;   // 抬手和收回阶段不算
            var d = _melee.item.def;
            Vector2 root = transform.position;
            bool any = false;
            foreach (var z in Zombie.All.ToArray())
            {
                if (z == null || z.IsDead || z.Level != Level || _meleeHit.Contains(z)) continue;
                Vector2 c = z.transform.position;
                float r = zombieBodyRadius + 0.04f;
                if (DistPointSegment(c, hand, tip) > r && DistPointSegment(c, prev, tip) > r) continue;
                _meleeHit.Add(z);
                any = true;
                float dmg = d.damage * Mathf.Lerp(0.5f, 1f, _melee.item.condition) * (_body != null ? _body.RightArmFactor : 1f);
                Vector2 dir = (c - root).sqrMagnitude > 0.0001f ? (c - root).normalized : AimDir;
                z.TakeHit(dmg, dir, d.knock, gameObject);
                NoiseSystem.Emit(transform.position, 4f, Level, gameObject);
                _melee.item.condition = Mathf.Max(0.05f, _melee.item.condition - 0.01f);
            }
            if (any || _melee.wallDone) return;
            var tb = TestBlock.Instance;
            var cell = new Vector2Int(Mathf.FloorToInt(tip.x), Mathf.FloorToInt(tip.y));
            if (tb != null && tb.IsWall(cell, Level, out _, out _))
            {
                _melee.wallDone = true;
                var b = tb.FindBuilding(cell);
                if (b != null) tb.HitWall(b, Level, cell, d.weight >= 1.5f ? 1 : 0, tip, gameObject);
                NoiseSystem.Emit(transform.position, 5f, Level, gameObject);
                PrototypeHUD.Toast(d.weight >= 1.5f ? "砸在墙上" : "打在墙上，没什么用");
            }
        }

        // ------------------------------------------------------------------ pistol
        void Shoot()
        {
            if (Reloading) return;
            if (mag <= 0) { PrototypeHUD.Toast("弹匣空了，按 R 换弹"); _cd = 0.3f; return; }
            HeldItem.ammo--;
            _cd = shootCooldown;
            Vector2 eye = transform.position;
            float spread = (_pc != null && _pc.Velocity.magnitude > 0.2f ? 6f : 2.5f) * (_body != null && _body.Stamina <= 0.01f ? 2f : 1f);
            Vector2 dir = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * AimDir;

            var tb = TestBlock.Instance;
            float wallD = pistolRange; Vector2Int wallCell = default; Building wallB = null;
            bool hitWall = tb != null && tb.RayWall(eye, dir, pistolRange, Level, out wallD, out wallCell, out wallB);

            Zombie best = null; float bestT = wallD;
            foreach (var z in Zombie.All.ToArray())
            {
                if (z == null || z.IsDead || z.Level != Level) continue;
                Vector2 v = (Vector2)z.transform.position + new Vector2(0f, 0.3f) - eye;
                float t = Vector2.Dot(v, dir);
                if (t <= 0f || t >= bestT) continue;
                float perp = Mathf.Abs(v.x * dir.y - v.y * dir.x);
                if (perp > 0.38f) continue;
                best = z; bestT = t;
            }
            Vector2 end = eye + dir * bestT;
            if (best != null) best.TakeHit(pistolDamage, dir, 0.8f, gameObject);
            else if (hitWall && wallB != null) tb.HitWall(wallB, Level, wallCell, 1, end, gameObject);

            NoiseSystem.Emit(transform.position, pistolNoise, Level, gameObject);
            float hz = IsoView.LevelZ(Level) - 1.05f;   // 枪口高度
            StartCoroutine(Tracer(new Vector3(eye.x + dir.x * 0.45f, eye.y + dir.y * 0.45f, hz), new Vector3(end.x, end.y, hz)));
            if (best == null && !hitWall) { }
        }

        IEnumerator Tracer(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            if (_lineMat == null) _lineMat = new Material(Shader.Find("Sprites/Default"));
            lr.sharedMaterial = _lineMat;
            lr.positionCount = 2;
            lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.widthMultiplier = 0.035f;
            lr.sortingOrder = 26000;
            var flash = new GameObject("MuzzleFlash").AddComponent<SpriteRenderer>();
            flash.sprite = _crosshair.sprite;
            flash.color = new Color(1f, 0.85f, 0.4f, 0.9f);
            flash.transform.position = a;
            flash.gameObject.AddComponent<IsoBillboard>();
            flash.transform.localScale = Vector3.one * 0.6f;
            flash.sortingOrder = 26001;
            for (float t = 0f; t < 0.08f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.08f;
                var c = new Color(1f, 0.9f, 0.5f, k);
                lr.startColor = c; lr.endColor = new Color(1f, 0.9f, 0.5f, k * 0.3f);
                yield return null;
            }
            Destroy(go);
            Destroy(flash.gameObject);
        }

        // ------------------------------------------------------------------ sprites
        static Sprite MakePistolSprite()
        {
            // 24 x 12 px, points to +X, pivot at the grip
            string[] m =
            {
                "........................",
                "........................",
                "..XXXXXXXXXXXXXXXXXXXX..",
                "..XHHHHHHHHHHHHHHHHHHX..",
                "..XXXXXXXXXXXXXXXXXXXX..",
                "..XXXXX.................",
                "..XXXXX.X...............",
                "..XXXXXX................",
                "..XXXXX.................",
                "..XXXX..................",
                "........................",
                "........................",
            };
            int w = m[0].Length, h = m.Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char c = m[y][x];
                    px[(h - 1 - y) * w + x] = c == 'X' ? new Color(0.13f, 0.13f, 0.15f) : c == 'H' ? new Color(0.35f, 0.36f, 0.4f) : Color.clear;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(4f / w, 0.45f), 96f);
        }

        static Sprite MakeCrosshair()
        {
            const int s = 21;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int dx = x - 10, dy = y - 10;
                    bool on = (dx == 0 && Mathf.Abs(dy) >= 3 && Mathf.Abs(dy) <= 8) || (dy == 0 && Mathf.Abs(dx) >= 3 && Mathf.Abs(dx) <= 8);
                    px[y * s + x] = on ? Color.white : Color.clear;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 48f);
        }
    }
}
