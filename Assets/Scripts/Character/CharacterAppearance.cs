using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Character
{
    public enum HairStyle { Short, Ponytail, Long, Bald, Messy }

    /// <summary>服装槽位：每个槽位以后挂一件衣服（套在身体外面的一层网格）。</summary>
    public enum ClothingSlot { Underwear, Bra, Top, Jacket, Bottom, Shoes, Socks, Gloves, Hat, Mask, Back }

    /// <summary>一件衣服（以后从物品系统生成）：占哪个槽位、颜色、盖住哪些身体部位、外扩厚度。</summary>
    [Serializable]
    public class ClothingItem
    {
        public string name;
        public ClothingSlot slot;
        public Color color = Color.gray;
        [Tooltip("盖住的身体部位网格名，例如 Torso / UpperArmR / ThighL ……")]
        public string[] covers;
        [Tooltip("衣服比身体外扩多少（避免和皮肤穿插）")]
        public float thickness = 0.008f;
    }

    /// <summary>
    /// 角色外观数据：肤色、脸、发型、发色、衣服。
    /// 换脸 = 换 faceId（脸部贴图），换发型 = 换 hairStyle，换衣服 = 改 clothes 列表后调用 Character3D.ApplyAppearance()。
    /// 以后存档、NPC 随机生成、夺舍后切换外观都用这份数据。
    /// </summary>
    [Serializable]
    public class CharacterAppearance
    {
        public bool female;
        public bool zombie;
        public Color skin = new Color(0.90f, 0.68f, 0.53f);
        public Color hair = new Color(0.22f, 0.16f, 0.13f);
        public HairStyle hairStyle = HairStyle.Short;
        public int faceId;
        [Tooltip("身材：0 = 骨瘦如柴，1 = 壮汉（美术模型原本的样子）")]
        [Range(0f, 1f)] public float build = 1f;
        [Tooltip("胖瘦：0 = 正常，1 = 大肚腩")]
        [Range(0f, 1f)] public float fat = 0f;
        public List<ClothingItem> clothes = new List<ClothingItem>();

        public static CharacterAppearance Default(bool female, bool zombie)
        {
            var a = new CharacterAppearance
            {
                female = female,
                zombie = zombie,
                hairStyle = female ? HairStyle.Ponytail : HairStyle.Short,
                build = 1f,
            };
            if (zombie)
            {
                a.skin = new Color(0.56f, 0.66f, 0.47f);
                a.hair = new Color(0.17f, 0.16f, 0.12f);
                a.hairStyle = female ? HairStyle.Long : HairStyle.Messy;
            }
            var under = new Color(0.43f, 0.45f, 0.50f);
            a.clothes.Add(new ClothingItem { name = "内裤", slot = ClothingSlot.Underwear, color = under, covers = new[] { "Pelvis" } });
            if (female) a.clothes.Add(new ClothingItem { name = "运动内衣", slot = ClothingSlot.Bra, color = under, covers = new[] { "Chest" } });
            return a;
        }
    }
}
