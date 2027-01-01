using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 主界面：运行时自动搭建 UI（背景 + 标题 + 按钮），背景由 MenuBackgroundRenderer 每帧绘制。
    /// 场景里只需要一个挂了这个组件的空物体和一个相机。
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("背景循环")]
        public float holdTime = 6f;
        public float transitionTime = 4f;

        [Header("文字")]
        public string title = "末日生存";
        public string subtitle = "Z O M B I E   S U R V I V A L";
        public string gameSceneName = "Game";

        MenuBackgroundRenderer _bg;
        float _time;
        Font _font;

        void Start()
        {
            _bg = new MenuBackgroundRenderer { HoldTime = holdTime, TransitionTime = transitionTime };
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 32);
            BuildUI();
        }

        void Update()
        {
            _time += Time.deltaTime;
            _bg.Render(_time);
        }

        void BuildUI()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("MainMenuCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // background (fills screen, keeps 16:9, pixels stay crisp)
            var bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var img = bgGo.AddComponent<RawImage>();
            img.texture = _bg.Texture;
            img.raycastTarget = false;
            var fit = bgGo.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = MenuBackgroundRenderer.W / (float)MenuBackgroundRenderer.H;

            // left dark gradient so text is readable
            var shade = new GameObject("Shade", typeof(RectTransform));
            shade.transform.SetParent(canvasGo.transform, false);
            var shadeImg = shade.AddComponent<Image>();
            shadeImg.color = new Color(0f, 0f, 0f, 0.35f);
            shadeImg.raycastTarget = false;
            Anchor(shade.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.36f, 1f), Vector2.zero, Vector2.zero);

            var t = MakeText(canvasGo.transform, "Title", title, 128, new Color(0.93f, 0.86f, 0.74f), TextAnchor.MiddleLeft);
            Anchor(t.rectTransform, new Vector2(0.06f, 0.70f), new Vector2(0.6f, 0.86f), Vector2.zero, Vector2.zero);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.45f, 0.05f, 0.05f, 0.9f);
            sh.effectDistance = new Vector2(6f, -6f);

            var st = MakeText(canvasGo.transform, "Subtitle", subtitle, 30, new Color(0.85f, 0.8f, 0.7f, 0.85f), TextAnchor.MiddleLeft);
            Anchor(st.rectTransform, new Vector2(0.065f, 0.64f), new Vector2(0.6f, 0.70f), Vector2.zero, Vector2.zero);

            string[] labels = { "开始游戏", "继续游戏", "设    置", "退出游戏" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var b = MakeButton(canvasGo.transform, labels[i], () => OnButton(index));
                var rt = b.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.06f, 0.52f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(420f, 76f);
                rt.anchoredPosition = new Vector2(0f, -i * 96f);
            }

            var ver = MakeText(canvasGo.transform, "Version", $"v{Application.version} 原型", 22, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerRight);
            Anchor(ver.rectTransform, new Vector2(0.7f, 0.01f), new Vector2(0.99f, 0.06f), Vector2.zero, Vector2.zero);
        }

        void OnButton(int i)
        {
            switch (i)
            {
                case 0:
                    if (Application.CanStreamedLevelBeLoaded(gameSceneName)) SceneManager.LoadScene(gameSceneName);
                    else if (Application.CanStreamedLevelBeLoaded("Prototype")) SceneManager.LoadScene("Prototype");
                    else Debug.Log("[MainMenu] 开始游戏（游戏场景 \"" + gameSceneName + "\" 还没有创建）");
                    break;
                case 1: Debug.Log("[MainMenu] 继续游戏（存档系统待实现）"); break;
                case 2: Debug.Log("[MainMenu] 设置（待实现）"); break;
                case 3:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        GameObject MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.white;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.86f, 0.74f, 0.52f, 0.85f);
            outline.effectDistance = new Vector2(3f, -3f);
            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = new Color(0.05f, 0.05f, 0.07f, 0.65f);
            cb.highlightedColor = new Color(0.45f, 0.08f, 0.06f, 0.85f);
            cb.pressedColor = new Color(0.65f, 0.12f, 0.08f, 0.95f);
            cb.selectedColor = cb.normalColor;
            cb.fadeDuration = 0.05f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            var txt = MakeText(go.transform, "Label", label, 40, new Color(0.95f, 0.9f, 0.8f), TextAnchor.MiddleCenter);
            Anchor(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return go;
        }

        static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
    }
}
