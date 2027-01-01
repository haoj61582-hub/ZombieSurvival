using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 游戏界面：屏幕左侧竖排的功能按钮。
    /// - 背包：打开 / 关闭物品栏（Tab）
    /// - 爱心：显示 / 隐藏身体状态（H），打开后一直显示，再点一次才关闭
    /// - 合成、地图、技能：以后的功能，先放灰色占位
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }
        /// <summary>身体状态是否显示（由 PrototypeHUD 读取）。</summary>
        public static bool HealthVisible { get; private set; }

        InventoryWindow _inventory;
        Image _bagBtn, _heartBtn;
        RectTransform _canvasRT;
        Text _tip;

        public bool InventoryOpen => _inventory != null && _inventory.gameObject.activeSelf;

        void Awake() { Instance = this; HealthVisible = false; }

        void Start()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("GameUI", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRT = (RectTransform)canvasGo.transform;

            // ---- 左侧按钮栏
            var bar = UIKit.NewRect("Sidebar", _canvasRT);
            bar.anchorMin = bar.anchorMax = new Vector2(0f, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.anchoredPosition = new Vector2(12f, 0f);
            bar.sizeDelta = new Vector2(76f, 5 * 84f);
            var brown = new Color(0.45f, 0.34f, 0.22f);
            _bagBtn = SideButton(bar, 0, "bag", new Color(0.4f, 0.5f, 0.32f), "物品栏（Tab）", ToggleInventory, true);
            _heartBtn = SideButton(bar, 1, "heart", new Color(0.8f, 0.2f, 0.2f), "身体状态（H）", ToggleHealth, true);
            SideButton(bar, 2, "hammer", brown, "合成（还没做）", () => Gameplay.PrototypeHUD.Toast("合成：以后再做"), false);
            SideButton(bar, 3, "map", brown, "地图（还没做）", () => Gameplay.PrototypeHUD.Toast("地图：以后再做"), false);
            SideButton(bar, 4, "star", brown, "技能（还没做）", () => Gameplay.PrototypeHUD.Toast("技能：以后再做"), false);

            _tip = UIKit.Label("SideTip", _canvasRT, "", 18, Color.white, TextAnchor.MiddleLeft, true);
            _tip.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            _tip.rectTransform.anchorMin = _tip.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _tip.rectTransform.pivot = new Vector2(0f, 0.5f);
            _tip.rectTransform.sizeDelta = new Vector2(260f, 30f);

            // ---- 物品栏窗口 + 快捷栏（共用拖拽 / 菜单 / 详情）
            var invRef = PlayerInventory.Instance != null ? PlayerInventory.Instance : FindFirstObjectByType<PlayerInventory>();
            var ui = canvasGo.AddComponent<ItemUI>();
            var hotRT = UIKit.NewRect("Hotbar", _canvasRT);
            hotRT.gameObject.AddComponent<Hotbar>().Build(_canvasRT, ui);
            var winRT = UIKit.NewRect("Inventory", _canvasRT);
            _inventory = winRT.gameObject.AddComponent<InventoryWindow>();
            _inventory.Build(_canvasRT, invRef, ui);
            ui.Init(_canvasRT, invRef);   // 最后创建：拖拽图标、详情、菜单在最上层
            _inventory.gameObject.SetActive(false);
            BuildProgressBar();
            RefreshButtons();
        }

        RectTransform _bar;
        Image _barFill;
        Text _barLabel;

        /// <summary>头顶的进度条：穿脱衣服、捡东西等所有需要时间的动作。</summary>
        void BuildProgressBar()
        {
            var bg = UIKit.Box("ActionBar", _canvasRT, new Color(0.12f, 0.09f, 0.06f, 0.85f), false);
            _bar = bg.rectTransform;
            _bar.anchorMin = _bar.anchorMax = new Vector2(0.5f, 0.5f);
            _bar.pivot = new Vector2(0.5f, 0f);
            _bar.sizeDelta = new Vector2(150f, 14f);
            var ol = bg.gameObject.AddComponent<Outline>();
            ol.effectColor = UIKit.Paper; ol.effectDistance = new Vector2(1f, -1f);
            _barFill = UIKit.Box("Fill", _bar, new Color(0.95f, 0.78f, 0.3f), false);
            var frt = _barFill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = new Vector2(2f, 2f); frt.offsetMax = new Vector2(0f, -2f);
            _barLabel = UIKit.Label("Label", _bar, "", 17, Color.white, TextAnchor.LowerCenter, true);
            _barLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            var lrt = _barLabel.rectTransform;
            lrt.anchorMin = new Vector2(0.5f, 1f); lrt.anchorMax = new Vector2(0.5f, 1f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.anchoredPosition = new Vector2(0f, 2f);
            lrt.sizeDelta = new Vector2(320f, 24f);
            _bar.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var inv = PlayerInventory.Instance;
            var cam = Camera.main;
            bool show = inv != null && inv.Busy && cam != null;
            if (_bar == null) return;
            if (_bar.gameObject.activeSelf != show) _bar.gameObject.SetActive(show);
            if (!show) return;
            var p = inv.transform.position;
            var world = new Vector3(p.x, p.y, Gameplay.IsoView.LevelZ(inv.Level) - 1.85f);
            var screen = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRT, screen, null, out var lp);
            _bar.anchoredPosition = lp;
            _barFill.rectTransform.anchorMax = new Vector2(inv.Progress01, 1f);
            _barLabel.text = inv.CurrentLabel + (inv.QueuedCount > 0 ? $"（还有 {inv.QueuedCount} 件）" : "");
            _bar.SetAsLastSibling();
        }

        Image SideButton(RectTransform bar, int index, string icon, Color iconColor, string tip, System.Action onClick, bool enabled)
        {
            var b = UIKit.MakeButton("Btn_" + icon, bar, null, 14, onClick, UIKit.Paper);
            var rt = (RectTransform)b.transform;
            UIKit.Place(rt, new Vector2(0f, -index * 84f), new Vector2(72f, 72f));
            rt.localRotation = Quaternion.Euler(0f, 0f, index % 2 == 0 ? -2f : 2f);   // 像随手贴上去的纸片
            var grain = UIKit.Box("Grain", rt, Color.white, false);
            grain.sprite = UIKit.Grain; grain.type = Image.Type.Tiled;
            UIKit.Stretch(grain.rectTransform);
            var img = UIKit.Icon("Icon", rt, ItemIcons.UI(icon, iconColor));
            UIKit.Stretch(img.rectTransform, 12f, 12f, 12f, 12f);
            if (!enabled)
            {
                img.color = new Color(1f, 1f, 1f, 0.35f);
                b.GetComponent<Image>().color = UIKit.PaperDim * new Color(1f, 1f, 1f, 0.8f);
            }
            var trig = b.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            float y = bar.sizeDelta.y * 0.5f - index * 84f - 36f;
            enter.callback.AddListener(_ => { _tip.text = tip; _tip.rectTransform.anchoredPosition = new Vector2(96f, y); });
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => _tip.text = "");
            trig.triggers.Add(enter);
            trig.triggers.Add(exit);
            return b.GetComponent<Image>();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab)) ToggleInventory();
            if (Input.GetKeyDown(KeyCode.H)) ToggleHealth();
        }

        /// <summary>按 Esc 时先关闭物品栏；返回 true 表示这次 Esc 已被处理。</summary>
        public bool ConsumeEscape()
        {
            if (ItemUI.Instance != null && ItemUI.Instance.MenuOpen) { ItemUI.Instance.CloseMenu(); return true; }
            if (!InventoryOpen) return false;
            _inventory.gameObject.SetActive(false);
            RefreshButtons();
            return true;
        }

        public void ToggleInventory()
        {
            if (_inventory == null) return;
            _inventory.gameObject.SetActive(!_inventory.gameObject.activeSelf);
            RefreshButtons();
        }

        public void ToggleHealth()
        {
            HealthVisible = !HealthVisible;
            RefreshButtons();
        }

        void RefreshButtons()
        {
            if (_bagBtn != null) _bagBtn.color = InventoryOpen ? UIKit.Tape : UIKit.Paper;
            if (_heartBtn != null) _heartBtn.color = HealthVisible ? UIKit.Tape : UIKit.Paper;
        }
    }
}
