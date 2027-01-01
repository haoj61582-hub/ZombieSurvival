using UnityEngine;
using UnityEngine.EventSystems;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 界面里代表一件物品的元素（列表行、装备位、衣物层）：
    /// 拖拽 = 移动物品；双击 = 默认操作；右键 = 菜单；鼠标停留 = 详情。
    /// </summary>
    public class ItemView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Item item;
        public ItemUI owner;
        /// <summary>鼠标移上去时额外执行（比如高亮人形图上的部位）。</summary>
        public System.Action<bool> onHover;

        public void OnBeginDrag(PointerEventData e)
        {
            if (item == null || owner == null || e.button != PointerEventData.InputButton.Left) return;
            owner.BeginDrag(item);
        }

        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e) { owner?.EndDrag(); }

        public void OnPointerClick(PointerEventData e)
        {
            if (item == null || owner == null) return;
            if (e.button == PointerEventData.InputButton.Right) owner.ShowMenu(item);
            else if (e.button == PointerEventData.InputButton.Left && e.clickCount >= 2) owner.DefaultAction(item);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (item != null) owner?.ShowTooltip(item);
            onHover?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            owner?.HideTooltip();
            onHover?.Invoke(false);
        }
    }
}
