using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 像素化后处理：先把画面渲染到低分辨率，再用最近邻放大，让 3D 人物和 2D 像素画风格统一。
    /// F4 切换像素倍率（1 = 关闭，2，3）。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PixelateEffect : MonoBehaviour
    {
        [Range(1, 4)] public int factor = 2;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4))
            {
                factor = factor >= 3 ? 1 : factor + 1;
                PrototypeHUD.Toast(factor == 1 ? "像素化：关" : "像素化：" + factor + " 倍");
            }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (factor <= 1) { Graphics.Blit(src, dst); return; }
            int w = Mathf.Max(1, src.width / factor), h = Mathf.Max(1, src.height / factor);
            var low = RenderTexture.GetTemporary(w, h, 0, src.format);
            low.filterMode = FilterMode.Point;
            src.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, low);
            Graphics.Blit(low, dst);
            RenderTexture.ReleaseTemporary(low);
        }
    }
}
