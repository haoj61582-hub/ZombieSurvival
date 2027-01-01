using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>
    /// 记录一个角色（玩家 / 丧尸 / NPC）当前在第几层、在哪栋楼里。
    /// 物理层：第 n 层的角色在 Layer 20+n，第 n 层的墙在 Layer 8+n，只和同一层的东西碰撞。
    /// </summary>
    public class FloorAgent : MonoBehaviour
    {
        public const int AgentLayerBase = 20;
        public const int WallLayerBase = 8;
        public const int MaxLevels = 4;

        public int level;
        [System.NonSerialized] public Building building;

        public Vector2Int Cell => new Vector2Int(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y));

        void LateUpdate()
        {
            int want = AgentLayerBase + Mathf.Clamp(level, 0, MaxLevels - 1);
            if (gameObject.layer != want) gameObject.layer = want;
        }

        /// <summary>设置"不同楼层互不碰撞"的物理规则（启动时调用一次）。</summary>
        public static void SetupCollisionMatrix()
        {
            for (int i = 0; i < MaxLevels; i++)
                for (int j = 0; j < MaxLevels; j++)
                {
                    Physics2D.IgnoreLayerCollision(AgentLayerBase + i, WallLayerBase + j, i != j);
                    Physics2D.IgnoreLayerCollision(AgentLayerBase + i, AgentLayerBase + j, i != j);
                }
        }
    }
}
