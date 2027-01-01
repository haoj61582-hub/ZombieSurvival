using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Gameplay;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 物品栏窗口（"末日手账"风格），三栏：
    /// 1. 身体：人形图 + 两侧装备位（一件装备可占多个位置），中间是可无限叠穿的上衣 / 下装（可调整内外顺序）
    /// 2. 随身物品：身上 / 背包 / 腰包，显示负重和穿着带来的负面效果
    /// 3. 附近：地上的物品
    /// 操作：拖拽移动；双击 = 捡起 / 穿上 / 脱下 / 使用；右键 = 菜单；鼠标停留 = 详情。
    /// </summary>
    public class InventoryWindow : MonoBehaviour
    {
        static readonly EquipSlot[] LeftSlots = { EquipSlot.Helmet, EquipSlot.Eyes, EquipSlot.Face, EquipSlot.Neck, EquipSlot.Shoulders, EquipSlot.UpperArms, EquipSlot.Elbows, EquipSlot.Forearms, EquipSlot.Hands, EquipSlot.MainHand };
        static readonly EquipSlot[] RightSlots = { EquipSlot.Back, EquipSlot.Undershirt, EquipSlot.Belt, EquipSlot.WaistBag, EquipSlot.Underpants, EquipSlot.Thighs, EquipSlot.Knees, EquipSlot.Shins, EquipSlot.Feet, EquipSlot.OffHand };
        const float SlotSize = 56f, SlotStep = 62f, RowH = 34f;

        public PlayerInventory inv;
        public Item Dragging => _ui != null ? _ui.Dragging : null;
        ItemUI _ui;
        readonly List<(Item item, Image fill)> _fills = new List<(Item, Image)>();

        RectTransform _canvasRT, _root;

        class SlotUI { public Image bg, icon, fill; public Text label; public ItemView view; }
        readonly Dictionary<EquipSlot, SlotUI> _slots = new Dictionary<EquipSlot, SlotUI>();
        readonly RawImage[] _figure = new RawImage[BodyStatus.PartCount];
        readonly HashSet<BodyPart> _hover = new HashSet<BodyPart>();
        RectTransform _topList, _bottomList;

        RectTransform _mineList, _mineTabs;
        Text _weightText, _statsText, _debuffText;
        Image _weightFill;
        int _tab;

        RectTransform _nearList;
        readonly List<WorldItem> _nearShown = new List<WorldItem>();
        string _sort = "name";
        bool _sortDesc;
        bool _dirty = true;
        float _nearT;

        // ================================================================== build
        public void Build(RectTransform canvas, PlayerInventory inventory, ItemUI ui)
        {
            _canvasRT = canvas;
            inv = inventory;
            _ui = ui;
            if (inv != null) inv.Changed += () => _dirty = true;

            _root = (RectTransform)transform;
            var bg = gameObject.AddComponent<Image>();
            bg.sprite = UIKit.White;
            bg.color = UIKit.Kraft;
            var ol = gameObject.AddComponent<Outline>();
            ol.effectColor = UIKit.KraftDark;
            ol.effectDistance = new Vector2(3f, -3f);
            var grain = UIKit.Box("Grain", transform, Color.white, false);
            grain.sprite = UIKit.Grain; grain.type = Image.Type.Tiled;
            UIKit.Stretch(grain.rectTransform);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = new Vector2(1500f, 720f);
            _root.anchoredPosition = new Vector2(50f, 10f);

            var close = UIKit.MakeButton("Close", transform, "×", 28, () => gameObject.SetActive(false));
            UIKit.Place((RectTransform)close.transform, new Vector2(1500f - 44f, -8f), new Vector2(36f, 36f));

            BuildBody(Column("身体", 14f, 500f));
            BuildMine(Column("随身物品", 528f, 480f));
            BuildNearby(Column("附近", 1022f, 464f));


        }

        RectTransform Column(string title, float x, float w)
        {
            var p = UIKit.Panel("Col_" + title, transform, UIKit.Paper);
            UIKit.Place(p.rectTransform, new Vector2(x, -36f), new Vector2(w, 670f));
            UIKit.TapeTitle(p.transform, title, new Vector2(w * 0.5f - 80f, 20f), 160f);
            return p.rectTransform;
        }

        void BuildBody(RectTransform col)
        {
            for (int i = 0; i < LeftSlots.Length; i++) MakeSlot(col, LeftSlots[i], new Vector2(10f, -26f - i * SlotStep));
            for (int i = 0; i < RightSlots.Length; i++) MakeSlot(col, RightSlots[i], new Vector2(500f - 10f - SlotSize, -26f - i * SlotStep));

            // 人形图
            var fig = UIKit.NewRect("Figure", col);
            UIKit.Place(fig, new Vector2(76f + (348f - 128f) * 0.5f, -30f), new Vector2(128f, 256f));
            foreach (var s in BodyFigureUI.Shapes())
            {
                var fill = UIKit.NewRect(s.part + "_Fill", fig).gameObject.AddComponent<RawImage>();
                fill.texture = BodyFigureUI.MakeTex(s.inside, false);
                fill.raycastTarget = false;
                UIKit.Stretch(fill.rectTransform);
                var edge = UIKit.NewRect(s.part + "_Edge", fig).gameObject.AddComponent<RawImage>();
                edge.texture = BodyFigureUI.MakeTex(s.inside, true);
                edge.color = UIKit.Ink;
                edge.raycastTarget = false;
                UIKit.Stretch(edge.rectTransform);
                _figure[(int)s.part] = fill;
            }

            var tl = UIKit.Label("TopLabel", col, "上衣（从里到外，可以无限叠穿）", 16, UIKit.Ink, TextAnchor.MiddleLeft, true);
            UIKit.Place(tl.rectTransform, new Vector2(80f, -292f), new Vector2(340f, 24f));
            _topList = LayerList(col, WearLayer.Top, -318f);
            var bl = UIKit.Label("BottomLabel", col, "下装（从里到外，可以无限叠穿）", 16, UIKit.Ink, TextAnchor.MiddleLeft, true);
            UIKit.Place(bl.rectTransform, new Vector2(80f, -476f), new Vector2(340f, 24f));
            _bottomList = LayerList(col, WearLayer.Bottom, -502f);
        }

        RectTransform LayerList(RectTransform col, WearLayer layer, float y)
        {
            var content = UIKit.ScrollList("Layers_" + layer, col, out var scroll);
            UIKit.Place((RectTransform)scroll.transform, new Vector2(80f, y), new Vector2(340f, 150f));
            var dz = scroll.gameObject.AddComponent<DropZone>();
            dz.owner = _ui;
            dz.onDrop = it => inv.RequestInsertLayer(it, layer, (layer == WearLayer.Top ? inv.topLayers : inv.bottomLayers).Count);
            return content;
        }

        void MakeSlot(RectTransform col, EquipSlot s, Vector2 pos)
        {
            var bg = UIKit.Box("Slot_" + s, col, UIKit.PaperDim);
            UIKit.Place(bg.rectTransform, pos, new Vector2(SlotSize, SlotSize));
            var ol = bg.gameObject.AddComponent<Outline>();
            ol.effectColor = UIKit.KraftDark; ol.effectDistance = new Vector2(1f, -1f);
            var label = UIKit.Label("Label", bg.transform, ItemDB.SlotName(s), 12, UIKit.InkFaint, TextAnchor.UpperCenter);
            UIKit.Stretch(label.rectTransform, 0f, 1f, 0f, 0f);
            var sfill = ItemUI.AddFill(bg.transform);
            var icon = UIKit.Icon("Icon", bg.transform, null);
            UIKit.Stretch(icon.rectTransform, 8f, 14f, 8f, 2f);
            var view = bg.gameObject.AddComponent<ItemView>();
            view.owner = _ui;
            var parts = ItemDB.SlotParts(s);
            view.onHover = on => SetHover(on ? parts : null);
            var dz = bg.gameObject.AddComponent<DropZone>();
            dz.owner = _ui;
            dz.onDrop = it =>
            {
                if (PlayerInventory.IsHand(s) && it.def.handheld) inv.RequestEquipHand(it, s);
                else if (it.def.slots != null && it.def.slots.Contains(s)) inv.RequestEquip(it);
                else PrototypeHUD.Toast(it.def.name + " 不能装备在" + ItemDB.SlotName(s));
            };
            _slots[s] = new SlotUI { bg = bg, icon = icon, fill = sfill, label = label, view = view };
        }

        void BuildMine(RectTransform col)
        {
            _mineTabs = UIKit.NewRect("Tabs", col);
            UIKit.Place(_mineTabs, new Vector2(10f, -14f), new Vector2(460f, 32f));
            Header(col, -52f);
            var content = UIKit.ScrollList("MineList", col, out var scroll);
            UIKit.Place((RectTransform)scroll.transform, new Vector2(10f, -84f), new Vector2(460f, 440f));
            var dz = scroll.gameObject.AddComponent<DropZone>();
            dz.owner = _ui;
            dz.onDrop = it =>
            {
                var c = TabContainer();
                if (c != null) inv.RequestPutInto(it, c);
                else inv.RequestToCarried(it);
            };
            _mineList = content;

            _weightText = UIKit.Label("Weight", col, "", 18, UIKit.Ink, TextAnchor.MiddleLeft, true);
            UIKit.Place(_weightText.rectTransform, new Vector2(12f, -530f), new Vector2(456f, 26f));
            var barBg = UIKit.Box("WeightBar", col, new Color(0f, 0f, 0f, 0.15f), false);
            UIKit.Place(barBg.rectTransform, new Vector2(12f, -558f), new Vector2(456f, 12f));
            _weightFill = UIKit.Box("Fill", barBg.transform, new Color(0.35f, 0.5f, 0.3f), false);
            _weightFill.rectTransform.anchorMin = Vector2.zero; _weightFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _weightFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _weightFill.rectTransform.offsetMin = _weightFill.rectTransform.offsetMax = Vector2.zero;
            _statsText = UIKit.Label("Stats", col, "", 15, UIKit.Ink);
            UIKit.Place(_statsText.rectTransform, new Vector2(12f, -576f), new Vector2(456f, 22f));
            _debuffText = UIKit.Label("Debuffs", col, "", 15, UIKit.Danger, TextAnchor.UpperLeft);
            UIKit.Place(_debuffText.rectTransform, new Vector2(12f, -600f), new Vector2(456f, 66f));
        }

        void BuildNearby(RectTransform col)
        {
            var tab = UIKit.MakeButton("TabGround", col, "地面", 17, null, UIKit.Tape);
            UIKit.Place((RectTransform)tab.transform, new Vector2(10f, -14f), new Vector2(90f, 32f));
            Header(col, -52f);
            var content = UIKit.ScrollList("NearList", col, out var scroll);
            UIKit.Place((RectTransform)scroll.transform, new Vector2(10f, -84f), new Vector2(444f, 500f));
            var dz = scroll.gameObject.AddComponent<DropZone>();
            dz.owner = _ui;
            dz.onDrop = it => { if (WorldItem.Find(it) == null) inv.RequestDrop(it); };
            _nearList = content;
            var hint = UIKit.Label("Hint", col, "拖到这里 = 丢在地上\n双击 = 捡起　　E 键 = 捡起脚边的东西", 15, UIKit.InkFaint, TextAnchor.UpperLeft);
            UIKit.Place(hint.rectTransform, new Vector2(12f, -594f), new Vector2(440f, 60f));
        }

        void Header(RectTransform col, float y)
        {
            void H(string text, string key, float x, float w)
            {
                var b = UIKit.MakeButton("H_" + key, col, text + (_sort == key ? (_sortDesc ? " ▼" : " ▲") : ""), 15, () =>
                {
                    if (_sort == key) _sortDesc = !_sortDesc; else { _sort = key; _sortDesc = key == "weight"; }
                    _dirty = true;
                }, new Color(0f, 0f, 0f, 0.06f));
                UIKit.Place((RectTransform)b.transform, new Vector2(x, y), new Vector2(w, 26f));
            }
            H("名称", "name", 10f, 268f);
            H("类别", "cat", 282f, 86f);
            H("重量", "weight", 372f, 82f);
        }

        // ================================================================== runtime
        void OnEnable() { _dirty = true; }

        void OnDisable()
        {
            if (_ui != null) { _ui.HideTooltip(); _ui.CloseMenu(); }
        }

        void Update()
        {
            if (inv == null) return;
            foreach (var f in _fills) ItemUI.UpdateFill(f.fill, f.item);
            foreach (var kv in _slots) ItemUI.UpdateFill(kv.Value.fill, kv.Value.view.item);

            _nearT -= Time.unscaledDeltaTime;
            if (_nearT <= 0f)
            {
                _nearT = 0.3f;
                var near = inv.Nearby();
                if (!near.SequenceEqual(_nearShown)) _dirty = true;
            }
            if (_dirty && Dragging == null) { _dirty = false; Refresh(); }
        }

        Item TabContainer() => _tab == 1 ? inv.Bag : _tab == 2 ? inv.WaistBag : null;

        void Refresh()
        {
            _ui?.HideTooltip();
            _fills.Clear();
            RefreshBody();
            RefreshMine();
            RefreshNear();
            RefreshFigure();
        }

        void RefreshBody()
        {
            foreach (var kv in _slots)
            {
                var it = inv.GetSlot(kv.Key);
                var ui = kv.Value;
                ui.view.item = it;
                ui.icon.sprite = it != null ? ItemIcons.Get(it.def) : null;
                ui.icon.enabled = it != null;
                bool primary = it != null && it.def.slots != null && it.def.slots.Length > 0 && it.def.slots[0] == kv.Key;
                ui.icon.color = it == null ? Color.white : primary ? (it.condition <= 0f ? new Color(1f, 1f, 1f, 0.5f) : Color.white) : new Color(1f, 1f, 1f, 0.3f);
                ui.label.text = it == null ? ItemDB.SlotName(kv.Key) : primary ? ItemDB.SlotName(kv.Key) : "已占用";
                ui.bg.color = it == null ? UIKit.PaperDim : primary ? UIKit.Paper : new Color(0.7f, 0.66f, 0.56f);
            }
            FillLayers(_topList, inv.topLayers, WearLayer.Top);
            FillLayers(_bottomList, inv.bottomLayers, WearLayer.Bottom);
        }

        void FillLayers(RectTransform list, List<Item> layers, WearLayer layer)
        {
            UIKit.Clear(list);
            if (layers.Count == 0)
            {
                var empty = UIKit.Label("Empty", list, "（没穿。把衣服拖到这里）", 14, UIKit.InkFaint, TextAnchor.MiddleCenter);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
                return;
            }
            for (int i = 0; i < layers.Count; i++)
            {
                var it = layers[i];
                var row = UIKit.Box("Layer_" + i, list, i % 2 == 0 ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.15f));
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
                var v = row.gameObject.AddComponent<ItemView>();
                v.owner = _ui; v.item = it;
                var covers = it.def.covers;
                v.onHover = on => SetHover(on ? covers : null);
                var icon = UIKit.Icon("Icon", row.transform, ItemIcons.Get(it.def));
                UIKit.Place(icon.rectTransform, new Vector2(4f, -2f), new Vector2(26f, 26f));
                string cond = it.condition < 0.999f ? $"  {it.condition * 100f:0}%" : "";
                string where = i == 0 ? "（最里）" : i == layers.Count - 1 ? "（最外）" : "";
                var name = UIKit.Label("Name", row.transform, $"{i + 1}. {it.def.name}{cond} {where}", 15, it.condition <= 0f ? UIKit.Danger : UIKit.Ink);
                UIKit.Place(name.rectTransform, new Vector2(34f, 0f), new Vector2(300f, 30f));
                // 拖到某一层上 = 穿到这一层的位置（原来这层往外挪）
                int index = i;
                var rdz = row.gameObject.AddComponent<DropZone>();
                rdz.owner = _ui;
                rdz.onDrop = d => inv.RequestInsertLayer(d, layer, index);
            }
        }

        void RefreshMine()
        {
            if (_tab == 1 && inv.Bag == null) _tab = 0;
            if (_tab == 2 && inv.WaistBag == null) _tab = 0;
            UIKit.Clear(_mineTabs);
            float x = 0f;
            void Tab(string text, int id)
            {
                var b = UIKit.MakeButton("Tab" + id, _mineTabs, text, 16, () => { _tab = id; _dirty = true; }, _tab == id ? UIKit.Tape : UIKit.PaperDim);
                UIKit.Place((RectTransform)b.transform, new Vector2(x, 0f), new Vector2(118f, 32f));
                x += 124f;
            }
            Tab("身上", 0);
            if (inv.Bag != null) Tab($"{inv.Bag.def.name} {inv.Bag.ContentsWeight:0.#}/{inv.Bag.def.capacity:0}", 1);
            if (inv.WaistBag != null) Tab($"腰包 {inv.WaistBag.ContentsWeight:0.#}/{inv.WaistBag.def.capacity:0}", 2);

            var c = TabContainer();
            FillRows(_mineList, c != null ? c.contents : inv.carried, c != null ? "（空的。把东西拖进来）" : "（身上没有东西）");

            float limit = inv.CarryLimit, w = inv.TotalWeight;
            _weightText.text = $"负重  {w:0.0} / {limit:0.0} 公斤";
            _weightText.color = w > limit ? UIKit.Danger : UIKit.Ink;
            _weightFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(w / limit), 1f);
            _weightFill.color = w > limit * 1.5f ? UIKit.Danger : w > limit ? new Color(0.8f, 0.5f, 0.15f) : new Color(0.35f, 0.5f, 0.3f);
            _statsText.text = $"保暖 {inv.Warmth:0.0}　　上身臃肿 {inv.TopBulk:0.0}　　下身臃肿 {inv.BottomBulk:0.0}";
            _debuffText.text = string.Join("\n", inv.Debuffs);
        }

        void RefreshNear()
        {
            var near = inv.Nearby();
            _nearShown.Clear();
            _nearShown.AddRange(near);
            FillRows(_nearList, near.Select(n => n.item).ToList(), "（附近没有东西）");
        }

        void FillRows(RectTransform list, List<Item> items, string emptyText)
        {
            UIKit.Clear(list);
            if (items.Count == 0)
            {
                var e = UIKit.Label("Empty", list, emptyText, 15, UIKit.InkFaint, TextAnchor.MiddleCenter);
                e.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
                return;
            }
            IEnumerable<Item> sorted = _sort switch
            {
                "cat" => items.OrderBy(i => i.def.category).ThenBy(i => i.def.name),
                "weight" => items.OrderBy(i => i.Weight),
                _ => items.OrderBy(i => i.def.name),
            };
            if (_sortDesc) sorted = sorted.Reverse();
            int n = 0;
            foreach (var it in sorted)
            {
                var row = UIKit.Box("Row", list, n++ % 2 == 0 ? new Color(1f, 1f, 1f, 0.38f) : new Color(1f, 1f, 1f, 0.16f));
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
                var v = row.gameObject.AddComponent<ItemView>();
                v.owner = _ui; v.item = it;
                _fills.Add((it, ItemUI.AddFill(row.transform)));
                var icon = UIKit.Icon("Icon", row.transform, ItemIcons.Get(it.def));
                UIKit.Place(icon.rectTransform, new Vector2(6f, -3f), new Vector2(28f, 28f));
                string extra = it.def.IsBag ? $"  ({it.ContentsWeight:0.#}/{it.def.capacity:0})" : it.def.weapon == WeaponKind.Pistol ? $"  [{it.ammo}/12]" : it.condition < 0.999f ? $"  {it.condition * 100f:0}%" : "";
                var name = UIKit.Label("Name", row.transform, it.DisplayName + extra, 16, UIKit.Ink);
                UIKit.Place(name.rectTransform, new Vector2(40f, 0f), new Vector2(232f, RowH));
                var cat = UIKit.Label("Cat", row.transform, ItemDB.CategoryName(it.def.category), 15, UIKit.InkFaint);
                UIKit.Place(cat.rectTransform, new Vector2(276f, 0f), new Vector2(84f, RowH));
                var wt = UIKit.Label("W", row.transform, $"{it.Weight:0.0#}", 15, UIKit.Ink, TextAnchor.MiddleRight);
                UIKit.Place(wt.rectTransform, new Vector2(362f, 0f), new Vector2(70f, RowH));
            }
        }

        void SetHover(BodyPart[] parts)
        {
            _hover.Clear();
            if (parts != null) foreach (var p in parts) _hover.Add(p);
            RefreshFigure();
        }

        void RefreshFigure()
        {
            if (inv == null) return;
            var worn = inv.Worn();
            for (int i = 0; i < _figure.Length; i++)
            {
                var img = _figure[i];
                if (img == null) continue;
                var p = (BodyPart)i;
                int cover = 0;
                foreach (var it in worn) if (it.def.covers != null && it.def.covers.Contains(p)) cover++;
                Color c = Color.Lerp(new Color(0.98f, 0.96f, 0.9f), new Color(0.62f, 0.48f, 0.3f), Mathf.Clamp01(cover / 4f));
                if (p == BodyPart.Lungs) c = new Color(0.98f, 0.96f, 0.9f, 0f);
                if (_hover.Contains(p)) c = new Color(0.98f, 0.7f, 0.2f);
                img.color = c;
            }
        }
    }
}
