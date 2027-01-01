using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Character;
using ZombieSurvival.Gameplay;

namespace ZombieSurvival.Items
{
    public enum ItemCategory { Food, Drink, Medical, Weapon, Ammo, Clothing, Armor, Bag, Tool, Misc }

    /// <summary>护具 / 配件 / 手持的装备位（衣物层不在这里，衣服和裤子可以无限叠穿）。</summary>
    public enum EquipSlot
    {
        Helmet, Eyes, Face, Neck, Shoulders, UpperArms, Elbows, Forearms, Hands, MainHand,
        Back, Undershirt, Belt, WaistBag, Underpants, Thighs, Knees, Shins, Feet, OffHand
    }

    /// <summary>可叠穿的衣物：上衣 / 下装（不限件数，可以调整内外顺序）。</summary>
    public enum WearLayer { None, Top, Bottom }

    public enum WeaponKind { None, Melee, Pistol }
    public enum UseEffect { None, Drink, Eat, Bandage, Painkiller }

    public enum IconShape
    {
        Bottle, Can, Box, Bandage, Pills, Crowbar, Bat, Knife, Pistol, Ammo,
        Shirt, Jacket, Pants, Shorts, Briefs, Undershirt, Helmet, FullHelmet, Glasses, Mask, GasMask,
        Scarf, Pad, Glove, Shoe, Boot, Belt, Pouch, Backpack, Flashlight, Battery
    }

    /// <summary>物品定义（同一种物品共用一份）。以后会改成可在编辑器里编辑的配置文件。</summary>
    public class ItemDef
    {
        public string id, name, desc = "";
        public ItemCategory category;
        public float weight;
        public IconShape icon;
        public Color color = new Color(0.6f, 0.6f, 0.6f);

        // 穿戴
        public EquipSlot[] slots;          // 占用的装备位（第一个是主位置）
        public WearLayer layer;            // 可叠穿的衣物
        public BodyPart[] covers;          // 防护覆盖的身体部位
        public float scratch, bite;        // 挡住抓挠 / 撕咬的概率（0~1）
        public float warmth, bulk;         // 保暖、臃肿程度

        // 外观（穿在人物身上的样子）
        public ClothRegion cloth;          // 贴身衣物覆盖的区域（从身体模型自动生成）
        public float legCut = 1f;          // 腿部最下面一段覆盖多少（短裤 0.6）
        public float skirtTo;              // 下摆筒子长度（风衣 / 裙子）：0.5 到膝盖，1 到脚踝
        public ClothPattern pattern;
        public bool hasAttach;             // 硬质配件（头盔、眼镜、背包……）
        public AttachKind attach;

        // 容器
        public float capacity, reduction;  // 容量（公斤）、负重减免比例

        // 武器
        public WeaponKind weapon;
        public float damage, reach, swingTime = 0.6f, knock = 2f;

        // 使用
        public UseEffect use;
        public float useAmount;
        public int maxStack = 1;

        // 手持 / 腰带
        public bool handheld;              // 可以拿在左手或右手（武器、手电筒……）
        public bool beltable;              // 可以挂在腰带上
        // 手电筒
        public bool isLight;
        public float lightRange = 15f;     // 照明距离（格）
        public float drainPerSecond;       // 开着时每秒耗电（满电 = 1）

        public bool Wearable => layer != WearLayer.None || (slots != null && slots.Length > 0);
        public bool IsBag => capacity > 0f;
        public bool Stackable => maxStack > 1;
        public bool HandOnly => slots != null && slots.Length > 0 && System.Array.TrueForAll(slots, s => s == EquipSlot.MainHand || s == EquipSlot.OffHand);
    }

    /// <summary>一件具体的物品（有自己的耐久、弹匣、容器内容）。</summary>
    public class Item
    {
        public readonly ItemDef def;
        public int count = 1;
        public float condition = 1f;
        public int ammo;                   // 手枪弹匣里的子弹
        public float charge = 1f;          // 电量（手电筒）
        public bool on;                    // 开关（手电筒）
        public readonly List<Item> contents;

        public Item(ItemDef d, int n = 1)
        {
            def = d;
            count = Mathf.Max(1, n);
            if (d.IsBag) contents = new List<Item>();
        }

        public float ContentsWeight
        {
            get
            {
                if (contents == null) return 0f;
                float w = 0f;
                foreach (var i in contents) w += i.Weight;
                return w;
            }
        }

        /// <summary>总重量（容器里的东西按负重减免计算）。</summary>
        public float Weight => def.weight * count + ContentsWeight * (1f - def.reduction);
        public string DisplayName => count > 1 ? def.name + " ×" + count : def.name;
    }

    /// <summary>物品数据库：原型阶段的所有物品定义。</summary>
    public static class ItemDB
    {
        static Dictionary<string, ItemDef> _defs;
        static List<ItemDef> _list;

        public static IReadOnlyList<ItemDef> All { get { Init(); return _list; } }
        public static ItemDef Get(string id) { Init(); return _defs.TryGetValue(id, out var d) ? d : null; }
        public static Item Create(string id, int n = 1) { var d = Get(id); return d != null ? new Item(d, n) : null; }

        public static string CategoryName(ItemCategory c) => c switch
        {
            ItemCategory.Food => "食物", ItemCategory.Drink => "饮品", ItemCategory.Medical => "医疗",
            ItemCategory.Weapon => "武器", ItemCategory.Ammo => "弹药", ItemCategory.Clothing => "衣物",
            ItemCategory.Armor => "护具", ItemCategory.Bag => "背包", ItemCategory.Tool => "工具", _ => "杂物"
        };

        public static string SlotName(EquipSlot s) => s switch
        {
            EquipSlot.Helmet => "头盔", EquipSlot.Eyes => "眼镜", EquipSlot.Face => "面部", EquipSlot.Neck => "脖子",
            EquipSlot.Shoulders => "护肩", EquipSlot.UpperArms => "大臂", EquipSlot.Elbows => "护肘", EquipSlot.Forearms => "小臂",
            EquipSlot.Hands => "手套", EquipSlot.MainHand => "主手", EquipSlot.Back => "背部", EquipSlot.Undershirt => "内衣",
            EquipSlot.Belt => "腰带", EquipSlot.WaistBag => "腰包", EquipSlot.Underpants => "内裤", EquipSlot.Thighs => "大腿",
            EquipSlot.Knees => "护膝", EquipSlot.Shins => "小腿", EquipSlot.Feet => "鞋", _ => "副手"
        };

        /// <summary>每个装备位对应的身体部位（鼠标移上去时在人形图上高亮）。</summary>
        public static BodyPart[] SlotParts(EquipSlot s) => s switch
        {
            EquipSlot.Helmet or EquipSlot.Eyes or EquipSlot.Face or EquipSlot.Neck => new[] { BodyPart.Head },
            EquipSlot.Shoulders or EquipSlot.UpperArms => Arms(true, false),
            EquipSlot.Elbows => Arms(true, true),
            EquipSlot.Forearms => Arms(false, true),
            EquipSlot.Hands => new[] { BodyPart.HandR, BodyPart.HandL },
            EquipSlot.MainHand => new[] { BodyPart.HandR },
            EquipSlot.OffHand => new[] { BodyPart.HandL },
            EquipSlot.Back or EquipSlot.Undershirt or EquipSlot.Belt or EquipSlot.WaistBag => new[] { BodyPart.Torso },
            EquipSlot.Underpants or EquipSlot.Thighs => new[] { BodyPart.ThighR, BodyPart.ThighL },
            EquipSlot.Knees => new[] { BodyPart.ThighR, BodyPart.ThighL, BodyPart.ShinR, BodyPart.ShinL },
            EquipSlot.Shins => new[] { BodyPart.ShinR, BodyPart.ShinL },
            _ => new[] { BodyPart.FootR, BodyPart.FootL },
        };

        static BodyPart[] Arms(bool upper, bool fore)
        {
            var l = new List<BodyPart>();
            if (upper) { l.Add(BodyPart.UpperArmR); l.Add(BodyPart.UpperArmL); }
            if (fore) { l.Add(BodyPart.ForearmR); l.Add(BodyPart.ForearmL); }
            return l.ToArray();
        }

        static readonly BodyPart[] Torso = { BodyPart.Torso };
        static readonly BodyPart[] TorsoArms = { BodyPart.Torso, BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.ForearmR, BodyPart.ForearmL };
        static readonly BodyPart[] Legs = { BodyPart.ThighR, BodyPart.ThighL, BodyPart.ShinR, BodyPart.ShinL };
        static readonly BodyPart[] Thighs = { BodyPart.ThighR, BodyPart.ThighL };
        static readonly BodyPart[] Shins = { BodyPart.ShinR, BodyPart.ShinL };
        static readonly BodyPart[] Feet = { BodyPart.FootR, BodyPart.FootL };
        static readonly BodyPart[] Head = { BodyPart.Head };

        static Color C(float r, float g, float b) => new Color(r, g, b);
        static void Add(ItemDef d) { _defs[d.id] = d; _list.Add(d); }

        static void Init()
        {
            if (_defs != null) return;
            _defs = new Dictionary<string, ItemDef>();
            _list = new List<ItemDef>();

            // ---------------- 食物 / 医疗
            Add(new ItemDef { id = "water", name = "矿泉水", category = ItemCategory.Drink, weight = 0.5f, icon = IconShape.Bottle, color = C(0.55f, 0.75f, 0.95f), use = UseEffect.Drink, useAmount = 25f, desc = "喝下恢复体力。" });
            Add(new ItemDef { id = "canned", name = "罐头", category = ItemCategory.Food, weight = 0.4f, icon = IconShape.Can, color = C(0.75f, 0.3f, 0.25f), use = UseEffect.Eat, useAmount = 35f, desc = "吃下恢复体力。" });
            Add(new ItemDef { id = "biscuit", name = "饼干", category = ItemCategory.Food, weight = 0.2f, icon = IconShape.Box, color = C(0.85f, 0.65f, 0.3f), use = UseEffect.Eat, useAmount = 15f, desc = "吃下恢复少量体力。" });
            Add(new ItemDef { id = "bandage", name = "绷带", category = ItemCategory.Medical, weight = 0.05f, icon = IconShape.Bandage, color = C(0.95f, 0.95f, 0.92f), use = UseEffect.Bandage, useAmount = 30f, maxStack = 10, desc = "包扎伤得最重的部位。" });
            Add(new ItemDef { id = "painkiller", name = "止痛药", category = ItemCategory.Medical, weight = 0.05f, icon = IconShape.Pills, color = C(0.9f, 0.3f, 0.3f), use = UseEffect.Painkiller, useAmount = 10f, maxStack = 10, desc = "减轻全身的伤痛。" });

            // ---------------- 武器
            Add(new ItemDef { id = "crowbar", name = "撬棍", category = ItemCategory.Weapon, weight = 2.0f, icon = IconShape.Crowbar, color = C(0.7f, 0.2f, 0.2f), slots = new[] { EquipSlot.MainHand }, handheld = true, beltable = true, weapon = WeaponKind.Melee, damage = 24f, reach = 0.8f, swingTime = 0.75f, knock = 3f, desc = "沉重，能砸墙。" });
            Add(new ItemDef { id = "bat", name = "棒球棍", category = ItemCategory.Weapon, weight = 1.2f, icon = IconShape.Bat, color = C(0.75f, 0.55f, 0.3f), slots = new[] { EquipSlot.MainHand, EquipSlot.OffHand }, handheld = true, weapon = WeaponKind.Melee, damage = 19f, reach = 0.9f, swingTime = 0.6f, knock = 3.5f, desc = "双手武器，击退效果好。" });
            Add(new ItemDef { id = "knife", name = "菜刀", category = ItemCategory.Weapon, weight = 0.4f, icon = IconShape.Knife, color = C(0.55f, 0.38f, 0.25f), slots = new[] { EquipSlot.MainHand }, handheld = true, beltable = true, weapon = WeaponKind.Melee, damage = 14f, reach = 0.4f, swingTime = 0.4f, knock = 1f, desc = "轻快，但要贴得很近。" });
            Add(new ItemDef { id = "pistol", name = "手枪", category = ItemCategory.Weapon, weight = 1.0f, icon = IconShape.Pistol, color = C(0.25f, 0.25f, 0.28f), slots = new[] { EquipSlot.MainHand }, handheld = true, beltable = true, weapon = WeaponKind.Pistol, damage = 34f, desc = "弹匣 12 发，枪声很大。" });
            Add(new ItemDef { id = "flashlight", name = "手电筒", category = ItemCategory.Tool, weight = 0.3f, icon = IconShape.Flashlight, color = C(0.25f, 0.27f, 0.3f), slots = new[] { EquipSlot.OffHand }, handheld = true, beltable = true, isLight = true, lightRange = 15f, drainPerSecond = 1f / 600f, desc = "晚上照亮前方。开着会耗电，丧尸也更容易看到你。" });
            Add(new ItemDef { id = "battery", name = "电池", category = ItemCategory.Tool, weight = 0.05f, icon = IconShape.Battery, color = C(0.85f, 0.7f, 0.2f), maxStack = 8, desc = "给手电筒换上新电池。" });
            Add(new ItemDef { id = "ammo9", name = "9mm 子弹", category = ItemCategory.Ammo, weight = 0.01f, icon = IconShape.Ammo, color = C(0.85f, 0.65f, 0.25f), maxStack = 60, desc = "手枪子弹。" });

            // ---------------- 上衣（可叠穿）
            Add(new ItemDef { id = "tshirt", name = "T恤", category = ItemCategory.Clothing, weight = 0.15f, icon = IconShape.Shirt, color = C(0.85f, 0.85f, 0.8f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm, covers = Torso, scratch = 0.05f, bite = 0.02f, warmth = 0.5f, bulk = 0.3f });
            Add(new ItemDef { id = "shirt", name = "长袖衬衫", category = ItemCategory.Clothing, weight = 0.25f, icon = IconShape.Jacket, color = C(0.55f, 0.65f, 0.8f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm | ClothRegion.Forearm, pattern = ClothPattern.Plaid, covers = TorsoArms, scratch = 0.08f, bite = 0.03f, warmth = 1f, bulk = 0.5f });
            Add(new ItemDef { id = "sweater", name = "毛衣", category = ItemCategory.Clothing, weight = 0.5f, icon = IconShape.Jacket, color = C(0.62f, 0.3f, 0.3f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm | ClothRegion.Forearm, pattern = ClothPattern.Knit, covers = TorsoArms, scratch = 0.12f, bite = 0.05f, warmth = 3f, bulk = 1.2f });
            Add(new ItemDef { id = "leatherjacket", name = "皮夹克", category = ItemCategory.Clothing, weight = 1.2f, icon = IconShape.Jacket, color = C(0.3f, 0.22f, 0.18f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm | ClothRegion.Forearm, pattern = ClothPattern.Leather, covers = TorsoArms, scratch = 0.35f, bite = 0.15f, warmth = 2f, bulk = 1.5f });
            Add(new ItemDef { id = "downjacket", name = "羽绒服", category = ItemCategory.Clothing, weight = 1.0f, icon = IconShape.Jacket, color = C(0.3f, 0.45f, 0.38f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm | ClothRegion.Forearm, pattern = ClothPattern.Quilted, covers = TorsoArms, scratch = 0.2f, bite = 0.06f, warmth = 5f, bulk = 2.5f });
            Add(new ItemDef { id = "trenchcoat", name = "风衣", category = ItemCategory.Clothing, weight = 1.1f, icon = IconShape.Jacket, color = C(0.68f, 0.57f, 0.38f), layer = WearLayer.Top, cloth = ClothRegion.Torso | ClothRegion.UpperArm | ClothRegion.Forearm | ClothRegion.Hips, skirtTo = 0.6f, covers = new[] { BodyPart.Torso, BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.ForearmR, BodyPart.ForearmL, BodyPart.ThighR, BodyPart.ThighL }, scratch = 0.3f, bite = 0.12f, warmth = 2.5f, bulk = 1.6f, desc = "长到膝盖下面，下摆是连在一起的。" });
            Add(new ItemDef { id = "vest", name = "防弹背心", category = ItemCategory.Armor, weight = 3.0f, icon = IconShape.Shirt, color = C(0.25f, 0.3f, 0.25f), layer = WearLayer.Top, cloth = ClothRegion.Torso, covers = Torso, scratch = 0.7f, bite = 0.6f, warmth = 1f, bulk = 1.8f });

            // ---------------- 下装（可叠穿）
            Add(new ItemDef { id = "longjohns", name = "秋裤", category = ItemCategory.Clothing, weight = 0.2f, icon = IconShape.Pants, color = C(0.82f, 0.76f, 0.66f), layer = WearLayer.Bottom, cloth = ClothRegion.Hips | ClothRegion.Thigh | ClothRegion.Shin, legCut = 0.9f, pattern = ClothPattern.Knit, covers = Legs, scratch = 0.03f, bite = 0.01f, warmth = 2f, bulk = 0.5f });
            Add(new ItemDef { id = "jeans", name = "牛仔裤", category = ItemCategory.Clothing, weight = 0.7f, icon = IconShape.Pants, color = C(0.25f, 0.35f, 0.55f), layer = WearLayer.Bottom, cloth = ClothRegion.Hips | ClothRegion.Thigh | ClothRegion.Shin, pattern = ClothPattern.Denim, covers = Legs, scratch = 0.2f, bite = 0.08f, warmth = 1.5f, bulk = 0.9f });
            Add(new ItemDef { id = "cargo", name = "工装裤", category = ItemCategory.Clothing, weight = 0.8f, icon = IconShape.Pants, color = C(0.4f, 0.42f, 0.3f), layer = WearLayer.Bottom, cloth = ClothRegion.Hips | ClothRegion.Thigh | ClothRegion.Shin, covers = Legs, scratch = 0.25f, bite = 0.1f, warmth = 1.8f, bulk = 1.1f });
            Add(new ItemDef { id = "shorts", name = "短裤", category = ItemCategory.Clothing, weight = 0.2f, icon = IconShape.Shorts, color = C(0.5f, 0.5f, 0.62f), layer = WearLayer.Bottom, cloth = ClothRegion.Hips | ClothRegion.Thigh, legCut = 0.6f, pattern = ClothPattern.Stripe, covers = Thighs, scratch = 0.03f, warmth = 0.3f, bulk = 0.3f });

            // ---------------- 内衣
            Add(new ItemDef { id = "undershirt", name = "背心", category = ItemCategory.Clothing, weight = 0.1f, icon = IconShape.Undershirt, color = C(0.92f, 0.92f, 0.9f), slots = new[] { EquipSlot.Undershirt }, cloth = ClothRegion.Torso, covers = Torso, warmth = 0.3f, bulk = 0.1f });
            Add(new ItemDef { id = "briefs", name = "内裤", category = ItemCategory.Clothing, weight = 0.05f, icon = IconShape.Briefs, color = C(0.4f, 0.45f, 0.55f), slots = new[] { EquipSlot.Underpants }, cloth = ClothRegion.Hips, warmth = 0.1f });

            // ---------------- 护具 / 配件
            Add(new ItemDef { id = "hardhat", name = "安全帽", category = ItemCategory.Armor, weight = 0.4f, icon = IconShape.Helmet, color = C(0.95f, 0.75f, 0.15f), slots = new[] { EquipSlot.Helmet }, hasAttach = true, attach = AttachKind.HardHat, covers = Head, scratch = 0.5f, bite = 0.4f });
            Add(new ItemDef { id = "motohelmet", name = "摩托头盔", category = ItemCategory.Armor, weight = 1.4f, icon = IconShape.FullHelmet, color = C(0.22f, 0.22f, 0.28f), slots = new[] { EquipSlot.Helmet, EquipSlot.Eyes, EquipSlot.Face }, hasAttach = true, attach = AttachKind.FullHelmet, covers = Head, scratch = 0.9f, bite = 0.85f, warmth = 1f, desc = "一体式，占头盔、眼镜、面部三个位置。" });
            Add(new ItemDef { id = "glasses", name = "眼镜", category = ItemCategory.Armor, weight = 0.05f, icon = IconShape.Glasses, color = C(0.2f, 0.2f, 0.2f), slots = new[] { EquipSlot.Eyes }, hasAttach = true, attach = AttachKind.Glasses });
            Add(new ItemDef { id = "mask", name = "口罩", category = ItemCategory.Armor, weight = 0.02f, icon = IconShape.Mask, color = C(0.85f, 0.9f, 0.95f), slots = new[] { EquipSlot.Face }, hasAttach = true, attach = AttachKind.Mask, covers = Head, scratch = 0.02f });
            Add(new ItemDef { id = "gasmask", name = "防毒面具", category = ItemCategory.Armor, weight = 0.8f, icon = IconShape.GasMask, color = C(0.3f, 0.32f, 0.28f), slots = new[] { EquipSlot.Face, EquipSlot.Eyes }, hasAttach = true, attach = AttachKind.GasMask, covers = Head, scratch = 0.2f, bite = 0.2f, desc = "占面部、眼镜两个位置。" });
            Add(new ItemDef { id = "scarf", name = "围巾", category = ItemCategory.Clothing, weight = 0.2f, icon = IconShape.Scarf, color = C(0.7f, 0.2f, 0.2f), slots = new[] { EquipSlot.Neck }, cloth = ClothRegion.Neck, pattern = ClothPattern.Knit, covers = Head, bite = 0.15f, scratch = 0.1f, warmth = 1f });
            Add(new ItemDef { id = "shoulderpad", name = "护肩", category = ItemCategory.Armor, weight = 0.6f, icon = IconShape.Pad, color = C(0.3f, 0.3f, 0.35f), slots = new[] { EquipSlot.Shoulders }, covers = new[] { BodyPart.UpperArmR, BodyPart.UpperArmL }, scratch = 0.3f, bite = 0.2f });
            Add(new ItemDef { id = "upperarmguard", name = "大臂护甲", category = ItemCategory.Armor, weight = 0.5f, icon = IconShape.Pad, color = C(0.45f, 0.35f, 0.25f), slots = new[] { EquipSlot.UpperArms }, covers = new[] { BodyPart.UpperArmR, BodyPart.UpperArmL }, scratch = 0.5f, bite = 0.4f });
            Add(new ItemDef { id = "elbowpad", name = "护肘", category = ItemCategory.Armor, weight = 0.3f, icon = IconShape.Pad, color = C(0.2f, 0.2f, 0.22f), slots = new[] { EquipSlot.Elbows }, covers = new[] { BodyPart.UpperArmR, BodyPart.UpperArmL, BodyPart.ForearmR, BodyPart.ForearmL }, scratch = 0.15f, bite = 0.1f });
            Add(new ItemDef { id = "forearmguard", name = "小臂护甲", category = ItemCategory.Armor, weight = 0.5f, icon = IconShape.Pad, color = C(0.5f, 0.4f, 0.3f), slots = new[] { EquipSlot.Forearms }, covers = new[] { BodyPart.ForearmR, BodyPart.ForearmL }, scratch = 0.5f, bite = 0.45f, desc = "手臂最容易被咬，这个很有用。" });
            Add(new ItemDef { id = "gloves", name = "皮手套", category = ItemCategory.Armor, weight = 0.2f, icon = IconShape.Glove, color = C(0.35f, 0.25f, 0.18f), slots = new[] { EquipSlot.Hands }, cloth = ClothRegion.Hand, pattern = ClothPattern.Leather, covers = new[] { BodyPart.HandR, BodyPart.HandL }, scratch = 0.4f, bite = 0.2f, warmth = 0.5f, desc = "出拳不容易伤手。" });
            Add(new ItemDef { id = "thighguard", name = "大腿护甲", category = ItemCategory.Armor, weight = 0.6f, icon = IconShape.Pad, color = C(0.4f, 0.4f, 0.3f), slots = new[] { EquipSlot.Thighs }, covers = Thighs, scratch = 0.45f, bite = 0.35f });
            Add(new ItemDef { id = "kneepad", name = "护膝", category = ItemCategory.Armor, weight = 0.4f, icon = IconShape.Pad, color = C(0.2f, 0.22f, 0.25f), slots = new[] { EquipSlot.Knees }, covers = Legs, scratch = 0.15f, bite = 0.1f });
            Add(new ItemDef { id = "shinguard", name = "护胫", category = ItemCategory.Armor, weight = 0.5f, icon = IconShape.Pad, color = C(0.55f, 0.55f, 0.6f), slots = new[] { EquipSlot.Shins }, covers = Shins, scratch = 0.5f, bite = 0.4f });
            Add(new ItemDef { id = "sneakers", name = "运动鞋", category = ItemCategory.Clothing, weight = 0.6f, icon = IconShape.Shoe, color = C(0.85f, 0.85f, 0.88f), slots = new[] { EquipSlot.Feet }, cloth = ClothRegion.Foot, covers = Feet, scratch = 0.2f, bite = 0.1f, warmth = 0.3f });
            Add(new ItemDef { id = "boots", name = "高筒靴", category = ItemCategory.Armor, weight = 1.4f, icon = IconShape.Boot, color = C(0.3f, 0.22f, 0.15f), slots = new[] { EquipSlot.Feet, EquipSlot.Shins }, cloth = ClothRegion.Foot | ClothRegion.Shin, legCut = 0.75f, pattern = ClothPattern.Leather, covers = new[] { BodyPart.FootR, BodyPart.FootL, BodyPart.ShinR, BodyPart.ShinL }, scratch = 0.45f, bite = 0.35f, warmth = 1f, desc = "占鞋、小腿两个位置。" });
            Add(new ItemDef { id = "belt", name = "皮带", category = ItemCategory.Clothing, weight = 0.2f, icon = IconShape.Belt, color = C(0.35f, 0.22f, 0.12f), slots = new[] { EquipSlot.Belt } });
            Add(new ItemDef { id = "fannypack", name = "腰包", category = ItemCategory.Bag, weight = 0.3f, icon = IconShape.Pouch, color = C(0.25f, 0.3f, 0.4f), slots = new[] { EquipSlot.WaistBag }, hasAttach = true, attach = AttachKind.WaistPack, capacity = 2f, reduction = 0.1f, desc = "小容器，装 2 公斤。" });

            // ---------------- 背包
            Add(new ItemDef { id = "backpack", name = "双肩包", category = ItemCategory.Bag, weight = 0.6f, icon = IconShape.Backpack, color = C(0.35f, 0.45f, 0.3f), slots = new[] { EquipSlot.Back }, hasAttach = true, attach = AttachKind.Backpack, capacity = 10f, reduction = 0.3f, desc = "容量 10 公斤，里面的东西重量减 30%。" });
            Add(new ItemDef { id = "hikingpack", name = "登山包", category = ItemCategory.Bag, weight = 1.0f, icon = IconShape.Backpack, color = C(0.65f, 0.35f, 0.2f), slots = new[] { EquipSlot.Back }, hasAttach = true, attach = AttachKind.HikingPack, capacity = 18f, reduction = 0.4f, desc = "容量 18 公斤，里面的东西重量减 40%。" });
        }
    }
}
