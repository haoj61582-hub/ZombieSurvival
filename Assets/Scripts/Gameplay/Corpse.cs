using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvival.Character;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>丧尸尸体：倒在地上，游戏时间 3 天后消失。只在玩家视野内显示。</summary>
    public class Corpse : MonoBehaviour
    {
        public double lifetimeHours = 72.0;
        double _diedAt;
        Character3D _model;
        FloorAgent _agent;
        bool _visible = true;

        public static void Make(GameObject zombie, Vector2 hitDir)
        {
            var c = zombie.AddComponent<Corpse>();
            c._diedAt = GameClock.TotalHours;
            c._agent = zombie.GetComponent<FloorAgent>();
            c._model = zombie.GetComponentInChildren<Character3D>();
            foreach (var col in zombie.GetComponents<Collider2D>()) col.enabled = false;
            var rb = zombie.GetComponent<Rigidbody2D>();
            if (rb != null) { rb.linearVelocity = Vector2.zero; rb.bodyType = RigidbodyType2D.Kinematic; }
            var sg = zombie.GetComponent<SortingGroup>();
            if (sg != null) sg.sortingOrder = -1;   // under living characters and walls
            if (c._model != null) c._model.SetDead(hitDir);
            var icon = zombie.transform.Find("Icon");
            if (icon != null) Destroy(icon.gameObject);
            var cone = zombie.transform.Find("VisionCone");
            if (cone != null) Destroy(cone.gameObject);
        }

        void Update()
        {
            if (GameClock.TotalHours - _diedAt >= lifetimeHours) Destroy(gameObject);
        }

        void LateUpdate()
        {
            if (_model == null) return;
            bool vis = (TestBlock.Instance == null || TestBlock.Instance.IsVisibleToPlayer(_agent))
                       && (PlayerVision.Instance == null || PlayerVision.Instance.IsVisible((Vector2)transform.position + new Vector2(0f, 0.3f)));
            if (vis != _visible) { _visible = vis; _model.gameObject.SetActive(vis); }
        }
    }
}
