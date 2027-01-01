using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>可以把物品拖进来的区域（列表、装备位、衣物层）。拖着物品经过时高亮。</summary>
    public class DropZone : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public ItemUI owner;
        public System.Action<Item> onDrop;
        public System.Action<bool> onHover;
        Image _img;
        Color _base;

        void Awake()
        {
            _img = GetComponent<Image>();
            if (_img != null) _base = _img.color;
        }

        public void OnDrop(PointerEventData e)
        {
            var it = owner != null ? owner.Dragging : null;
            if (it != null) onDrop?.Invoke(it);
            SetHighlight(false);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (owner != null && owner.Dragging != null) SetHighlight(true);
            onHover?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            SetHighlight(false);
            onHover?.Invoke(false);
        }

        void SetHighlight(bool on)
        {
            if (_img == null) return;
            _img.color = on ? Color.Lerp(_base, UIKit.Highlight, 0.7f) : _base;
        }
    }
}
