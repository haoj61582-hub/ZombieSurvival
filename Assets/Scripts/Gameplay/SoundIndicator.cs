using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>围绕玩家显示的"声音方向"箭头，几秒后淡出。</summary>
    public class SoundIndicator : MonoBehaviour
    {
        Transform _follow;
        Vector2 _dir;
        float _t, _loud;
        SpriteRenderer _sr;
        static Sprite _arrow;
        const float Life = 1.4f;

        public static void Spawn(Transform follow, Vector2 sourcePos, float loudness)
        {
            if (_arrow == null) _arrow = MakeArrow();
            var go = new GameObject("SoundIndicator");
            var s = go.AddComponent<SoundIndicator>();
            s._follow = follow;
            Vector2 center = (Vector2)follow.position + new Vector2(0f, 0.9f);
            s._dir = (sourcePos - center).sqrMagnitude > 0.001f ? (sourcePos - center).normalized : Vector2.up;
            s._loud = loudness;
            s._sr = go.AddComponent<SpriteRenderer>();
            s._sr.sprite = _arrow;
            s._sr.sortingOrder = 31000;
            float sc = Mathf.Lerp(0.6f, 1.3f, loudness);
            go.transform.localScale = new Vector3(sc, sc, 1f);
            s.Place();
        }

        void Place()
        {
            if (_follow == null) return;
            Vector2 center = (Vector2)_follow.position + new Vector2(0f, 0.9f);
            transform.position = center + _dir * 1.35f;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_dir.y, _dir.x) * Mathf.Rad2Deg);
        }

        void LateUpdate()
        {
            _t += Time.deltaTime;
            if (_t >= Life || _follow == null) { Destroy(gameObject); return; }
            Place();
            float a = 1f - _t / Life;
            var c = Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.2f, 0.15f), _loud);
            c.a = a * Mathf.Lerp(0.5f, 1f, _loud);
            _sr.color = c;
        }

        static Sprite MakeArrow()
        {
            // pixel chevron pointing right
            string[] m =
            {
                "XX......",
                ".XX.....",
                "..XX....",
                "...XX...",
                "....XX..",
                "...XX...",
                "..XX....",
                ".XX.....",
                "XX......",
            };
            const int sc = 4;
            int w = m[0].Length * sc, h = m.Length * sc;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[w * h];
            for (int y = 0; y < m.Length; y++)
                for (int x = 0; x < m[0].Length; x++)
                {
                    Color c = m[y][x] == 'X' ? Color.white : Color.clear;
                    for (int yy = 0; yy < sc; yy++) for (int xx = 0; xx < sc; xx++) px[((m.Length - 1 - y) * sc + yy) * w + x * sc + xx] = c;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 96f);
        }
    }
}
