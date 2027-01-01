using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// 测试街区的物资：起点旁边放一套测试装备，每栋楼每层随机放一些物品，街上零星散落一些。
    /// </summary>
    public static class LootSpawner
    {
        static readonly (string id, float weight, int min, int max)[] Indoor =
        {
            ("water", 3f, 1, 1), ("canned", 3f, 1, 1), ("biscuit", 2f, 1, 1), ("bandage", 3f, 1, 3), ("painkiller", 1.5f, 1, 2),
            ("knife", 1.5f, 1, 1), ("bat", 1f, 1, 1), ("crowbar", 0.8f, 1, 1), ("pistol", 0.4f, 1, 1), ("ammo9", 1.2f, 6, 18),
            ("tshirt", 2f, 1, 1), ("shirt", 1.5f, 1, 1), ("sweater", 1.5f, 1, 1), ("downjacket", 0.8f, 1, 1), ("leatherjacket", 0.6f, 1, 1),
            ("longjohns", 1.2f, 1, 1), ("jeans", 1.5f, 1, 1), ("cargo", 1f, 1, 1), ("shorts", 1f, 1, 1), ("undershirt", 1f, 1, 1),
            ("hardhat", 0.6f, 1, 1), ("glasses", 0.8f, 1, 1), ("mask", 1f, 1, 1), ("gasmask", 0.3f, 1, 1), ("scarf", 0.8f, 1, 1),
            ("gloves", 1f, 1, 1), ("kneepad", 0.6f, 1, 1), ("elbowpad", 0.6f, 1, 1), ("forearmguard", 0.4f, 1, 1), ("shinguard", 0.4f, 1, 1),
            ("sneakers", 1.2f, 1, 1), ("belt", 0.8f, 1, 1), ("fannypack", 0.6f, 1, 1), ("backpack", 0.6f, 1, 1), ("hikingpack", 0.3f, 1, 1),
            ("vest", 0.2f, 1, 1), ("flashlight", 0.8f, 1, 1), ("battery", 1.2f, 1, 3), ("trenchcoat", 0.6f, 1, 1), ("boots", 0.5f, 1, 1), ("motohelmet", 0.2f, 1, 1), ("shoulderpad", 0.3f, 1, 1), ("thighguard", 0.3f, 1, 1), ("upperarmguard", 0.3f, 1, 1),
        };

        static readonly string[] StarterKit =
        {
            "backpack", "crowbar", "bat", "trenchcoat", "tshirt", "shorts", "leatherjacket", "sweater", "downjacket", "jeans", "longjohns", "cargo",
            "boots", "motohelmet", "gloves", "forearmguard", "pistol", "ammo9", "bandage", "water", "flashlight", "battery", "belt",
        };

        public static void SpawnAll(TestBlock tb, Vector2 start, int seed = 1234)
        {
            if (tb == null) return;
            var rng = new System.Random(seed);

            // 起点旁边：一套测试装备
            int k = 0;
            for (int i = 0; i < StarterKit.Length; i++)
            {
                var it = ItemDB.Create(StarterKit[i], StarterKit[i] == "ammo9" ? 24 : 1);
                if (it == null) continue;
                Vector2 p = start + new Vector2(-3.2f + (k % 9) * 0.8f, 0.9f + (k / 9) * 0.8f);
                var c = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (!tb.Walkable(c, 0)) p = start + new Vector2(-3.2f + (k % 9) * 0.8f, -0.4f);
                WorldItem.Spawn(it, p, 0);
                k++;
            }

            // 建筑里：每层 3~6 件
            foreach (var b in tb.Buildings)
                for (int li = 0; li < b.levels.Count; li++)
                {
                    var L = b.levels[li];
                    if (L.collapsed) continue;
                    int n = 3 + rng.Next(4);
                    for (int i = 0; i < n; i++)
                    {
                        for (int tries = 0; tries < 30; tries++)
                        {
                            var c = new Vector2Int(rng.Next(b.rect.xMin, b.rect.xMax), rng.Next(b.rect.yMin, b.rect.yMax));
                            if (!tb.Walkable(c, li) || L.up.Contains(c) || L.down.Contains(c)) continue;
                            var it = Roll(rng);
                            if (it == null) break;
                            WorldItem.Spawn(it, new Vector2(c.x + 0.2f + (float)rng.NextDouble() * 0.6f, c.y + 0.2f + (float)rng.NextDouble() * 0.6f), li);
                            break;
                        }
                    }
                }

            // 街上：零星 10 件
            for (int i = 0; i < 10; i++)
                for (int tries = 0; tries < 30; tries++)
                {
                    var c = new Vector2Int(rng.Next(0, TestBlock.MapW), rng.Next(0, TestBlock.MapH));
                    if (tb.FindBuilding(c) != null || !tb.Walkable(c, 0)) continue;
                    var it = Roll(rng);
                    if (it != null) WorldItem.Spawn(it, new Vector2(c.x + 0.5f, c.y + 0.5f), 0);
                    break;
                }
        }

        static Item Roll(System.Random rng)
        {
            float total = 0f;
            foreach (var e in Indoor) total += e.weight;
            float r = (float)rng.NextDouble() * total;
            foreach (var e in Indoor)
            {
                r -= e.weight;
                if (r > 0f) continue;
                return ItemDB.Create(e.id, e.min + rng.Next(e.max - e.min + 1));
            }
            return null;
        }
    }
}
