using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 玩家移动：WASD / 方向键 八方向移动，Shift 跑步，按住 Ctrl 或 C 潜行。
    /// 根据移动方向切换角色朝向（正侧面 / 背侧面 + 左右镜像），并驱动拼装角色的走路动画。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        public enum MoveMode { Idle, Walk, Run, Sneak }

        [Header("速度（单位/秒，1 单位 = 1 格 = 96 像素）")]
        public float walkSpeed = 2.4f;
        public float runSpeed = 4.4f;
        public float sneakSpeed = 1.2f;
        public float acceleration = 30f;

        [Header("动画")]
        public Character3D rig;
        [Tooltip("走一个完整步伐循环（左右脚各一步）移动的距离")]
        public float strideLength = 1.3f;

        [Header("噪音半径（单位），给丧尸听觉用")]
        public float walkNoise = 4f;
        public float runNoise = 9f;
        public float sneakNoise = 1f;

        public MoveMode Mode { get; private set; }
        public bool IsSneaking { get; private set; }
        public Vector2 Facing { get; private set; } = new Vector2(0.7f, -0.7f);
        public float NoiseRadius { get; private set; }
        public Vector2 Velocity => _rb != null ? _rb.linearVelocity : Vector2.zero;

        Rigidbody2D _rb;
        Vector2 _input;
        Vector2 _vel;
        float _crouch;
        int _lastStep;
        Health _health;
        ZombieSurvival.World.FloorAgent _agent;
        Vector3 _spawn;
        float _deadT;
        BodyStatus _body;
        PlayerCombat _combat;
        bool _turned;
        ZombieSurvival.Items.PlayerInventory _inv;

        /// <summary>正在抓住玩家的丧尸（被抓住时移动速度 -80%）。</summary>
        [System.NonSerialized] public Zombie GrabbedBy;

        [Header("体力消耗（每秒）")]
        public float runStaminaPerSecond = 14f;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            if (rig == null) rig = GetComponentInChildren<Character3D>();
            if (rig == null) rig = Character3D.Attach(transform, false, false);
            _health = GetComponent<Health>();
            if (_health == null) _health = gameObject.AddComponent<Health>();
            _health.OnDied += OnDied;
            _agent = GetComponent<ZombieSurvival.World.FloorAgent>();
            if (GetComponent<PlayerHearing>() == null) gameObject.AddComponent<PlayerHearing>();
            _body = GetComponent<BodyStatus>();
            if (_body == null) _body = gameObject.AddComponent<BodyStatus>();
            if (GetComponent<PlayerVision>() == null) gameObject.AddComponent<PlayerVision>();
            _combat = GetComponent<PlayerCombat>();
            if (GetComponent<ZombieSurvival.Items.PlayerInventory>() == null) gameObject.AddComponent<ZombieSurvival.Items.PlayerInventory>();
            _inv = GetComponent<ZombieSurvival.Items.PlayerInventory>();
            if (_combat == null) _combat = gameObject.AddComponent<PlayerCombat>();
            _spawn = transform.position;
            if (rig != null) rig.externalDrive = true;
        }

        void Update()
        {
            if (_health != null && _health.IsDead)
            {
                _input = Vector2.zero;
                Mode = MoveMode.Idle;
                _deadT += Time.deltaTime;
                if (_deadT > 2.5f) Respawn();
                return;
            }
            _input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (_input.sqrMagnitude > 1f) _input.Normalize();
            // 等距视角：WASD 按屏幕方向走（W = 屏幕上方 = 地图东北）
            _input = IsoView.ScreenToWorldDir(_input);
            IsSneaking = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            bool combat = _combat != null && _combat.InCombat;
            bool run = !IsSneaking && !combat && Input.GetKey(KeyCode.LeftShift) && (_inv == null || _inv.CanRun);
            bool moving = _input.sqrMagnitude > 0.01f;
            if (moving && _inv != null && (_inv.Busy || _inv.QueuedCount > 0)) _inv.CancelActions("一走动，手上的事就停下了");

            Mode = !moving ? MoveMode.Idle : IsSneaking ? MoveMode.Sneak : run ? MoveMode.Run : MoveMode.Walk;
            NoiseRadius = (Mode == MoveMode.Run ? runNoise : Mode == MoveMode.Walk ? walkNoise : Mode == MoveMode.Sneak ? sneakNoise : 0f) * (_inv != null ? _inv.NoiseMul : 1f);

            if (combat && PlayerVision.Instance != null)
            {
                // combat mode: always face the mouse
                var a = PlayerVision.Instance.AimDir;
                float ang = Mathf.Round(Mathf.Atan2(a.y, a.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
                Facing = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            }
            else if (moving)
            {
                float ang = Mathf.Round(Mathf.Atan2(_input.y, _input.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
                Facing = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            }
            if (_body != null)
            {
                _body.moving = moving;
                if (Mode == MoveMode.Run) _body.Spend(runStaminaPerSecond * (_inv != null ? _inv.StaminaMul : 1f) * Time.deltaTime, BodyPart.ThighR, BodyPart.ThighL, BodyPart.ShinR, BodyPart.ShinL);
                if (_body.FullyInfected && !_turned) TurnIntoZombie();
            }
            Animate();
        }


        void FixedUpdate()
        {
            float speed = Mode == MoveMode.Run ? runSpeed : Mode == MoveMode.Sneak ? sneakSpeed : walkSpeed;
            if (_combat != null && _combat.InCombat) speed *= 0.85f;
            if (_combat != null && _combat.IsCharging) speed *= 0.7f;
            if (GrabbedBy != null) speed *= 0.2f;
            if (_body != null) speed *= _body.LegFactor;
            if (_inv != null) speed *= _inv.MoveMul;
            Vector2 target = _input * speed;
            _vel = Vector2.MoveTowards(_vel, target, acceleration * Time.fixedDeltaTime);
            _rb.linearVelocity = _vel;
        }

        void Animate()
        {
            if (rig == null) return;
            // facing: up-ish directions use the back view; left uses mirroring
            // continuous 360° facing: aim direction in combat, movement direction otherwise
            if (_combat != null && _combat.InCombat && PlayerVision.Instance != null) rig.facing = PlayerVision.Instance.AimDir;
            else if (_input.sqrMagnitude > 0.01f) rig.facing = _input.normalized;

            float speed = _vel.magnitude;
            rig.turnSpeed = 14f * (_inv != null ? _inv.TurnMul : 1f);
            rig.phase += speed / strideLength * Mathf.PI * 2f * Time.deltaTime;
            rig.moveBlend = Mathf.MoveTowards(rig.moveBlend, speed > 0.05f ? 1f : 0f, Time.deltaTime * 6f);
            rig.swing = Mode == MoveMode.Run ? 34f : Mode == MoveMode.Sneak ? 14f : 24f;
            _crouch = Mathf.MoveTowards(_crouch, IsSneaking ? 1f : 0f, Time.deltaTime * 5f);
            rig.crouch = _crouch;

            // footsteps: one noise pulse per step
            int step = Mathf.FloorToInt(rig.phase / Mathf.PI);
            if (step != _lastStep)
            {
                _lastStep = step;
                if (speed > 0.1f) ZombieSurvival.World.NoiseSystem.Emit(transform.position, NoiseRadius, _agent != null ? _agent.level : 0, gameObject);
            }
        }

        void TurnIntoZombie()
        {
            _turned = true;
            var spawner = FindFirstObjectByType<ZombieSpawner>();
            if (spawner != null) spawner.Spawn(transform.position + new Vector3(0.3f, 0f, 0f));
            _health.Damage(99999f, Vector2.zero);
            PrototypeHUD.Toast("病毒侵入大脑……你变成了丧尸");
        }

        void OnDied()
        {
            _deadT = 0f;
            _vel = Vector2.zero;
            PrototypeHUD.Toast("你被丧尸咬死了……（2 秒后在起点重生，身上的东西都掉在了尸体旁）");
            if (_inv != null) _inv.DropAll();
            if (rig != null) { rig.crouch = 1f; rig.moveBlend = 0f; }
        }

        void Respawn()
        {
            transform.position = _spawn;
            _rb.position = _spawn;
            _vel = Vector2.zero;
            if (_agent != null) { _agent.level = 0; _agent.building = null; }
            _health.ResetHealth();
            if (_body != null) _body.ResetAll();
            _turned = false;
            GrabbedBy = null;
            PrototypeHUD.Toast("已重生");
        }
    }
}
