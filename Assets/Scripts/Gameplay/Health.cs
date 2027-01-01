using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>生命值。受伤时整个角色闪红。</summary>
    public class Health : MonoBehaviour
    {
        public float max = 100f;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        public event Action<float, Vector2> OnDamaged;   // 伤害, 来源方向
        public event Action OnDied;

        void Awake() { Current = max; }

        public void Damage(float amount, Vector2 fromDir)
        {
            if (IsDead) return;
            Current = Mathf.Max(0f, Current - amount);
            OnDamaged?.Invoke(amount, fromDir);
            if (!_flashing) StartCoroutine(Flash());
            if (Current <= 0f) OnDied?.Invoke();
        }

        public void ResetHealth() { Current = max; }

        bool _flashing;

        IEnumerator Flash()
        {
            _flashing = true;
            var model = GetComponentInChildren<ZombieSurvival.Character.Character3D>();
            if (model != null)
            {
                model.Flash(0.1f);
                yield return new WaitForSeconds(0.1f);
                _flashing = false;
                yield break;
            }
            var srs = GetComponentsInChildren<SpriteRenderer>();
            var cols = new List<Color>(srs.Length);
            foreach (var s in srs) { cols.Add(s.color); s.color = new Color(1f, 0.35f, 0.3f, s.color.a); }
            yield return new WaitForSeconds(0.1f);
            for (int i = 0; i < srs.Length; i++) if (srs[i] != null) srs[i].color = cols[i];
            _flashing = false;
        }
    }
}
