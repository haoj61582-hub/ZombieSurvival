using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 让物体始终正对镜头（头顶图标之类）。
    /// 设置了 agent 时，物体会放在这个角色所在楼层地面上方 height 格的位置。
    /// </summary>
    public class IsoBillboard : MonoBehaviour
    {
        public FloorAgent agent;
        public float height;

        void LateUpdate()
        {
            if (agent != null)
            {
                var p = agent.transform.position;
                transform.position = new Vector3(p.x, p.y, IsoView.LevelZ(agent.level) - height);
            }
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
