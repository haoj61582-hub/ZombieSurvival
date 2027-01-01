using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Gameplay;
using ZombieSurvival.World;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// 掉在地上的物品：平铺在地面上显示图标（被视野迷雾正常遮挡），在玩家看不到的楼层时隐藏。
    /// </summary>
    public class WorldItem : MonoBehaviour
    {
        public static readonly List<WorldItem> All = new List<WorldItem>();

        public Item item;
        public int level;
        SpriteRenderer _sr;
        float _checkT;

        public static WorldItem Spawn(Item it, Vector2 pos, int level)
        {
            if (it == null) return null;
            var go = new GameObject("Item_" + it.def.id);
            var wi = go.AddComponent<WorldItem>();
            wi.item = it;
            wi.level = level;
            wi._sr = go.AddComponent<SpriteRenderer>();
            wi._sr.sprite = ItemIcons.Get(it.def);
            wi._sr.sharedMaterial = IsoView.SpriteMaterial;
            wi._sr.sortingOrder = -50;
            go.transform.position = new Vector3(pos.x, pos.y, IsoView.LevelZ(level) - 0.02f);
            // 平放在地上：图标的"上"对准屏幕上方（东北），并抵消斜视角的压缩
            go.transform.rotation = Quaternion.Euler(0f, 0f, -45f + Random.Range(-15f, 15f));
            go.transform.localScale = new Vector3(1f, 1.6f, 1f);
            All.Add(wi);
            return wi;
        }

        public static WorldItem Find(Item it)
        {
            foreach (var w in All) if (w != null && w.item == it) return w;
            return null;
        }

        public void Despawn()
        {
            All.Remove(this);
            Destroy(gameObject);
        }

        void OnDestroy() { All.Remove(this); }

        void LateUpdate()
        {
            _checkT -= Time.deltaTime;
            if (_checkT > 0f) return;
            _checkT = 0.2f;
            var tb = TestBlock.Instance;
            var cell = new Vector2Int(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y));
            bool vis = tb == null || tb.IsVisibleToPlayer(cell, level);
            if (_sr.enabled != vis) _sr.enabled = vis;
        }
    }
}
