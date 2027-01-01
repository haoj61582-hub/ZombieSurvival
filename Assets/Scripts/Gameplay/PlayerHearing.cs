using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 玩家的听觉：别人发出的声音（丧尸吼叫、咬人、远处的破坏声……）传到玩家这里时，
    /// 在声音视图（F3）打开的情况下，在角色周围显示一个指向声源的箭头。
    /// 箭头越大越红 = 声音越响越近。
    /// </summary>
    public class PlayerHearing : MonoBehaviour
    {
        public float hearingMultiplier = 1f;
        FloorAgent _agent;

        void Awake() { _agent = GetComponent<FloorAgent>(); }
        void OnEnable() { NoiseSystem.OnNoise += OnNoise; }
        void OnDisable() { NoiseSystem.OnNoise -= OnNoise; }

        void OnNoise(Vector2 pos, float radius, int level, GameObject source)
        {
            if (!NoiseSystem.SoundView || source == gameObject) return;
            int myLevel = _agent != null ? _agent.level : 0;
            if (level != myLevel) radius *= 0.5f;
            Vector2 me = (Vector2)transform.position;
            float d = Vector2.Distance(me, pos);
            if (d > radius * hearingMultiplier) return;
            float f = TestBlock.Instance != null ? TestBlock.Instance.SoundFactor(me, pos, myLevel) : 1f;
            float eff = radius * hearingMultiplier * f;
            if (d > eff) return;
            float loud = Mathf.Clamp01(1f - d / Mathf.Max(0.01f, eff));   // 1 = right next to you
            SoundIndicator.Spawn(transform, pos, loud);
        }
    }
}
