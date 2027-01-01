using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 昼夜：按游戏时间改变整个画面的环境光（白天正常、黄昏偏橙、夜里很暗偏蓝、清晨慢慢变亮）。
    /// 夜里玩家的视野缩短到身边一小段；手里的手电筒开着时，视野就是手电筒照亮的范围。
    /// 丧尸夜里视力变差（听力不变），但能看到手电筒的光。
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        public static DayNight Instance { get; private set; }

        /// <summary>0 = 白天，1 = 深夜。</summary>
        public static float Night01 { get; private set; }
        public static Color Ambient { get; private set; } = Color.white;

        [Header("颜色")]
        public Color day = Color.white;
        public Color dusk = new Color(1f, 0.72f, 0.5f);
        public Color night = new Color(0.16f, 0.18f, 0.3f);
        public Color dawn = new Color(0.75f, 0.7f, 0.85f);

        static readonly int AmbientId = Shader.PropertyToID("_IsoAmbient");
        static readonly int CharAmbientId = Shader.PropertyToID("_CharAmbient");

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            Shader.SetGlobalVector(AmbientId, Vector4.zero);
            Shader.SetGlobalVector(CharAmbientId, Vector4.zero);
        }

        void Update()
        {
            float h = GameClock.Hour;
            Color c; float n;
            if (h >= 6.5f && h < 17.5f) { c = day; n = 0f; }
            else if (h >= 17.5f && h < 19.5f) { float t = Mathf.InverseLerp(17.5f, 19.5f, h); c = Color.Lerp(day, dusk, t); n = t * 0.3f; }
            else if (h >= 19.5f && h < 21.5f) { float t = Mathf.InverseLerp(19.5f, 21.5f, h); c = Color.Lerp(dusk, night, t); n = Mathf.Lerp(0.3f, 1f, t); }
            else if (h >= 21.5f || h < 4.5f) { c = night; n = 1f; }
            else if (h < 5.5f) { float t = Mathf.InverseLerp(4.5f, 5.5f, h); c = Color.Lerp(night, dawn, t); n = Mathf.Lerp(1f, 0.4f, t); }
            else { float t = Mathf.InverseLerp(5.5f, 6.5f, h); c = Color.Lerp(dawn, day, t); n = Mathf.Lerp(0.4f, 0f, t); }
            Ambient = c;
            Night01 = n;
            Shader.SetGlobalVector(AmbientId, new Vector4(c.r, c.g, c.b, 1f));
            // 人物：被手电筒照着时亮一些
            var inv = PlayerInventory.Instance;
            Color ch = inv != null && inv.LightOn ? Color.Lerp(c, Color.white, 0.75f) : c;
            Shader.SetGlobalVector(CharAmbientId, new Vector4(ch.r, ch.g, ch.b, 1f));
        }
    }
}
