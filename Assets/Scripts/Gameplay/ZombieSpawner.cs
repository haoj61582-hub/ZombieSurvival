using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>测试用：开局在街区里随机放丧尸（室外若干只，商店和木屋一楼各一只）。按 Z 在鼠标附近再放一只。</summary>
    public class ZombieSpawner : MonoBehaviour
    {
        public GameObject[] zombiePrefabs;
        public int outdoorCount = 7;
        public float minDistanceFromPlayer = 9f;
        public int seed = 1234;

        void Start()
        {
            var tb = TestBlock.Instance;
            if (zombiePrefabs == null || zombiePrefabs.Length == 0 || tb == null) return;
            var rng = new System.Random(seed);
            var player = FindFirstObjectByType<PlayerController>();
            Vector2 pp = player != null ? (Vector2)player.transform.position : Vector2.zero;
            var map = new RectInt(1, 1, TestBlock.MapW - 2, TestBlock.MapH - 2);
            int placed = 0, guard = 0;
            while (placed < outdoorCount && guard++ < 500)
            {
                var c = tb.RandomWalkableCell(rng, map, 0);
                if (tb.FindBuilding(c) != null) continue;
                var p = c + new Vector2(0.5f, 0.5f);
                if (Vector2.Distance(p, pp) < minDistanceFromPlayer) continue;
                Spawn(p);
                placed++;
            }
            foreach (var name in new[] { "商店", "木屋" })
                foreach (var b in tb.Buildings)
                    if (b.name == name)
                    {
                        var inner = new RectInt(b.rect.xMin + 1, b.rect.yMin + 1, b.rect.width - 2, b.rect.height - 2);
                        Spawn(tb.RandomWalkableCell(rng, inner, 0) + new Vector2(0.5f, 0.5f));
                    }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Z) && Camera.main != null && zombiePrefabs != null && zombiePrefabs.Length > 0)
            {
                Vector2 m = PlayerVision.Instance != null ? PlayerVision.Instance.MouseWorld : IsoView.MouseOnPlane(Camera.main, 0f);
                var tb = TestBlock.Instance;
                var cell = new Vector2Int(Mathf.FloorToInt(m.x), Mathf.FloorToInt(m.y));
                if (tb == null || tb.Walkable(cell, 0)) Spawn(cell + new Vector2(0.5f, 0.5f));
            }
        }

        public GameObject Spawn(Vector2 pos)
        {
            var prefab = zombiePrefabs[Random.Range(0, zombiePrefabs.Length)];
            return Instantiate(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
        }
    }
}
