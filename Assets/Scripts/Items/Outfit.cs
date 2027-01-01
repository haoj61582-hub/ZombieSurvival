using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// 把穿着的物品（按从里到外的顺序）换算成人物身上的衣服外观：
    /// 每个身体区域记录"已经穿到多厚"，新穿的一件就套在最厚那层外面，自己再加一点厚度（越臃肿越厚）。
    /// 所以外层永远比里层大，叠穿不会穿模；调换内外顺序，厚度也跟着换。
    /// </summary>
    public static class Outfit
    {
        static readonly ClothRegion[] Regions =
        {
            ClothRegion.Torso, ClothRegion.UpperArm, ClothRegion.Forearm, ClothRegion.Hand, ClothRegion.Hips,
            ClothRegion.Thigh, ClothRegion.Shin, ClothRegion.Foot, ClothRegion.Neck, ClothRegion.Head
        };

        public static void Build(IEnumerable<Item> innerToOuter, List<ClothingLayer> layers, List<ClothingAttachment> atts)
        {
            var acc = new Dictionary<ClothRegion, float>();
            foreach (var it in innerToOuter)
            {
                if (it == null) continue;
                var d = it.def;
                if (d.hasAttach) atts.Add(new ClothingAttachment { kind = d.attach, color = d.color });
                if (d.cloth == ClothRegion.None) continue;
                var regions = d.cloth;
                if (d.skirtTo > 0f) regions |= ClothRegion.Thigh | (d.skirtTo > 0.5f ? ClothRegion.Shin : ClothRegion.None);
                float baseOff = 0.003f;
                foreach (var r in Regions)
                    if ((regions & r) != 0 && acc.TryGetValue(r, out var a) && a > baseOff) baseOff = a;
                float thick = 0.003f + 0.0035f * d.bulk;
                var col = Color.Lerp(d.color * 0.55f, d.color, Mathf.Clamp01(it.condition * 1.5f));
                layers.Add(new ClothingLayer
                {
                    mask = d.cloth, legCut = d.legCut, skirtTo = d.skirtTo,
                    offset = baseOff + thick * 0.5f, color = col, pattern = d.pattern,
                });
                foreach (var r in Regions) if ((regions & r) != 0) acc[r] = baseOff + thick;
            }
        }

        /// <summary>外观签名：内容没变就不用重新生成网格。</summary>
        public static string Signature(List<ClothingLayer> layers, List<ClothingAttachment> atts)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var l in layers) sb.Append((int)l.mask).Append(':').Append(l.offset.ToString("0.0000")).Append(':').Append(l.skirtTo).Append(':').Append(l.legCut).Append(':').Append(ColorUtility.ToHtmlStringRGB(l.color)).Append(':').Append((int)l.pattern).Append('|');
            foreach (var a in atts) sb.Append((int)a.kind).Append(ColorUtility.ToHtmlStringRGB(a.color)).Append('|');
            return sb.ToString();
        }
    }
}
