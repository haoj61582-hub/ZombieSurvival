using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZombieSurvival.Gameplay
{
    /// <summary>原型 HUD：左上角显示操作说明和当前移动状态。Esc 返回主界面。</summary>
    public class PrototypeHUD : MonoBehaviour
    {
        public PlayerController player;
        Text _text;
        Text _toast;
        BodyFigureUI _figure;
        static string _toastMsg;
        static float _toastTime;

        /// <summary>在屏幕下方显示一条消息，几秒后消失。</summary>
        public static void Toast(string msg)
        {
            _toastMsg = msg;
            _toastTime = Time.time;
        }

        void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var go = new GameObject("Info", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            _text = go.AddComponent<Text>();
            _text.font = font;
            _text.fontSize = 28;
            _text.color = Color.white;
            _text.alignment = TextAnchor.UpperLeft;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.8f);
            sh.effectDistance = new Vector2(2, -2);
            var rt = _text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(190f, -20f);
            rt.sizeDelta = new Vector2(1500f, 300f);

            _figure = new BodyFigureUI(canvasGo.transform, font, new Vector2(100f, -130f));
            _figure.SetVisible(false);
            if (FindFirstObjectByType<ZombieSurvival.UI.GameUI>() == null) new GameObject("GameUIRoot").AddComponent<ZombieSurvival.UI.GameUI>();

            var tgo = new GameObject("Toast", typeof(RectTransform));
            tgo.transform.SetParent(canvasGo.transform, false);
            _toast = tgo.AddComponent<Text>();
            _toast.font = font;
            _toast.fontSize = 40;
            _toast.color = new Color(1f, 0.92f, 0.7f);
            _toast.alignment = TextAnchor.MiddleCenter;
            _toast.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tsh = tgo.AddComponent<Outline>();
            tsh.effectColor = new Color(0, 0, 0, 0.85f);
            tsh.effectDistance = new Vector2(2, -2);
            var trt = _toast.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.18f);
            trt.sizeDelta = new Vector2(1200f, 80f);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                var ui = ZombieSurvival.UI.GameUI.Instance;
                if (ui != null && ui.ConsumeEscape()) { }
                else if (Application.CanStreamedLevelBeLoaded("MainMenu")) SceneManager.LoadScene("MainMenu");
            }
            if (Input.GetKeyDown(KeyCode.V)) Zombie.ShowVision = !Zombie.ShowVision;
            if (Input.GetKeyDown(KeyCode.T)) { GameClock.Advance(3.0); Toast("时间快进 3 小时：" + GameClock.Text); }
            if ((Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.N)) && player != null && player.rig != null && player.rig.appearance != null)
            {
                // 测试用：B 切换身材（壮汉 → 普通 → 骨瘦如柴），N 切换胖瘦
                var a = player.rig.appearance;
                float build = a.build, fat = a.fat;
                if (Input.GetKeyDown(KeyCode.B)) build = build > 0.75f ? 0.5f : build > 0.25f ? 0f : 1f;
                else fat = fat > 0.1f ? 0f : 0.8f;
                player.rig.SetBody(build, fat);
                Toast($"身材：{(build > 0.75f ? "壮汉" : build > 0.25f ? "普通" : "骨瘦如柴")}{(fat > 0.1f ? " + 大肚腩" : "")}");
            }
            if (Input.GetKeyDown(KeyCode.F3))
            {
                ZombieSurvival.World.NoiseSystem.SoundView = !ZombieSurvival.World.NoiseSystem.SoundView;
                Toast(ZombieSurvival.World.NoiseSystem.SoundView ? "声音视图：开" : "声音视图：关");
            }
            if (_text == null || player == null) return;
            string mode = player.Mode switch
            {
                PlayerController.MoveMode.Run => "跑步",
                PlayerController.MoveMode.Walk => "行走",
                PlayerController.MoveMode.Sneak => "潜行",
                _ => player.IsSneaking ? "蹲下" : "站立"
            };
            var block = ZombieSurvival.World.TestBlock.Instance;
            string where = "室外";
            if (block != null && block.CurrentBuilding != null) where = block.CurrentBuilding.name + "  " + (block.CurrentLevel + 1) + " 楼";
            var hp = player.GetComponent<Health>();
            int chasing = 0;
            foreach (var z in Zombie.All) if (z.CurrentState == Zombie.State.Chase || z.CurrentState == Zombie.State.Attack) chasing++;
            var combat = player.GetComponent<PlayerCombat>();
            string weapon = combat == null ? "" : combat.weapon == WeaponType.Fists ? "空手" : combat.weapon == WeaponType.Melee ? combat.HeldItem.def.name : $"手枪 {combat.mag}/{combat.reserve}{(combat.Reloading ? "（换弹中）" : "")}";
            string combatMode = combat != null && combat.InCombat ? "  【战斗模式】" : "";
            var inv = player.GetComponent<ZombieSurvival.Items.PlayerInventory>();
            var near = inv != null ? inv.NearestPickup() : null;
            string pick = near != null ? $"    【E：捡起 {near.item.DisplayName}】" : "";
            _text.text = "WASD：移动   Shift：跑步   Ctrl/C：潜行   按住右键：战斗模式（左键攻击）   R：换弹   E：捡起   4/5：抽出腰带上的东西   Tab：物品栏   H：身体状态\n" +
                         "F：破坏面前的墙   V：丧尸视野   F3：声音视图   F4：像素化   Z：在鼠标处放丧尸   B/N：身材/胖瘦  T：快进3小时（测试）   Esc：关闭物品栏 / 主界面\n" +
                         $"{GameClock.Text}    状态：{mode}{combatMode}    武器：{weapon}    位置：{where}    丧尸：{Zombie.All.Count}（正在追你：{chasing}）{pick}";
            _figure?.SetVisible(ZombieSurvival.UI.GameUI.HealthVisible);
            _figure?.Refresh(player.GetComponent<BodyStatus>(), hp);
            if (_toast != null)
            {
                float age = Time.time - _toastTime;
                _toast.text = _toastMsg ?? "";
                var tc = _toast.color; tc.a = string.IsNullOrEmpty(_toastMsg) ? 0f : Mathf.Clamp01(3f - age); _toast.color = tc;
            }
        }
    }
}
