using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>身体部位。R/L 指角色自己的右/左（正面图里，角色的右边在画面左边）。</summary>
    public enum BodyPart
    {
        Head, Torso, UpperArmR, UpperArmL, ForearmR, ForearmL, HandR, HandL,
        ThighR, ThighL, ShinR, ShinL, FootR, FootL, Lungs
    }

    /// <summary>
    /// 身体状态：各部位受伤程度（0 = 完好，100 = 最严重）+ 体力。
    /// 体力用完后还能继续消耗，但超出的部分会伤到肺和相关部位的肌肉。
    /// </summary>
    public class BodyStatus : MonoBehaviour
    {
        public const int PartCount = 15;

        [Header("体力")]
        public float maxStamina = 100f;
        public float idleRegen = 16f;
        public float walkRegen = 8f;
        [Tooltip("体力为 0 后继续消耗时，超出部分伤肺的比例")]
        public float lungStrain = 0.6f;
        [Tooltip("体力为 0 后继续消耗时，超出部分伤肌肉的比例")]
        public float muscleStrain = 0.35f;

        [Header("恢复")]
        public float healPerSecond = 0.12f;

        public float Stamina { get; private set; }
        public float Stamina01 => Stamina / maxStamina;
        [System.NonSerialized] public bool moving;

        [Header("僵尸病毒感染")]
        [Tooltip("已感染部位每秒自身感染增长")]
        public float infectionGrowth = 0.6f;
        [Tooltip("感染超过这个值后开始向相邻部位扩散")]
        public float spreadThreshold = 25f;
        public float spreadRate = 0.5f;

        readonly float[] _inf = new float[PartCount];
        public float GetInfection(BodyPart p) => _inf[(int)p];
        public void Infect(BodyPart p, float amount) { _inf[(int)p] = Mathf.Clamp(_inf[(int)p] + amount, 0f, 100f); }
        /// <summary>头部感染到 100 = 彻底变成丧尸。</summary>
        public bool FullyInfected => _inf[(int)BodyPart.Head] >= 100f;
        public bool AnyInfection { get { foreach (var v in _inf) if (v > 0f) return true; return false; } }

        static readonly BodyPart[][] Neighbors = BuildNeighbors();
        static BodyPart[][] BuildNeighbors()
        {
            var n = new System.Collections.Generic.List<BodyPart>[PartCount];
            for (int i = 0; i < PartCount; i++) n[i] = new System.Collections.Generic.List<BodyPart>();
            void Link(BodyPart a, BodyPart b) { n[(int)a].Add(b); n[(int)b].Add(a); }
            Link(BodyPart.Head, BodyPart.Torso);
            Link(BodyPart.Torso, BodyPart.Lungs);
            Link(BodyPart.Torso, BodyPart.UpperArmR); Link(BodyPart.Torso, BodyPart.UpperArmL);
            Link(BodyPart.UpperArmR, BodyPart.ForearmR); Link(BodyPart.UpperArmL, BodyPart.ForearmL);
            Link(BodyPart.ForearmR, BodyPart.HandR); Link(BodyPart.ForearmL, BodyPart.HandL);
            Link(BodyPart.Torso, BodyPart.ThighR); Link(BodyPart.Torso, BodyPart.ThighL);
            Link(BodyPart.ThighR, BodyPart.ShinR); Link(BodyPart.ThighL, BodyPart.ShinL);
            Link(BodyPart.ShinR, BodyPart.FootR); Link(BodyPart.ShinL, BodyPart.FootL);
            var r = new BodyPart[PartCount][];
            for (int i = 0; i < PartCount; i++) r[i] = n[i].ToArray();
            return r;
        }

        void UpdateInfection(float dt)
        {
            var snap = (float[])_inf.Clone();
            for (int i = 0; i < PartCount; i++)
            {
                if (snap[i] <= 0f) continue;
                _inf[i] = Mathf.Min(100f, _inf[i] + infectionGrowth * dt);
                if (snap[i] < spreadThreshold) continue;
                foreach (var nb in Neighbors[i])
                    _inf[(int)nb] = Mathf.Min(100f, _inf[(int)nb] + spreadRate * dt * (snap[i] / 100f));
            }
        }

        readonly float[] _dmg = new float[PartCount];
        float _noRegenT;

        void Awake() { Stamina = maxStamina; }

        public float Get(BodyPart p) => _dmg[(int)p];

        public void Injure(BodyPart p, float amount)
        {
            _dmg[(int)p] = Mathf.Clamp(_dmg[(int)p] + amount, 0f, 100f);
        }

        /// <summary>体力恢复倍率（衣服太热时变慢，由物品栏设置）。</summary>
        [System.NonSerialized] public float regenMul = 1f;

        public void Restore(float stamina) { Stamina = Mathf.Min(maxStamina, Stamina + stamina); }

        public void Heal(BodyPart p, float amount) { _dmg[(int)p] = Mathf.Max(0f, _dmg[(int)p] - amount); }

        /// <summary>伤得最重的部位（不含肺）。</summary>
        public BodyPart MostInjured()
        {
            var best = BodyPart.Torso; float bv = -1f;
            for (int i = 0; i < PartCount; i++)
                if ((BodyPart)i != BodyPart.Lungs && _dmg[i] > bv) { bv = _dmg[i]; best = (BodyPart)i; }
            return best;
        }

        /// <summary>消耗体力。体力不够时照样执行，但超出部分会伤到肺和 strain 里列出的部位。</summary>
        public void Spend(float amount, params BodyPart[] strain)
        {
            _noRegenT = 0.8f;
            if (Stamina >= amount) { Stamina -= amount; return; }
            float over = amount - Stamina;
            Stamina = 0f;
            Injure(BodyPart.Lungs, over * lungStrain);
            if (strain != null) foreach (var s in strain) Injure(s, over * muscleStrain);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _noRegenT -= dt;
            if (_noRegenT <= 0f)
            {
                float regen = (moving ? walkRegen : idleRegen) * (1f - 0.6f * Get(BodyPart.Lungs) / 100f) * regenMul;
                Stamina = Mathf.Min(maxStamina, Stamina + regen * dt);
            }
            for (int i = 0; i < PartCount; i++) if (_dmg[i] > 0f) _dmg[i] = Mathf.Max(0f, _dmg[i] - healPerSecond * dt);
            UpdateInfection(dt);
        }

        /// <summary>腿伤导致的移动速度倍率（0.55 ~ 1）。</summary>
        public float LegFactor
        {
            get
            {
                float s = Get(BodyPart.ThighR) + Get(BodyPart.ThighL) + Get(BodyPart.ShinR) + Get(BodyPart.ShinL) + Get(BodyPart.FootR) + Get(BodyPart.FootL);
                return 1f - 0.45f * (s / 600f);
            }
        }

        /// <summary>右手出拳的力量倍率（手和手臂越伤越弱）。</summary>
        public float RightArmFactor => 1f - 0.5f * (Get(BodyPart.HandR) + Get(BodyPart.ForearmR) + Get(BodyPart.UpperArmR)) / 300f;

        public void ResetAll()
        {
            for (int i = 0; i < PartCount; i++) { _dmg[i] = 0f; _inf[i] = 0f; }
            Stamina = maxStamina;
        }

        /// <summary>被挠时随机选一个部位（手臂、手、躯干）。</summary>
        public static BodyPart RandomScratchTarget()
        {
            var parts = new[] { BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.ForearmR, BodyPart.ForearmL, BodyPart.HandR, BodyPart.HandL, BodyPart.Torso };
            return parts[Random.Range(0, parts.Length)];
        }

        /// <summary>被咬时随机选一个部位（手臂最容易被咬）。</summary>
        public static BodyPart RandomBiteTarget()
        {
            float r = Random.value;
            if (r < 0.08f) return BodyPart.Head;
            if (r < 0.30f) return BodyPart.Torso;
            if (r < 0.80f)
            {
                var arms = new[] { BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.ForearmR, BodyPart.ForearmL, BodyPart.HandR, BodyPart.HandL };
                return arms[Random.Range(0, arms.Length)];
            }
            var legs = new[] { BodyPart.ThighR, BodyPart.ThighL, BodyPart.ShinR, BodyPart.ShinL };
            return legs[Random.Range(0, legs.Length)];
        }
    }
}
