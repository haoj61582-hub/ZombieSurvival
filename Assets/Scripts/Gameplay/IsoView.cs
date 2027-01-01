using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 等距（斜 45° 俯视）视角的公共设置。
    /// 世界坐标约定：地面是 XY 平面（x = 东，y = 北），高度朝 -Z（离镜头更近）。
    /// 第 n 层楼的地面在 z = -n × 层高。摄像机从西南方向斜 30° 往下看，所以能看到建筑的南面和西面。
    /// </summary>
    public static class IsoView
    {
        public const float Elevation = 30f;
        public static float FloorHeight => WorldArt.WallHeightUnits;
        public static float LevelZ(int level) => -level * FloorHeight;

        /// <summary>屏幕"右"对应的地面方向（东南）。</summary>
        public static readonly Vector2 ScreenRight = new Vector2(0.70710678f, -0.70710678f);
        /// <summary>屏幕"上"对应的地面方向（东北）。</summary>
        public static readonly Vector2 ScreenUp = new Vector2(0.70710678f, 0.70710678f);

        /// <summary>把屏幕方向的输入（WASD）换算成地面方向。</summary>
        public static Vector2 ScreenToWorldDir(Vector2 v) => ScreenRight * v.x + ScreenUp * v.y;

        public static Vector3 ViewDir
        {
            get
            {
                float c = Mathf.Cos(Elevation * Mathf.Deg2Rad), s = Mathf.Sin(Elevation * Mathf.Deg2Rad);
                return new Vector3(ScreenUp.x * c, ScreenUp.y * c, s);
            }
        }

        public static Quaternion CameraRotation => Quaternion.LookRotation(ViewDir, Vector3.back);

        /// <summary>鼠标射线和高度为 z 的水平面的交点。</summary>
        public static Vector2 MouseOnPlane(Camera cam, float z)
        {
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Mathf.Abs(ray.direction.z) < 1e-5f) return ray.origin;
            float t = (z - ray.origin.z) / ray.direction.z;
            var q = ray.origin + ray.direction * t;
            return new Vector2(q.x, q.y);
        }

        static Material _sprite;
        /// <summary>地面 / 地板 / 屋顶等平面贴图用的材质（带视野迷雾）。</summary>
        public static Material SpriteMaterial
        {
            get
            {
                if (_sprite == null)
                {
                    var sh = Shader.Find("ZombieSurvival/IsoSprite");
                    _sprite = new Material(sh != null ? sh : Shader.Find("Sprites/Default")) { name = "IsoSprite" };
                }
                return _sprite;
            }
        }
    }
}
