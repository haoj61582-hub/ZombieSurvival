using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 屏幕下方的快捷栏：1 = 右手，2 = 左手，3 = 背部，4 / 5 = 腰带上挂的东西（系了腰带才能用）。
    /// 拖东西进格子 = 装备到那个位置；右键格子 = 互动菜单；双击 = 默认操作。
    /// 容器类物品的格子背景像一杯水：手电筒开着浅绿 / 关着浅红，高度 = 剩余电量；背包 = 装了多少。
    /// 按 4 / 5 把腰带上的东西抽到手上。
    /// </summary>
    public class Hotbar : MonoBehaviour
    {
        class Slot { public Image bg, fill, icon; public Text name; public ItemView view; public DropZone drop; }

        readonly Slot[] _slots = new Slot[5];
        ItemUI _ui;
        static readonly string[] Names = { "右手", "左手", "背部", "腰带", "腰带" };

        public void Build(RectTransform canvas, ItemUI ui)
        {
            _ui = ui;
            var rt = (RectTransform)transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(5 * 86f + 16f, 104f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            var back = UIKit.Panel("Back", rt, new Color(UIKit.Kraft.r, UIKit.Kraft.g, UIKit.Kraft.b, 0.85f));
            UIKit.Stretch(back.rectTransform);
            back.raycastTarget = false;

            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var bg = UIKit.Box("Slot" + (i + 1), rt, UIKit.Paper);
                UIKit.Place(bg.rectTransform, new Vector2(10f + i * 86f, -8f), new Vector2(78f, 78f));
                var ol = bg.gameObject.AddComponent<Outline>();
                ol.effectColor = UIKit.KraftDark; ol.effectDistance = new Vector2(1f, -1f);
                var fill = ItemUI.AddFill(bg.transform);
                var icon = UIKit.Icon("Icon", bg.transform, null);
                UIKit.Stretch(icon.rectTransform, 12f, 12f, 12f, 12f);
                var num = UIKit.Label("Num", bg.transform, (i + 1).ToString(), 18, UIKit.Ink, TextAnchor.UpperLeft, true);
                UIKit.Stretch(num.rectTransform, 5f, 2f, 0f, 0f);
                var name = UIKit.Label("Name", rt, Names[i], 15, UIKit.Ink, TextAnchor.MiddleCenter, true);
                UIKit.Place(name.rectTransform, new Vector2(10f + i * 86f, -86f), new Vector2(78f, 18f));
                var view = bg.gameObject.AddComponent<ItemView>();
                view.owner = ui;
                var dz = bg.gameObject.AddComponent<DropZone>();
                dz.owner = ui;
                dz.onDrop = it => OnDrop(idx, it);
                _slots[i] = new Slot { bg = bg, fill = fill, icon = icon, name = name, view = view, drop = dz };
            }
        }

        void OnDrop(int i, Item it)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null || it == null) return;
            switch (i)
            {
                case 0: inv.RequestEquipHand(it, EquipSlot.MainHand); break;
                case 1: inv.RequestEquipHand(it, EquipSlot.OffHand); break;
                case 2:
                    if (it.def.slots != null && System.Array.IndexOf(it.def.slots, EquipSlot.Back) >= 0) inv.RequestEquip(it);
                    else Gameplay.PrototypeHUD.Toast(it.def.name + " 不能背在背上");
                    break;
                default: inv.RequestPutOnBelt(it, i - 3); break;
            }
        }

        void Update()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return;
            for (int i = 0; i < 5; i++)
            {
                var s = _slots[i];
                Item it = i switch
                {
                    0 => inv.GetSlot(EquipSlot.MainHand),
                    1 => inv.GetSlot(EquipSlot.OffHand),
                    2 => inv.GetSlot(EquipSlot.Back),
                    _ => inv.belt[i - 3],
                };
                bool disabled = i >= 3 && !inv.HasBelt;
                bool secondary = i == 1 && it != null && it == inv.GetSlot(EquipSlot.MainHand);   // 双手武器
                s.view.item = it;
                s.icon.enabled = it != null;
                if (it != null) s.icon.sprite = ItemIcons.Get(it.def);
                s.icon.color = secondary ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                s.bg.color = disabled ? new Color(0.55f, 0.5f, 0.42f, 0.8f) : UIKit.Paper;
                s.name.text = disabled ? "（没腰带）" : Names[i];
                s.name.color = disabled ? UIKit.InkFaint : UIKit.Ink;
                ItemUI.UpdateFill(s.fill, secondary ? null : it);
            }
        }
    }
}
