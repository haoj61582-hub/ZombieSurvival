using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>破坏墙体时飞出的碎块（简单粒子）。</summary>
    public class DebrisPiece : MonoBehaviour
    {
        Vector2 _vel;
        float _t, _life, _floorY;
        SpriteRenderer _sr;
        static Sprite _sprite;

        public static void Burst(Vector2 pos, Color color, int count)
        {
            if (_sprite == null) _sprite = WorldArt.Square(Color.white, 6);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Debris");
                go.transform.position = new Vector3(pos.x + Random.Range(-0.3f, 0.3f), pos.y + Random.Range(0.2f, 0.7f), 0f);
                var d = go.AddComponent<DebrisPiece>();
                d._sr = go.AddComponent<SpriteRenderer>();
                d._sr.sprite = _sprite;
                d._sr.color = color * Random.Range(0.7f, 1.1f);
                d._sr.sortingOrder = 20000;
                d._vel = new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(1.5f, 4f));
                d._life = Random.Range(0.5f, 0.9f);
                d._floorY = pos.y + Random.Range(-0.4f, 0.1f);
            }
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_t > _life) { Destroy(gameObject); return; }
            _vel.y -= 14f * Time.deltaTime;
            var p = transform.position + (Vector3)(_vel * Time.deltaTime);
            if (p.y < _floorY) { p.y = _floorY; _vel *= 0.3f; }
            transform.position = p;
            var c = _sr.color; c.a = 1f - _t / _life; _sr.color = c;
        }
    }
}
