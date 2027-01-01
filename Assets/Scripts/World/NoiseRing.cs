using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>调试用：噪音发出时画一个向外扩散并淡出的圆圈，方便看到声音能传多远。</summary>
    public class NoiseRing : MonoBehaviour
    {
        LineRenderer _lr;
        float _radius, _t;
        const float Life = 0.6f;
        static Material _mat;

        public static void Spawn(Vector2 pos, float radius)
        {
            var go = new GameObject("NoiseRing");
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var r = go.AddComponent<NoiseRing>();
            r._radius = radius;
        }

        void Awake()
        {
            _lr = gameObject.AddComponent<LineRenderer>();
            if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default"));
            _lr.sharedMaterial = _mat;
            _lr.useWorldSpace = false;
            _lr.loop = true;
            _lr.positionCount = 48;
            _lr.widthMultiplier = 0.05f;
            _lr.sortingOrder = 30000;
        }

        void Update()
        {
            _t += Time.deltaTime;
            float k = _t / Life;
            if (k >= 1f) { Destroy(gameObject); return; }
            float r = _radius * Mathf.Lerp(0.3f, 1f, k);
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                _lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            var c = new Color(1f, 0.95f, 0.6f, (1f - k) * 0.6f);
            _lr.startColor = c; _lr.endColor = c;
        }
    }
}
