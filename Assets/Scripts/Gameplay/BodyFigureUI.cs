using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 左上角的身体状态图（纯白小人，类似《僵尸毁灭工程》）：
    /// 每个部位单独着色，受伤越重越黄、越红；肺显示体力：满 = 白，一半 = 黄，0 = 深红。
    /// </summary>
    public class BodyFigureUI
    {
        public const int GW = 32, GH = 64, Scale = 4;

        public struct Shape { public BodyPart part; public System.Func<int, int, bool> inside; }

        readonly RawImage[] _imgs = new RawImage[BodyStatus.PartCount];
        readonly RawImage[] _outlines = new RawImage[BodyStatus.PartCount];
        readonly Text _label;
        readonly GameObject _panel;
        /// <summary>显示 / 隐藏（左侧的爱心按钮控制）。</summary>
        public void SetVisible(bool on) { if (_panel != null && _panel.activeSelf != on) _panel.SetActive(on); }

        public BodyFigureUI(Transform canvas, Font font, Vector2 topLeft)
        {
            var panel = new GameObject("BodyFigure", typeof(RectTransform));
            _panel = panel;
            panel.transform.SetParent(canvas, false);
            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.35f);
            bg.raycastTarget = false;
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = topLeft;
            prt.sizeDelta = new Vector2(GW * Scale + 24, GH * Scale + 56);

            foreach (var s in Shapes())
            {
                _imgs[(int)s.part] = MakeLayer(panel.transform, s.part + "_Fill", MakeTex(s.inside, false));
                _outlines[(int)s.part] = MakeLayer(panel.transform, s.part + "_Edge", MakeTex(s.inside, true));
            }

            var lg = new GameObject("Label", typeof(RectTransform));
            lg.transform.SetParent(panel.transform, false);
            _label = lg.AddComponent<Text>();
            _label.font = font;
            _label.fontSize = 22;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = Color.white;
            _label.raycastTarget = false;
            var lrt = _label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.anchoredPosition = new Vector2(0f, 8f);
            lrt.sizeDelta = new Vector2(0f, 34f);
        }

        public void Refresh(BodyStatus body, Health health)
        {
            if (body == null) return;
            for (int i = 0; i < BodyStatus.PartCount; i++)
            {
                if (_imgs[i] == null) continue;
                var p = (BodyPart)i;
                Color c;
                if (p == BodyPart.Lungs)
                {
                    c = Gradient(1f - body.Stamina01);
                    c = Color.Lerp(c, Color.black, body.Get(BodyPart.Lungs) / 100f * 0.55f);
                }
                else c = Gradient(body.Get(p) / 100f);
                _imgs[i].color = c;
                float inf = body.GetInfection(p) / 100f;
                _outlines[i].color = inf <= 0f ? new Color(0.22f, 0.22f, 0.22f) : InfectionColor(inf);
            }
            string hp = health != null ? $"生命 {health.Current:0}" : "";
            _label.text = $"{hp}   体力 {body.Stamina:0}";
        }

        /// <summary>0 = 白，0.5 = 黄，1 = 深红。</summary>
        public static Color Gradient(float f)
        {
            f = Mathf.Clamp01(f);
            var white = new Color(0.96f, 0.96f, 0.96f);
            var yellow = new Color(1f, 0.82f, 0.2f);
            var dark = new Color(0.45f, 0.02f, 0.02f);
            return f < 0.5f ? Color.Lerp(white, yellow, f * 2f) : Color.Lerp(yellow, dark, (f - 0.5f) * 2f);
        }

        static bool Rect(int x, int y, int x0, int y0, int x1, int y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
        static bool Ellipse(int x, int y, float cx, float cy, float rx, float ry)
        {
            float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        // grid: 32 x 64, y = 0 at the top. Character's right side is on the screen's left.
        public static Shape[] Shapes() => new[]
        {
            new Shape { part = BodyPart.Head, inside = (x, y) => Ellipse(x, y, 16f, 6.5f, 5f, 5.8f) },
            new Shape { part = BodyPart.Torso, inside = (x, y) => Rect(x, y, 11, 12, 20, 13) || Rect(x, y, 10, 14, 21, 30) || Rect(x, y, 14, 11, 17, 12) },
            new Shape { part = BodyPart.UpperArmR, inside = (x, y) => Rect(x, y, 6, 13, 9, 22) },
            new Shape { part = BodyPart.UpperArmL, inside = (x, y) => Rect(x, y, 22, 13, 25, 22) },
            new Shape { part = BodyPart.ForearmR, inside = (x, y) => Rect(x, y, 5, 23, 8, 31) },
            new Shape { part = BodyPart.ForearmL, inside = (x, y) => Rect(x, y, 23, 23, 26, 31) },
            new Shape { part = BodyPart.HandR, inside = (x, y) => Rect(x, y, 4, 32, 8, 36) },
            new Shape { part = BodyPart.HandL, inside = (x, y) => Rect(x, y, 23, 32, 27, 36) },
            new Shape { part = BodyPart.ThighR, inside = (x, y) => Rect(x, y, 10, 31, 15, 44) },
            new Shape { part = BodyPart.ThighL, inside = (x, y) => Rect(x, y, 16, 31, 21, 44) },
            new Shape { part = BodyPart.ShinR, inside = (x, y) => Rect(x, y, 11, 45, 15, 57) },
            new Shape { part = BodyPart.ShinL, inside = (x, y) => Rect(x, y, 16, 45, 20, 57) },
            new Shape { part = BodyPart.FootR, inside = (x, y) => Rect(x, y, 9, 58, 15, 61) },
            new Shape { part = BodyPart.FootL, inside = (x, y) => Rect(x, y, 16, 58, 22, 61) },
            new Shape { part = BodyPart.Lungs, inside = (x, y) => Ellipse(x, y, 13.4f, 19f, 2.7f, 4.6f) || Ellipse(x, y, 18.6f, 19f, 2.7f, 4.6f) },
        };

        /// <summary>感染边框颜色：刚感染 = 浅绿，彻底感染 = 深绿。</summary>
        public static Color InfectionColor(float f)
        {
            return Color.Lerp(new Color(0.6f, 1f, 0.45f), new Color(0.02f, 0.25f, 0.03f), Mathf.Clamp01(f));
        }

        static RawImage MakeLayer(Transform parent, string name, Texture2D tex)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(12f, -12f);
            rt.sizeDelta = new Vector2(GW * Scale, GH * Scale);
            return img;
        }

        public static Texture2D MakeTex(System.Func<int, int, bool> inside, bool edgeOnly)
        {
            var tex = new Texture2D(GW, GH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[GW * GH];
            for (int y = 0; y < GH; y++)
                for (int x = 0; x < GW; x++)
                {
                    if (!inside(x, y)) continue;
                    bool edge = !inside(x - 1, y) || !inside(x + 1, y) || !inside(x, y - 1) || !inside(x, y + 1);
                    if (edge == edgeOnly) px[(GH - 1 - y) * GW + x] = Color.white;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }
    }
}
