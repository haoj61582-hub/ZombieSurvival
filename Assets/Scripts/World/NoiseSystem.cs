using System;
using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>
    /// 噪音系统：任何会发出声音的行为（脚步、破坏、吼叫、枪声）都调用 Emit。
    /// 丧尸和玩家都订阅 OnNoise：在半径内、且隔墙衰减后仍能听到时就算"听到了"。
    /// 声音视图（F3）打开时：显示玩家自己发出的声波圈，以及玩家听到的声音来自哪个方向。
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<Vector2, float, int, GameObject> OnNoise; // 位置, 半径(格), 楼层, 发声者
        public static bool SoundView;
        public static GameObject Player;

        public static void Emit(Vector2 pos, float radius, int level = 0, GameObject source = null)
        {
            if (radius <= 0f) return;
            OnNoise?.Invoke(pos, radius, level, source);
            if (SoundView && source != null && source == Player) NoiseRing.Spawn(pos, radius);
        }
    }
}
