using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// 界面工具和"末日手账"风格：牛皮纸底、旧纸面板、胶带标题、手写体（楷体）。
    /// 所有界面都用代码生成，参考分辨率 1920×1080。
    /// </summary>
    public static class UIKit
    {
        public static readonly Color Kraft = new Color(0.72f, 0.60f, 0.42f, 0.97f);
        public static readonly Color KraftDark = new Color(0.33f, 0.24f, 0.15f, 1f);
        public static readonly Color Paper = new Color(0.90f, 0.85f, 0.72f, 1f);
        public static readonly Color PaperDim = new Color(0.82f, 0.76f, 0.62f, 1f);
        public static readonly Color Ink = new Color(0.20f, 0.14f, 0.09f, 1f);
        public static readonly Color InkFaint = new Color(0.20f, 0.14f, 0.09f, 0.45f);
        public static readonly Color Tape = new Color(0.95f, 0.90f, 0.70f, 0.88f);
        public static readonly Color Highlight = new Color(0.98f, 0.78f, 0.30f, 0.55f);
        public static readonly Color Danger = new Color(0.65f, 0.12f, 0.08f, 1f);

        static Font _body, _hand;
        static Sprite _white, _grain;

        public static Font Body => _body != null ? _body : (_body = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Arial" }, 18));
        public static Font Hand => _hand != null ? _hand : (_hand = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "Kaiti SC", "Microsoft YaHei" }, 22));

        public static Sprite White
        {
            get
            {
                if (_white != null) return _white;
                var t = new Texture2D(4, 4) { filterMode = FilterMode.Point };
                var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white;
                t.SetPixels(px); t.Apply();
                return _white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>纸张纹理（细小的颗粒和纤维）。</summary>
        public static Sprite Grain
        {
            get
            {
                if (_grain != null) return _grain;
                const int n = 64;
                var t = new Texture2D(n, n) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                var px = new Color[n * n];
                var rng = new System.Random(7);
                for (int i = 0; i < px.Length; i++)
                {
                    float v = (float)rng.NextDouble();
                    px[i] = v < 0.08f ? new Color(0f, 0f, 0f, 0.10f) : v > 0.94f ? new Color(1f, 1f, 1f, 0.10f) : Color.clear;
                }
                t.SetPixels(px); t.Apply();
                return _grain = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>左上角定位：pos = 相对父物体左上角的偏移（y 向下为负）。</summary>
        public static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float l = 0f, float t = 0f, float r = 0f, float b = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        public static Image Box(string name, Transform parent, Color color, bool raycast = true)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>带牛皮纸底、深色描边和纸纹的面板。</summary>
        public static Image Panel(string name, Transform parent, Color color)
        {
            var img = Box(name, parent, color);
            var ol = img.gameObject.AddComponent<Outline>();
            ol.effectColor = KraftDark;
            ol.effectDistance = new Vector2(2f, -2f);
            var g = Box("Grain", img.transform, Color.white, false);
            g.sprite = Grain;
            g.type = Image.Type.Tiled;
            Stretch(g.rectTransform);
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool hand = false)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = hand ? Hand : Body;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>胶带标题：一条略微倾斜的半透明胶带，上面是手写字。</summary>
        public static Text TapeTitle(Transform parent, string text, Vector2 pos, float width)
        {
            var tape = Box("Tape", parent, Tape, false);
            Place(tape.rectTransform, pos, new Vector2(width, 34f));
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            var t = Label("Title", tape.transform, text, 24, Ink, TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform);
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string text, int size, System.Action onClick, Color? bg = null)
        {
            var img = Box(name, parent, bg ?? PaperDim);
            var ol = img.gameObject.AddComponent<Outline>();
            ol.effectColor = KraftDark;
            ol.effectDistance = new Vector2(1f, -1f);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.highlightedColor = new Color(1f, 0.95f, 0.8f);
            cb.pressedColor = new Color(0.85f, 0.75f, 0.55f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (!string.IsNullOrEmpty(text))
            {
                var t = Label("Text", img.transform, text, size, Ink, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform);
            }
            return b;
        }

        public static Image Icon(string name, Transform parent, Sprite sprite)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>可滚动的竖直列表，返回放内容的 RectTransform（子物体按顺序排列）。</summary>
        public static RectTransform ScrollList(string name, Transform parent, out ScrollRect scroll)
        {
            var view = Box(name, parent, new Color(1f, 1f, 1f, 0.25f));
            view.gameObject.AddComponent<RectMask2D>();
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var content = NewRect("Content", view.transform);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.childControlHeight = true; vl.childControlWidth = true;
            vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            vl.spacing = 2f;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = view.rectTransform;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Object.Destroy(c);
            }
        }
    }
}
