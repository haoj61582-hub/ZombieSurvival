using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Character;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 丧尸 AI：
    /// - 游荡：在附近慢慢乱走，走走停停
    /// - 视觉：前方扇形视野，被墙挡住看不到（窗户能看穿）；潜行时视野距离减半；离得很近时背后也能察觉
    ///         看到玩家后"察觉值"慢慢上涨（头顶 ?），涨满就发现（头顶 !）开始追
    /// - 听觉：听到噪音（脚步、敲墙、枪声），按墙体隔音衰减后还在范围内，就去声音的位置查看
    /// - 追击：寻路追玩家；看不到玩家 4 秒后去最后看到的位置找，找不到就回去游荡
    /// - 攻击：贴身后每隔一段时间咬一口
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Zombie : MonoBehaviour
    {
        public enum State { Wander, Investigate, Chase, Attack }

        public static bool ShowVision;
        public static readonly List<Zombie> All = new List<Zombie>();

        [Header("移动")]
        public float wanderSpeed = 0.7f;
        public float investigateSpeed = 1.3f;
        public float chaseSpeed = 2.0f;

        [Header("感知")]
        public float visionRange = 7f;
        public float visionAngle = 110f;
        public float hearingMultiplier = 1f;
        [Tooltip("视野距离倍率（夜晚会调小）")]
        public float visionScale = 1f;

        [Header("攻击")]
        public float attackRange = 0.8f;
        public float attackInterval = 1.2f;
        public float attackDamage = 10f;
        [Tooltip("用胳膊挠的距离")]
        public float scratchRange = 1.25f;
        public float scratchInterval = 1.1f;
        public float scratchDamage = 5f;
        [Range(0f, 1f)] public float scratchInfectChance = 0.1f;
        [Tooltip("贴身抓人的距离")]
        public float grabRange = 0.62f;
        [Tooltip("被抓住后，玩家跑出这个距离就挣脱")]
        public float escapeRange = 1.1f;
        public float biteDelay = 0.75f;
        public float biteDamage = 15f;

        bool _grabbing;
        float _grabT, _grabCooldown, _swipeT, _biteAnim;

        public Character3D rig;
        [Tooltip("女性丧尸（也可以用预制体名字里带 female 来表示）")]
        public bool female;
        public State CurrentState { get; private set; }
        public bool IsDead => _health != null && _health.IsDead;
        public int Level => _agent != null ? _agent.level : 0;
        float _staggerT;

        Rigidbody2D _rb;
        FloorAgent _agent;
        Health _health;
        Transform _player;
        PlayerController _pc;
        FloorAgent _playerAgent;
        Health _playerHealth;

        Vector2 _facing = new Vector2(0.7f, -0.7f);
        Vector2 _moveVel, _target, _lastKnown;
        int _targetLevel, _lastKnownLevel;
        List<Vector3> _path;
        int _pathIdx;
        float _repathT, _stateT, _lostT, _attackT, _detect, _iconT, _lookT, _groanT;
        Vector2Int _lastCell = new Vector2Int(int.MinValue, 0);
        bool _visible = true;
        bool _waiting;
        System.Random _rng;
        SpriteRenderer _icon;
        LineRenderer _cone;
        static Sprite _qIcon, _exIcon;
        static Material _lineMat;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _agent = GetComponent<FloorAgent>();
            if (_agent == null) _agent = gameObject.AddComponent<FloorAgent>();
            _health = GetComponent<Health>();
            if (rig == null) rig = GetComponentInChildren<Character3D>();
            if (rig == null)
            {
                bool fem = female || name.ToLowerInvariant().Contains("female");
                rig = Character3D.Attach(transform, fem, true);
            }
            DressRandomly();
            _rng = new System.Random(GetInstanceID());
            _groanT = 3f + (float)_rng.NextDouble() * 8f;
            if (_qIcon == null) { _qIcon = PlaceholderArt.MakeIcon('?'); _exIcon = PlaceholderArt.MakeIcon('!'); }
            var iconGo = new GameObject("Icon");
            // 等距视角：图标放在头顶上方（-Z，跟随楼层高度），并始终正对镜头
            iconGo.transform.SetParent(transform, false);
            var bb = iconGo.AddComponent<IsoBillboard>();
            bb.agent = GetComponent<FloorAgent>();
            bb.height = 1.95f;
            _icon = iconGo.AddComponent<SpriteRenderer>();
            _icon.sortingOrder = 30000;
            _icon.enabled = false;
            NoiseSystem.OnNoise += OnNoise;
            All.Add(this);
            if (_health != null) _health.OnDied += OnDied;
        }

        /// <summary>丧尸生前穿的衣服：随机一套，破旧程度随机。</summary>
        void DressRandomly()
        {
            if (rig == null) return;
            var r = new System.Random(GetInstanceID() * 7919);
            string Pick(params string[] opts) => opts[r.Next(opts.Length)];
            var ids = new System.Collections.Generic.List<string>
            {
                Pick("jeans", "cargo", "shorts", "jeans", null),
                Pick("sneakers", "sneakers", "boots", null),
                Pick("tshirt", "shirt", "sweater", "tshirt", null),
                Pick(null, null, null, "leatherjacket", "downjacket", "trenchcoat"),
            };
            var items = new System.Collections.Generic.List<ZombieSurvival.Items.Item>();
            foreach (var id in ids)
            {
                if (id == null) continue;
                var it = ZombieSurvival.Items.ItemDB.Create(id);
                if (it == null) continue;
                it.condition = 0.2f + (float)r.NextDouble() * 0.6f;
                items.Add(it);
            }
            // 身材也随机：有瘦有壮有胖
            if (rig.appearance != null)
            {
                rig.appearance.build = (float)r.NextDouble();
                rig.appearance.fat = r.NextDouble() < 0.3 ? (float)r.NextDouble() : 0f;
                rig.ApplyAppearance();
            }
            var layers = new System.Collections.Generic.List<ClothingLayer>();
            var atts = new System.Collections.Generic.List<ClothingAttachment>();
            ZombieSurvival.Items.Outfit.Build(items, layers, atts);
            rig.SetOutfit(layers, atts);
        }

        /// <summary>被攻击：掉血、击退、僵直一小会儿，并立刻发现攻击者。</summary>
        public void TakeHit(float damage, Vector2 dir, float knockback, GameObject attacker)
        {
            if (IsDead) return;
            _lastHitDir = dir;
            if (_health != null) _health.Damage(damage, dir);
            if (IsDead) return;
            _rb.linearVelocity = dir.normalized * knockback * 3f;
            _staggerT = 0.35f;
            if (attacker != null && _player != null && attacker.transform == _player)
            {
                Release();
                _detect = 1f;
                _lastKnown = _player.position;
                _lastKnownLevel = _playerAgent != null ? _playerAgent.level : 0;
                _lostT = 0f;
                if (CurrentState != State.Chase && CurrentState != State.Attack) EnterChase();
            }
        }

        Vector2 _lastHitDir = Vector2.right;

        void OnDied()
        {
            Release();
            NoiseSystem.OnNoise -= OnNoise;
            All.Remove(this);
            _moveVel = Vector2.zero;
            Corpse.Make(gameObject, _lastHitDir);
            enabled = false;
        }


        void OnDestroy()
        {
            Release();
            NoiseSystem.OnNoise -= OnNoise;
            All.Remove(this);
        }

        void Start()
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                _pc = pc; _player = pc.transform;
                _playerAgent = pc.GetComponent<FloorAgent>();
                _playerHealth = pc.GetComponent<Health>();
            }
            EnterWander();
        }

        // ------------------------------------------------------------------ main loop
        void Update()
        {
            if (_health != null && _health.IsDead) { _moveVel = Vector2.zero; return; }
            float dt = Time.deltaTime;
            if (_staggerT > 0f)
            {
                _staggerT -= dt;
                _moveVel = Vector2.zero;
                Animate(dt);
                return;
            }
            var cell = _agent.Cell;
            if (cell != _lastCell)
            {
                _lastCell = cell;
                if (TestBlock.Instance != null) TestBlock.Instance.UpdateAgentFloor(_agent, cell, false);
            }
            _groanT -= dt;
            if (_groanT <= 0f)
            {
                _groanT = 5f + (float)_rng.NextDouble() * 9f;
                NoiseSystem.Emit(transform.position, 3.5f, _agent.level, gameObject);   // idle groan
            }
            Perceive(dt);
            _stateT += dt;
            switch (CurrentState)
            {
                case State.Wander: UpdateWander(dt); break;
                case State.Investigate: UpdateInvestigate(dt); break;
                case State.Chase: UpdateChase(dt); break;
                case State.Attack: UpdateAttack(dt); break;
            }
            UpdateIcon(dt);
            Animate(dt);
            DrawCone();
        }

        void LateUpdate()
        {
            bool vis = (TestBlock.Instance == null || TestBlock.Instance.IsVisibleToPlayer(_agent))
                       && (PlayerVision.Instance == null
                           || PlayerVision.Instance.IsVisible((Vector2)transform.position + new Vector2(0f, 0.3f))
                           || PlayerVision.Instance.IsVisible((Vector2)transform.position + new Vector2(0f, 1.3f)));
            if (vis == _visible) return;
            _visible = vis;
            if (rig != null) rig.gameObject.SetActive(vis);
            if (_icon != null) _icon.gameObject.SetActive(vis);
            if (_cone != null) _cone.gameObject.SetActive(vis);
        }

        void FixedUpdate()
        {
            if (IsDead) return;
            if (_staggerT > 0f) { _rb.linearVelocity = Vector2.MoveTowards(_rb.linearVelocity, Vector2.zero, 10f * Time.fixedDeltaTime); return; }
            _rb.linearVelocity = Vector2.MoveTowards(_rb.linearVelocity, _moveVel, 12f * Time.fixedDeltaTime);
        }

        // ------------------------------------------------------------------ perception
        bool PlayerAvailable => _player != null && (_playerHealth == null || !_playerHealth.IsDead);

        bool SameFloorAsPlayer()
        {
            if (_playerAgent == null) return true;
            if (_playerAgent.level != _agent.level) return false;
            if (_agent.level > 0 && _playerAgent.building != _agent.building) return false;
            return true;
        }

        public float EffectiveVisionRange
        {
            get
            {
                float r = visionRange * visionScale;
                // 夜里视力变差；但玩家开着手电筒时，丧尸能远远看到光
                float night = DayNight.Night01;
                var inv = ZombieSurvival.Items.PlayerInventory.Instance;
                bool lightOn = inv != null && inv.LightOn;
                r *= Mathf.Lerp(1f, lightOn ? 1.3f : 0.45f, night);
                if (_pc != null && _pc.IsSneaking) r *= 0.5f;
                return r;
            }
        }

        bool CanSeePlayer(out float dist)
        {
            dist = float.MaxValue;
            if (!PlayerAvailable || !SameFloorAsPlayer()) return false;
            Vector2 eye = (Vector2)transform.position + new Vector2(0f, 0.3f);
            Vector2 target = (Vector2)_player.position + new Vector2(0f, 0.3f);
            Vector2 to = target - eye;
            dist = to.magnitude;
            bool sneaking = _pc != null && _pc.IsSneaking;
            float close = sneaking ? 0.9f : 1.6f;
            if (dist > EffectiveVisionRange && dist > close) return false;
            if (dist > close && Vector2.Angle(_facing, to) > visionAngle * 0.5f) return false;
            if (TestBlock.Instance != null && !TestBlock.Instance.LineOfSight(eye, target, _agent.level)) return false;
            return true;
        }

        void Perceive(float dt)
        {
            if (CanSeePlayer(out float dist))
            {
                float range = Mathf.Max(1f, EffectiveVisionRange);
                float rate = Mathf.Lerp(3.5f, 0.7f, Mathf.Clamp01(dist / range));
                if (_pc != null && _pc.Mode == PlayerController.MoveMode.Run) rate *= 1.6f;
                if (CurrentState == State.Chase || CurrentState == State.Attack) rate = 99f;
                _detect = Mathf.Min(1f, _detect + rate * dt);
                if (_detect >= 1f)
                {
                    _lastKnown = _player.position;
                    _lastKnownLevel = _playerAgent != null ? _playerAgent.level : 0;
                    _lostT = 0f;
                    if (CurrentState != State.Chase && CurrentState != State.Attack) EnterChase();
                }
                else if (_detect > 0.35f && CurrentState == State.Wander)
                {
                    _facing = ((Vector2)_player.position - (Vector2)transform.position).normalized;
                    _moveVel = Vector2.zero;
                    ShowIcon(false, 0.5f);
                }
            }
            else
            {
                _detect = Mathf.Max(0f, _detect - 0.4f * dt);
                if (CurrentState == State.Chase || CurrentState == State.Attack) _lostT += dt;
            }
        }

        void OnNoise(Vector2 pos, float radius, int level, GameObject source)
        {
            if (source == gameObject) return;
            if (_health != null && _health.IsDead) return;
            int srcLevel = level;
            if (level != _agent.level) radius *= 0.5f;
            float d = Vector2.Distance(transform.position, pos);
            if (d > radius * hearingMultiplier) return;
            float f = TestBlock.Instance != null ? TestBlock.Instance.SoundFactor(transform.position, pos, _agent.level) : 1f;
            if (d > radius * hearingMultiplier * f) return;
            bool fromZombie = source != null && source.GetComponent<Zombie>() != null;
            if (CurrentState == State.Chase || CurrentState == State.Attack)
            {
                if (_lostT > 0f && !fromZombie) { _lastKnown = pos; _lastKnownLevel = srcLevel; }   // lost sight: follow the sound
                return;
            }
            // other zombies' idle groans don't attract; their alarm groans (while chasing) do
            if (fromZombie)
            {
                var z = source.GetComponent<Zombie>();
                if (z.CurrentState != State.Chase && z.CurrentState != State.Attack) return;
            }
            EnterInvestigate(pos, srcLevel);
        }

        // ------------------------------------------------------------------ states
        void EnterWander()
        {
            CurrentState = State.Wander;
            _stateT = 0f;
            _waiting = true;
            _lookT = (float)_rng.NextDouble() * 2f + 0.5f;
            _path = null;
        }

        void EnterInvestigate(Vector2 pos, int level)
        {
            CurrentState = State.Investigate;
            _stateT = 0f;
            _target = pos;
            _targetLevel = level;
            _path = null;
            _repathT = 0f;
            _waiting = false;
            ShowIcon(false, 2f);
        }

        void EnterChase()
        {
            CurrentState = State.Chase;
            _stateT = 0f;
            _path = null;
            _repathT = 0f;
            ShowIcon(true, 1.5f);
            NoiseSystem.Emit(transform.position, 5f, _agent.level, gameObject);  // groan alerts nearby zombies
        }

        void UpdateWander(float dt)
        {
            if (_waiting)
            {
                _moveVel = Vector2.zero;
                _lookT -= dt;
                if (_lookT <= 0f)
                {
                    var area = new RectInt(Mathf.FloorToInt(transform.position.x) - 5, Mathf.FloorToInt(transform.position.y) - 5, 11, 11);
                    var c = TestBlock.Instance != null ? TestBlock.Instance.RandomWalkableCell(_rng, area, _agent.level) : Vector2Int.zero;
                    _target = c + new Vector2(0.5f, 0.5f);
                    _targetLevel = _agent.level;
                    _path = null; _repathT = 0f;
                    _waiting = false;
                }
                return;
            }
            if (MoveTo(_target, _targetLevel, wanderSpeed, dt))
            {
                _waiting = true;
                _lookT = 1f + (float)_rng.NextDouble() * 3f;
            }
        }

        void UpdateInvestigate(float dt)
        {
            if (!_waiting)
            {
                if (MoveTo(_target, _targetLevel, investigateSpeed, dt) || _stateT > 20f) { _waiting = true; _stateT = 0f; _lookT = 0f; }
                return;
            }
            // look around for a few seconds
            _moveVel = Vector2.zero;
            _lookT -= dt;
            if (_lookT <= 0f)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                _facing = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                _lookT = 0.8f;
            }
            if (_stateT > 3.5f) EnterWander();
        }

        void UpdateChase(float dt)
        {
            if (!PlayerAvailable) { EnterWander(); return; }
            if (_lostT > 4f) { _detect = 0f; EnterInvestigate(_lastKnown, _lastKnownLevel); return; }
            Vector2 goal = _lostT > 0f ? _lastKnown : (Vector2)_player.position;
            int goalLevel = _lostT > 0f ? _lastKnownLevel : (_playerAgent != null ? _playerAgent.level : 0);
            float d = Vector2.Distance(transform.position, _player.position);
            if (_lostT <= 0f && d < scratchRange && SameFloorAsPlayer())
            {
                CurrentState = State.Attack;
                _attackT = 0.3f;
                _moveVel = Vector2.zero;
                return;
            }
            if (MoveTo(goal, goalLevel, chaseSpeed, dt, 0.35f) && _lostT > 0f) { _detect = 0f; EnterInvestigate(goal, goalLevel); }
        }

        /// <summary>
        /// 攻击：
        /// - 稍远（抓取距离 ~ 挠的距离）：用胳膊挠，伤害低，小概率感染
        /// - 贴身：抓住玩家（玩家减速 80%），0.75 秒内玩家没跑出范围、也没把它推开，就咬下去（必定感染）
        /// </summary>
        void UpdateAttack(float dt)
        {
            if (!PlayerAvailable) { Release(); EnterWander(); return; }
            Vector2 to = (Vector2)_player.position - (Vector2)transform.position;
            float d = to.magnitude;
            _facing = to.normalized;
            _grabCooldown -= dt;
            if (!SameFloorAsPlayer()) { Release(); CurrentState = State.Chase; return; }

            if (_grabbing)
            {
                _moveVel = Vector2.zero;
                if (d > escapeRange) { Release(); _grabCooldown = 1f; PrototypeHUD.Toast("挣脱了！"); CurrentState = State.Chase; return; }
                _grabT += dt;
                _biteAnim = Mathf.Clamp01(_grabT / biteDelay);
                if (_grabT >= biteDelay) { Bite(); Release(); _grabCooldown = 1.5f; }
                return;
            }
            if (d > scratchRange + 0.3f) { CurrentState = State.Chase; return; }
            if (d <= grabRange && _grabCooldown <= 0f) { StartGrab(); return; }
            // scratching range: shuffle closer while swiping
            _moveVel = d > grabRange ? to.normalized * 0.6f : Vector2.zero;
            _attackT -= dt;
            if (_attackT <= 0f)
            {
                _attackT = scratchInterval;
                if (d <= scratchRange) Scratch(to);
            }
        }

        void StartGrab()
        {
            _grabbing = true;
            _grabT = 0f;
            if (_pc != null) _pc.GrabbedBy = this;
            PrototypeHUD.Toast("被丧尸抓住了！跑出范围或左键推开");
            NoiseSystem.Emit(transform.position, 4f, _agent.level, gameObject);
        }

        void Release()
        {
            if (_pc != null && _pc.GrabbedBy == this) _pc.GrabbedBy = null;
            _grabbing = false;
            _biteAnim = 0f;
        }

        void Scratch(Vector2 to)
        {
            _swipeT = 0.3f;
            var body = _player.GetComponent<BodyStatus>();
            var part = BodyStatus.RandomScratchTarget();
            var inv = _player.GetComponent<ZombieSurvival.Items.PlayerInventory>();
            inv?.CancelActions();
            if (inv != null && Random.value < inv.BlockChance(part, false))
            {
                var worn = inv.Wear(part, 0.05f);
                PrototypeHUD.Toast("丧尸的抓挠被" + (worn != null ? worn.def.name : "衣服") + "挡住了");
                NoiseSystem.Emit(transform.position, 3f, _agent.level, gameObject);
                return;
            }
            if (_playerHealth != null) _playerHealth.Damage(scratchDamage, -to.normalized);
            if (body != null)
            {
                body.Injure(part, 10f);
                if (Random.value < scratchInfectChance) body.Infect(part, 15f);
            }
            PrototypeHUD.Toast("被丧尸挠了一下");
            NoiseSystem.Emit(transform.position, 3f, _agent.level, gameObject);
        }

        void Bite()
        {
            var body = _player.GetComponent<BodyStatus>();
            var part = BodyStatus.RandomBiteTarget();
            var inv = _player.GetComponent<ZombieSurvival.Items.PlayerInventory>();
            inv?.CancelActions();
            if (inv != null && Random.value < inv.BlockChance(part, true))
            {
                var worn = inv.Wear(part, 0.12f);
                PrototypeHUD.Toast("咬在了" + (worn != null ? worn.def.name : "护具") + "上，没咬穿！");
                NoiseSystem.Emit(transform.position, 4f, _agent.level, gameObject);
                return;
            }
            if (_playerHealth != null) _playerHealth.Damage(biteDamage, -_facing);
            if (body != null)
            {
                body.Injure(part, 25f);
                body.Infect(part, 40f);
            }
            PrototypeHUD.Toast("被咬了！伤口感染了僵尸病毒");
            NoiseSystem.Emit(transform.position, 4f, _agent.level, gameObject);
        }

        /// <summary>被玩家推开：松开玩家，被推退并僵直一会儿。</summary>
        public void PushedAway(Vector2 dir)
        {
            Release();
            _grabCooldown = 2.5f;
            _rb.linearVelocity = dir.normalized * 6f;
            _staggerT = 0.9f;
            CurrentState = State.Chase;
        }

        // ------------------------------------------------------------------ movement
        /// <summary>沿寻路路径走向目标（可以跨楼层，会自己走楼梯），到达返回 true。</summary>
        bool MoveTo(Vector2 goal, int goalLevel, float speed, float dt, float repathInterval = 1.5f)
        {
            Vector2 pos = transform.position;
            if (goalLevel == _agent.level && Vector2.Distance(pos, goal) < 0.3f) { _moveVel = Vector2.zero; return true; }
            _repathT -= dt;
            if (_path == null || _repathT <= 0f)
            {
                _repathT = repathInterval;
                var tb = TestBlock.Instance;
                var start = new Vector3Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y), _agent.level);
                var end = new Vector3Int(Mathf.FloorToInt(goal.x), Mathf.FloorToInt(goal.y), goalLevel);
                _path = tb != null ? GridNav.FindPath3D(start, end, tb.Walkable, tb.StairDelta, 4000, tb.CanEnter) : new List<Vector3> { new Vector3(goal.x, goal.y, goalLevel) };
                _pathIdx = 0;
                if (_path == null) { _moveVel = Vector2.zero; return true; }   // unreachable: give up
                if (_path.Count > 0) { var last = _path[_path.Count - 1]; _path[_path.Count - 1] = new Vector3(goal.x, goal.y, last.z); }
            }
            while (_pathIdx < _path.Count && Vector2.Distance(pos, _path[_pathIdx]) < 0.2f) _pathIdx++;
            if (_pathIdx >= _path.Count) { _moveVel = Vector2.zero; return goalLevel == _agent.level; }
            Vector2 dir = ((Vector2)_path[_pathIdx] - pos).normalized;
            _moveVel = dir * speed;
            _facing = Vector2.Lerp(_facing, dir, 10f * dt).normalized;
            return false;
        }

        // ------------------------------------------------------------------ visuals
        void Animate(float dt)
        {
            if (rig == null) return;
            rig.facing = _facing;
            float speed = _rb.linearVelocity.magnitude;
            rig.phase += speed / 1.1f * Mathf.PI * 2f * dt;
            rig.moveBlend = Mathf.MoveTowards(rig.moveBlend, speed > 0.05f ? 1f : 0f, dt * 5f);
            rig.swing = 16f;
            bool aggressive = CurrentState == State.Chase || CurrentState == State.Attack;
            float lunge = CurrentState == State.Attack && _attackT > attackInterval - 0.2f ? 1f : 0f;
            _swipeT = Mathf.Max(0f, _swipeT - dt);
            rig.punch = _swipeT > 0f ? Mathf.Sin((1f - _swipeT / 0.3f) * Mathf.PI) : 0f;
            rig.bite = Mathf.MoveTowards(rig.bite, _grabbing ? _biteAnim : 0f, dt * 6f);
            lunge = 0f;
            rig.armRaise = Mathf.MoveTowards(rig.armRaise, aggressive ? 1f : 0f, dt * 3f);
            rig.crouch = Mathf.MoveTowards(rig.crouch, 0.15f + lunge * 0.4f, dt * 6f);
        }

        void ShowIcon(bool alert, float time)
        {
            _icon.sprite = alert ? _exIcon : _qIcon;
            _icon.enabled = true;
            _iconT = time;
        }

        void UpdateIcon(float dt)
        {
            if (!_icon.enabled) return;
            _iconT -= dt;
            if (_iconT <= 0f && CurrentState != State.Investigate) _icon.enabled = false;
            if (CurrentState == State.Investigate && _icon.sprite != _qIcon) _icon.sprite = _qIcon;
        }

        void DrawCone()
        {
            if (!ShowVision)
            {
                if (_cone != null) _cone.enabled = false;
                return;
            }
            if (_cone == null)
            {
                var go = new GameObject("VisionCone");
                go.transform.SetParent(transform, false);
                _cone = go.AddComponent<LineRenderer>();
                if (_lineMat == null) _lineMat = new Material(Shader.Find("Sprites/Default"));
                _cone.sharedMaterial = _lineMat;
                _cone.useWorldSpace = true;
                _cone.widthMultiplier = 0.04f;
                _cone.positionCount = 14;
                _cone.loop = true;
                _cone.sortingOrder = 29000;
            }
            _cone.enabled = true;
            Vector2 o = (Vector2)transform.position + new Vector2(0f, 0.3f);
            float r = EffectiveVisionRange;
            float baseA = Mathf.Atan2(_facing.y, _facing.x);
            float half = visionAngle * 0.5f * Mathf.Deg2Rad;
            _cone.SetPosition(0, o);
            for (int i = 0; i < 13; i++)
            {
                float a = baseA - half + (2f * half) * i / 12f;
                _cone.SetPosition(i + 1, o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            Color c = CurrentState == State.Chase || CurrentState == State.Attack ? new Color(1f, 0.2f, 0.2f, 0.7f)
                    : _detect > 0.01f || CurrentState == State.Investigate ? new Color(1f, 0.85f, 0.2f, 0.7f) : new Color(1f, 1f, 1f, 0.35f);
            _cone.startColor = c; _cone.endColor = c;
        }
    }
}
