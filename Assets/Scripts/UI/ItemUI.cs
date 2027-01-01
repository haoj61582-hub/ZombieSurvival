using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 物品界面的公共部分（物品栏、快捷栏共用）：拖拽、右键互动菜单、鼠标停留详情、容量背景。
    /// 右键菜单里列出所有能做的事（装备到左 / 右手、挂到腰带、解除装备、开关手电筒、换电池……），
    /// 容器类物品（手电筒电量、背包容量、弹匣）的剩余量也显示在菜单顶部。
    /// </summary>
    public class ItemUI : MonoBehaviour
    {
        public static ItemUI Instance { get; private set; }

        public static readonly Color LightOnColor = new Color(0.55f, 0.88f, 0.5f, 0.8f);
        public static readonly Color LightOffColor = new Color(0.95f, 0.5f, 0.45f, 0.8f);
        public static readonly Color ContainerColor = new Color(0.55f, 0.8f, 0.6f, 0.7f);
        public static readonly Color AmmoColor = new Color(0.95f, 0.8f, 0.35f, 0.7f);

        public PlayerInventory inv;
        public Item Dragging { get; private set; }
        public bool MenuOpen => _menu != null;

        RectTransform _canvasRT;
        Image _ghost;
        RectTransform _tooltip;
        Text _tooltipText;
        RectTransform _menu;

        public void Init(RectTransform canvas, PlayerInventory inventory)
        {
            Instance = this;
            _canvasRT = canvas;
            inv = inventory;

            _ghost = UIKit.Icon("DragGhost", _canvasRT, null);
            _ghost.rectTransform.sizeDelta = new Vector2(52f, 52f);
            _ghost.rectTransform.anchorMin = _ghost.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _ghost.gameObject.SetActive(false);

            var tip = UIKit.Panel("Tooltip", _canvasRT, UIKit.Paper);
            tip.raycastTarget = false;
            _tooltip = tip.rectTransform;
            _tooltip.anchorMin = _tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltip.pivot = new Vector2(0f, 1f);
            _tooltip.sizeDelta = new Vector2(300f, 200f);
            _tooltipText = UIKit.Label("Text", _tooltip, "", 17, UIKit.Ink, TextAnchor.UpperLeft);
            UIKit.Stretch(_tooltipText.rectTransform, 10f, 8f, 10f, 8f);
            _tooltip.gameObject.SetActive(false);
        }

        void Update()
        {
            if (Dragging != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRT, Input.mousePosition, null, out var lp);
                _ghost.rectTransform.anchoredPosition = lp;
                _ghost.transform.SetAsLastSibling();
            }
            if (_tooltip.gameObject.activeSelf)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRT, Input.mousePosition, null, out var lp);
                _tooltip.anchoredPosition = lp + new Vector2(18f, -18f);
            }
            if (_menu != null && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
                && !RectTransformUtility.RectangleContainsScreenPoint(_menu, Input.mousePosition, null)) CloseMenu();
        }

        // ================================================================== fill background
        /// <summary>容器类物品的剩余量（0~1）和背景颜色：手电筒 = 电量（开着浅绿，关着浅红），背包 = 装了多少，手枪 = 弹匣。</summary>
        public static bool FillInfo(Item it, out float level, out Color color)
        {
            level = 0f; color = Color.clear;
            if (it == null) return false;
            if (it.def.isLight) { level = it.charge; color = it.on ? LightOnColor : LightOffColor; return true; }
            if (it.def.IsBag) { level = Mathf.Clamp01(it.ContentsWeight / Mathf.Max(0.01f, it.def.capacity)); color = ContainerColor; return true; }
            if (it.def.weapon == WeaponKind.Pistol) { level = it.ammo / 12f; color = AmmoColor; return true; }
            return false;
        }

        /// <summary>给一个格子 / 一行加上"水杯"式的背景（从下往上填充）。</summary>
        public static Image AddFill(Transform parent)
        {
            var f = UIKit.Box("Fill", parent, Color.clear, false);
            var rt = f.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            f.transform.SetAsFirstSibling();
            return f;
        }

        public static void UpdateFill(Image fill, Item it)
        {
            if (fill == null) return;
            if (FillInfo(it, out float level, out Color c))
            {
                fill.enabled = true;
                fill.color = c;
                fill.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(level));
            }
            else fill.enabled = false;
        }

        // ================================================================== drag
        public void BeginDrag(Item it)
        {
            Dragging = it;
            CloseMenu();
            HideTooltip();
            _ghost.sprite = ItemIcons.Get(it.def);
            _ghost.gameObject.SetActive(true);
            _ghost.transform.SetAsLastSibling();
        }

        public void EndDrag()
        {
            Dragging = null;
            _ghost.gameObject.SetActive(false);
        }

        public void DefaultAction(Item it) { CloseMenu(); inv?.RequestDefault(it); }

        // ================================================================== context menu
        struct Act { public string label; public Action act; public bool info; }

        List<Act> Actions(Item it)
        {
            var acts = new List<Act>();
            void A(string label, Action a) => acts.Add(new Act { label = label, act = a });
            void I(string label) => acts.Add(new Act { label = label, info = true });
            var d = it.def;
            bool onGround = WorldItem.Find(it) != null;
            bool worn = inv.IsWorn(it), onBelt = inv.IsOnBelt(it);
            bool inMain = inv.GetSlot(EquipSlot.MainHand) == it, inOff = inv.GetSlot(EquipSlot.OffHand) == it;
            bool twoHanded = d.slots != null && d.slots.Contains(EquipSlot.MainHand) && d.slots.Contains(EquipSlot.OffHand);

            // 剩余量
            if (d.isLight) I($"电量 {it.charge * 100f:0}%（{(it.on ? "开着" : "关着")}）");
            if (d.IsBag) I($"容量 {it.ContentsWeight:0.0} / {d.capacity:0} 公斤");
            if (d.weapon == WeaponKind.Pistol) I($"弹匣 {it.ammo} / 12");

            if (onGround)
            {
                A("捡起", () => inv.RequestPickUp(it));
                if (d.handheld)
                {
                    A(twoHanded ? "拿在手上（双手）" : "装备到右手", () => inv.RequestEquipHand(it, EquipSlot.MainHand));
                    if (!twoHanded) A("装备到左手", () => inv.RequestEquipHand(it, EquipSlot.OffHand));
                }
                else if (d.Wearable) A("直接穿上", () => inv.RequestEquip(it));
                if (!d.IsBag && inv.Bag != null) A("捡进" + inv.Bag.def.name, () => inv.RequestPutInto(it, inv.Bag));
                if (d.beltable && inv.FreeBeltIndex() >= 0) A("捡起挂到腰带", () => inv.RequestPutOnBelt(it, -1));
                return acts;
            }

            if (d.use != UseEffect.None && !worn) A("使用", () => inv.RequestUse(it));
            if (d.isLight)
            {
                A(it.on ? "关闭手电筒" : "打开手电筒", () => inv.RequestToggleLight(it));
                if (inv.Count("battery") > 0) A("更换电池", () => inv.RequestReplaceBattery(it));
            }
            if (d.handheld)
            {
                if (twoHanded) { if (!inMain) A("拿在手上（双手）", () => inv.RequestEquipHand(it, EquipSlot.MainHand)); }
                else
                {
                    if (!inMain) A("装备到右手", () => inv.RequestEquipHand(it, EquipSlot.MainHand));
                    if (!inOff) A("装备到左手", () => inv.RequestEquipHand(it, EquipSlot.OffHand));
                }
            }
            else if (d.Wearable && !worn) A("穿上", () => inv.RequestEquip(it));
            if (d.beltable && !onBelt && inv.FreeBeltIndex() >= 0) A("放到腰带", () => inv.RequestPutOnBelt(it, -1));
            if (worn || onBelt) A(d.handheld ? "解除装备" : "脱下", () => inv.RequestUnequip(it));
            if (worn && d.layer != WearLayer.None)
            {
                var list = d.layer == WearLayer.Top ? inv.topLayers : inv.bottomLayers;
                int idx = list.IndexOf(it);
                if (idx < list.Count - 1) A("往外穿一层", () => inv.RequestInsertLayer(it, d.layer, idx + 2));
                if (idx > 0) A("往里穿一层", () => inv.RequestInsertLayer(it, d.layer, idx - 1));
            }
            if (!worn && !onBelt && !d.IsBag && inv.Bag != null && !inv.Bag.contents.Contains(it)) A("放进" + inv.Bag.def.name, () => inv.RequestPutInto(it, inv.Bag));
            if (!worn && !onBelt && !d.IsBag && inv.WaistBag != null && !inv.WaistBag.contents.Contains(it)) A("放进腰包", () => inv.RequestPutInto(it, inv.WaistBag));
            if (!worn && !onBelt && !inv.carried.Contains(it)) A("拿到身上", () => inv.RequestToCarried(it));
            A("丢在地上", () => inv.RequestDrop(it));
            return acts;
        }

        public void ShowMenu(Item it) { if (it != null) ShowMenu(new List<Item> { it }); }

        /// <summary>右键菜单：每件物品一段（标题 + 剩余量 + 能做的事）。</summary>
        public void ShowMenu(List<Item> items)
        {
            CloseMenu();
            HideTooltip();
            if (inv == null || items == null || items.Count == 0) return;
            var rows = new List<(string label, Action act, bool info, bool title)>();
            foreach (var it in items)
            {
                rows.Add((it.DisplayName, null, true, true));
                foreach (var a in Actions(it)) rows.Add((a.label, a.act, a.info, false));
            }
            var m = UIKit.Panel("Menu", _canvasRT, UIKit.Paper);
            _menu = m.rectTransform;
            _menu.anchorMin = _menu.anchorMax = new Vector2(0.5f, 0.5f);
            _menu.pivot = new Vector2(0f, 1f);
            float h = 6f;
            foreach (var r in rows) h += r.title || r.info ? 26f : 34f;
            _menu.sizeDelta = new Vector2(190f, h + 4f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRT, Input.mousePosition, null, out var lp);
            // 别超出屏幕下边
            float bottom = -_canvasRT.rect.height * 0.5f + 10f;
            if (lp.y - h < bottom) lp.y = bottom + h;
            _menu.anchoredPosition = lp;
            float y = -4f;
            int i = 0;
            foreach (var r in rows)
            {
                if (r.title || r.info)
                {
                    var t = UIKit.Label("Row" + i, _menu, r.label, r.title ? 17 : 15, r.title ? UIKit.Ink : new Color(0.25f, 0.45f, 0.25f), TextAnchor.MiddleLeft, r.title);
                    UIKit.Place(t.rectTransform, new Vector2(10f, y), new Vector2(176f, 26f));
                    y -= 26f;
                }
                else
                {
                    var act = r.act;
                    var b = UIKit.MakeButton("Act" + i, _menu, r.label, 16, () => { CloseMenu(); act?.Invoke(); }, new Color(1f, 1f, 1f, 0.3f));
                    UIKit.Place((RectTransform)b.transform, new Vector2(4f, y), new Vector2(182f, 30f));
                    y -= 34f;
                }
                i++;
            }
            _menu.SetAsLastSibling();
        }

        /// <summary>右键单击自己：显示两只手上拿着的东西的互动菜单。</summary>
        public void ShowHandsMenu()
        {
            if (inv == null) return;
            var items = new List<Item>();
            foreach (var s in new[] { EquipSlot.MainHand, EquipSlot.OffHand })
            {
                var it = inv.GetSlot(s);
                if (it != null && !items.Contains(it)) items.Add(it);
            }
            if (items.Count == 0) { Gameplay.PrototypeHUD.Toast("手上没有拿东西"); return; }
            ShowMenu(items);
        }

        public void CloseMenu()
        {
            if (_menu != null) Destroy(_menu.gameObject);
            _menu = null;
        }

        // ================================================================== tooltip
        public void ShowTooltip(Item it)
        {
            if (Dragging != null || _menu != null || it == null) return;
            var d = it.def;
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(d.name).Append("</b>");
            if (it.count > 1) sb.Append(" ×").Append(it.count);
            sb.Append('\n').Append(ItemDB.CategoryName(d.category)).Append("　").Append(it.Weight.ToString("0.0#")).Append(" 公斤");
            if (d.handheld) sb.Append("\n可以拿在手上").Append(d.beltable ? "，可以挂在腰带上" : "");
            else if (d.Wearable)
            {
                string where = d.layer == WearLayer.Top ? "上衣（可叠穿）" : d.layer == WearLayer.Bottom ? "下装（可叠穿）" : string.Join("、", d.slots.Select(ItemDB.SlotName));
                sb.Append("\n穿戴位置：").Append(where);
            }
            if (it.condition < 0.999f) sb.Append("\n耐久：").Append((it.condition * 100f).ToString("0")).Append('%');
            if (d.scratch > 0f || d.bite > 0f) sb.Append($"\n防抓 {d.scratch * 100f:0}%　防咬 {d.bite * 100f:0}%");
            if (d.warmth > 0f || d.bulk > 0f) sb.Append($"\n保暖 +{d.warmth:0.#}　臃肿 +{d.bulk:0.#}");
            if (d.IsBag) sb.Append($"\n容量 {it.ContentsWeight:0.#} / {d.capacity:0} 公斤，减重 {d.reduction * 100f:0}%");
            if (d.isLight) sb.Append($"\n电量 {it.charge * 100f:0}%（{(it.on ? "开着" : "关着")}），照明 {d.lightRange:0} 格");
            if (d.weapon == WeaponKind.Melee) sb.Append($"\n伤害 {d.damage:0}　长度 {d.reach:0.##}　挥动 {d.swingTime:0.##} 秒");
            if (d.weapon == WeaponKind.Pistol) sb.Append($"\n伤害 {d.damage:0}　弹匣 {it.ammo}/12");
            if (!string.IsNullOrEmpty(d.desc)) sb.Append("\n<color=#6b4f33>").Append(d.desc).Append("</color>");
            sb.Append("\n<color=#8a7556>右键：互动菜单</color>");
            _tooltipText.text = sb.ToString();
            int lines = sb.ToString().Split('\n').Length;
            _tooltip.sizeDelta = new Vector2(300f, 20f + lines * 23f);
            _tooltip.gameObject.SetActive(true);
            _tooltip.SetAsLastSibling();
        }

        public void HideTooltip()
        {
            if (_tooltip != null) _tooltip.gameObject.SetActive(false);
        }
    }
}
