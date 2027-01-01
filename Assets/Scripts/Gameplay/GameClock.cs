using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>游戏时钟：现实 20 分钟 = 游戏 1 天。尸体消失、昼夜循环等都用它。</summary>
    public class GameClock : MonoBehaviour
    {
        public static GameClock Instance { get; private set; }
        public float realSecondsPerDay = 1200f;
        public float startHour = 8f;

        public static double TotalHours { get; private set; }
        public static int Day => (int)(TotalHours / 24.0) + 1;
        public static float Hour => (float)(TotalHours % 24.0);
        public static string Text => $"第 {Day} 天  {(int)Hour:00}:{(int)((Hour % 1f) * 60f):00}";

        /// <summary>时间快进（测试用）。</summary>
        public static void Advance(double hours) { TotalHours += hours; }

        void Awake()
        {
            Instance = this;
            TotalHours = startHour;
        }

        void Update()
        {
            TotalHours += Time.deltaTime * 24.0 / realSecondsPerDay;
        }
    }
}
