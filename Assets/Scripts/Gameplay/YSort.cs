using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvival.Gameplay
{
    /// <summary>按脚底 Y 坐标排序：越靠下（越靠近镜头）画得越靠前。</summary>
    public class YSort : MonoBehaviour
    {
        public int offset;
        SortingGroup _group;

        void Awake()
        {
            _group = GetComponent<SortingGroup>();
            if (_group == null) _group = gameObject.AddComponent<SortingGroup>();
        }

        void LateUpdate()
        {
            _group.sortingOrder = offset - Mathf.RoundToInt(transform.position.y * 100f);
        }
    }
}
