using UnityEngine;

namespace ZombieSurvival.Gameplay
{
    /// <summary>原型地面：运行时生成一大块平铺的草地网格。</summary>
    public class PrototypeGround : MonoBehaviour
    {
        public Vector2 size = new Vector2(60f, 60f);

        void Awake()
        {
            var sr = gameObject.GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = ZombieSurvival.World.WorldArt.Grass();
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.sortingOrder = -32000;
        }
    }
}
