using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Character;
using ZombieSurvival.Gameplay;
using ZombieSurvival.World;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// 玩家的物品和装备：
    /// - 身上（口袋）的物品、背包 / 腰包里的物品
    /// - 护具 / 配件 / 手持装备位（一件装备可以占多个位置）
    /// - 上衣、下装可以无限叠穿，可以调整内外顺序；穿得越多越臃肿，带来各种负面效果
    /// - 负重：超过上限变慢、更累，严重超重跑不动
    /// - 防护：被抓 / 被咬时，覆盖该部位的装备有概率挡住，并且会被磨损
    /// E：捡起脚边的物品。
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        public static PlayerInventory Instance { get; private set; }

        [Header("负重")]
        public float baseCarry = 10f;
        [Header("范围")]
        public float pickupRange = 1.3f;
        public float nearbyRange = 1.8f;
        [Header("保暖：超过这个值开始过热")]
        public float comfortWarmth = 7f;

        public readonly List<Item> carried = new List<Item>();
        /// <summary>上衣，[0] = 最里层。</summary>
        public readonly List<Item> topLayers = new List<Item>();
        /// <summary>下装，[0] = 最里层。</summary>
        public readonly List<Item> bottomLayers = new List<Item>();
        readonly Dictionary<EquipSlot, Item> _slots = new Dictionary<EquipSlot, Item>();
        /// <summary>腰带上挂的两件东西（系了腰带才能用）。</summary>
        public readonly Item[] belt = new Item[2];
        public bool HasBelt => GetSlot(EquipSlot.Belt) != null;
        public bool IsOnBelt(Item it) => it != null && (belt[0] == it || belt[1] == it);

        public event Action Changed;

        // ---- 统计（Recalc 计算）
        public float TopBulk { get; private set; }
        public float BottomBulk { get; private set; }
        public float Warmth { get; private set; }
        public float TotalWeight { get; private set; }
        public float CarryLimit => baseCarry;
        public float MoveMul { get; private set; } = 1f;
        public float TurnMul { get; private set; } = 1f;
        public float NoiseMul { get; private set; } = 1f;
        public float SwingMul { get; private set; } = 1f;
        public float StaminaMul { get; private set; } = 1f;
        public float RegenMul { get; private set; } = 1f;
        public bool CanRun { get; private set; } = true;
        public readonly List<string> Debuffs = new List<string>();

        FloorAgent _agent;
        BodyStatus _body;
        bool _dirty = true;

        public int Level => _agent != null ? _agent.level : 0;
        public Item GetSlot(EquipSlot s) => _slots.TryGetValue(s, out var i) ? i : null;
        public Item MainHand => GetSlot(EquipSlot.MainHand);
        public Item Bag { get { var b = GetSlot(EquipSlot.Back); return b != null && b.def.IsBag ? b : null; } }
        public Item WaistBag { get { var b = GetSlot(EquipSlot.WaistBag); return b != null && b.def.IsBag ? b : null; } }

        void Awake()
        {
            Instance = this;
            _agent = GetComponent<FloorAgent>();
            _body = GetComponent<BodyStatus>();
        }

        void Start()
        {
            var briefs = ItemDB.Create("briefs");
            if (briefs != null) _slots[EquipSlot.Underpants] = briefs;
            NotifyChanged();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                var wi = NearestPickup();
                if (wi != null) RequestPickUp(wi.item);
            }
            UpdateActions(Time.deltaTime);
            UpdateLights(Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.Alpha4)) RequestDrawBelt(0);
            if (Input.GetKeyDown(KeyCode.Alpha5)) RequestDrawBelt(1);
            if (_dirty) { _dirty = false; Recalc(); ApplyVisual(); }
            if (_body == null) _body = GetComponent<BodyStatus>();
            if (_body != null) _body.regenMul = RegenMul;
        }

        public void NotifyChanged()
        {
            // 腰带解下来了：挂在上面的东西收回身上
            if (!HasBelt)
                for (int i = 0; i < belt.Length; i++)
                    if (belt[i] != null) { var b = belt[i]; belt[i] = null; AddTo(carried, b); }
            Recalc();
            ApplyVisual();
            Changed?.Invoke();
        }

        // ================================================================== hands / belt / flashlight
        public static bool IsHand(EquipSlot s) => s == EquipSlot.MainHand || s == EquipSlot.OffHand;
        public static string HandName(EquipSlot s) => s == EquipSlot.MainHand ? "右手" : "左手";

        /// <summary>拿在指定的手上（双手武器两只手都占）。手上原来的东西收回身上。</summary>
        public bool EquipHand(Item it, EquipSlot hand)
        {
            if (it == null || !it.def.handheld || !IsHand(hand)) return false;
            bool twoHanded = it.def.slots != null && System.Array.IndexOf(it.def.slots, EquipSlot.MainHand) >= 0 && System.Array.IndexOf(it.def.slots, EquipSlot.OffHand) >= 0;
            Remove(it);
            var hands = twoHanded ? new[] { EquipSlot.MainHand, EquipSlot.OffHand } : new[] { hand };
            foreach (var h in hands)
                if (_slots.TryGetValue(h, out var other) && other != it)
                {
                    foreach (var s2 in new List<EquipSlot>(_slots.Keys)) if (_slots[s2] == other) _slots.Remove(s2);
                    AddTo(carried, other);
                }
            foreach (var h in hands) _slots[h] = it;
            NotifyChanged();
            return true;
        }

        public bool PutOnBelt(Item it, int index)
        {
            if (it == null || index < 0 || index >= belt.Length) return false;
            if (!HasBelt) { PrototypeHUD.Toast("没系腰带"); return false; }
            if (!it.def.beltable) { PrototypeHUD.Toast(it.def.name + " 挂不到腰带上"); return false; }
            Remove(it);
            if (belt[index] != null && belt[index] != it) AddTo(carried, belt[index]);
            belt[index] = it;
            NotifyChanged();
            return true;
        }

        public int FreeBeltIndex() { if (!HasBelt) return -1; for (int i = 0; i < belt.Length; i++) if (belt[i] == null) return i; return -1; }

        /// <summary>手上正在照明的手电筒（没有就是 null）。</summary>
        public Item ActiveLight
        {
            get
            {
                foreach (var h in new[] { EquipSlot.OffHand, EquipSlot.MainHand })
                {
                    var it = GetSlot(h);
                    if (it != null && it.def.isLight && it.on && it.charge > 0f) return it;
                }
                return null;
            }
        }
        public bool LightOn => ActiveLight != null;

        public void ToggleLight(Item it)
        {
            if (it == null || !it.def.isLight) return;
            if (!it.on && it.charge <= 0f) { PrototypeHUD.Toast("没电了，换个电池"); return; }
            it.on = !it.on;
            PrototypeHUD.Toast(it.def.name + (it.on ? " 已打开" : " 已关闭"));
            NotifyChanged();
        }

        public void ReplaceBattery(Item it)
        {
            if (it == null || !it.def.isLight) return;
            if (Take("battery", 1) <= 0) { PrototypeHUD.Toast("身上没有电池"); return; }
            it.charge = 1f;
            PrototypeHUD.Toast("换上了新电池");
            NotifyChanged();
        }

        void UpdateLights(float dt)
        {
            bool changed = false;
            void Drain(Item it)
            {
                if (it == null || !it.def.isLight || !it.on) return;
                it.charge = Mathf.Max(0f, it.charge - it.def.drainPerSecond * dt);
                if (it.charge <= 0f) { it.on = false; changed = true; PrototypeHUD.Toast(it.def.name + " 没电了"); }
            }
            var seen = new HashSet<Item>();
            foreach (var kv in _slots) if (seen.Add(kv.Value)) Drain(kv.Value);
            foreach (var b in belt) if (b != null && seen.Add(b)) Drain(b);
            foreach (var c in carried) if (seen.Add(c)) Drain(c);
            if (changed) NotifyChanged();
        }

        // ---- 带进度条的版本
        public void RequestEquipHand(Item it, EquipSlot hand)
        {
            if (it == null || !it.def.handheld) { if (it != null) PrototypeHUD.Toast(it.def.name + " 不能拿在手上"); return; }
            float t = 0.5f + (WorldItem.Find(it) != null ? 0.4f : 0f) + (IsWorn(it) || IsOnBelt(it) ? 0.2f : 0f);
            Enqueue("拿在" + HandName(hand) + "：" + it.def.name, t, () => EquipHand(it, hand));
        }

        public void RequestPutOnBelt(Item it, int index)
        {
            if (it == null) return;
            if (index < 0) index = FreeBeltIndex();
            if (index < 0) { PrototypeHUD.Toast(HasBelt ? "腰带上没有空位了" : "没系腰带"); return; }
            int idx = index;
            Enqueue("挂到腰带：" + it.def.name, 0.6f + (WorldItem.Find(it) != null ? 0.4f : 0f), () => PutOnBelt(it, idx));
        }

        public void RequestToggleLight(Item it) { if (it != null) Enqueue((it.on ? "关闭 " : "打开 ") + it.def.name, 0.3f, () => ToggleLight(it)); }
        public void RequestReplaceBattery(Item it) { if (it != null) Enqueue("给" + it.def.name + "换电池", 2f, () => ReplaceBattery(it)); }

        /// <summary>把腰带上的东西抽到右手（右手原来的东西能挂就挂回腰带）。</summary>
        public void RequestDrawBelt(int index)
        {
            if (index < 0 || index >= belt.Length || belt[index] == null) return;
            var it = belt[index];
            Enqueue("从腰带抽出 " + it.def.name, 0.6f, () =>
            {
                if (belt[index] != it) return;
                var old = MainHand;
                belt[index] = null;
                EquipHand(it, it.def.handheld && it.def.isLight && GetSlot(EquipSlot.OffHand) == null ? EquipSlot.OffHand : EquipSlot.MainHand);
                if (old != null && old != it && old.def.beltable && belt[index] == null && carried.Contains(old)) { carried.Remove(old); belt[index] = old; NotifyChanged(); }
            });
        }

        string _outfitSig;

        void ApplyVisual()
        {
            var rig = GetComponentInChildren<Character3D>();
            if (rig == null) return;
            rig.topBulk = TopBulk;
            rig.bottomBulk = BottomBulk;
            var layers = new List<ClothingLayer>();
            var atts = new List<ClothingAttachment>();
            Outfit.Build(WearOrder(), layers, atts);
            string sig = Outfit.Signature(layers, atts);
            if (sig == _outfitSig) return;
            _outfitSig = sig;
            rig.SetOutfit(layers, atts);
        }

        /// <summary>从里到外的穿戴顺序：内衣 → 裤子 → 鞋 → 上衣 → 手套 → 围巾 → 其他配件。</summary>
        List<Item> WearOrder()
        {
            var l = new List<Item>();
            void S(EquipSlot s) { var it = GetSlot(s); if (it != null && !l.Contains(it)) l.Add(it); }
            S(EquipSlot.Undershirt); S(EquipSlot.Underpants);
            l.AddRange(bottomLayers);
            S(EquipSlot.Feet); S(EquipSlot.Shins);
            l.AddRange(topLayers);
            S(EquipSlot.Hands); S(EquipSlot.Neck);
            foreach (var kv in _slots) if (!l.Contains(kv.Value)) l.Add(kv.Value);
            return l;
        }

        // ================================================================== queries
        /// <summary>穿在身上的所有东西（每件只出现一次）。</summary>
        public List<Item> Worn()
        {
            var l = new List<Item>();
            foreach (var kv in _slots) if (!l.Contains(kv.Value)) l.Add(kv.Value);
            l.AddRange(topLayers);
            l.AddRange(bottomLayers);
            return l;
        }

        public bool IsWorn(Item it) => topLayers.Contains(it) || bottomLayers.Contains(it) || _slots.ContainsValue(it);

        IEnumerable<Item> Containers()
        {
            if (Bag != null) yield return Bag;
            if (WaistBag != null) yield return WaistBag;
            foreach (var c in carried) if (c.def.IsBag) yield return c;
        }

        public int Count(string id)
        {
            int n = 0;
            foreach (var i in carried) if (i.def.id == id) n += i.count;
            foreach (var c in Containers()) foreach (var i in c.contents) if (i.def.id == id) n += i.count;
            return n;
        }

        /// <summary>从身上和容器里拿走 n 个某种物品，返回实际拿到的数量。</summary>
        public int Take(string id, int n)
        {
            int got = 0;
            got += TakeFrom(carried, id, n - got);
            foreach (var c in new List<Item>(Containers())) { if (got >= n) break; got += TakeFrom(c.contents, id, n - got); }
            if (got > 0) NotifyChanged();
            return got;
        }

        static int TakeFrom(List<Item> list, string id, int n)
        {
            int got = 0;
            for (int i = list.Count - 1; i >= 0 && got < n; i--)
            {
                var it = list[i];
                if (it.def.id != id) continue;
                int t = Mathf.Min(it.count, n - got);
                it.count -= t; got += t;
                if (it.count <= 0) list.RemoveAt(i);
            }
            return got;
        }

        public List<WorldItem> Nearby()
        {
            var l = new List<WorldItem>();
            Vector2 p = transform.position;
            foreach (var w in WorldItem.All)
                if (w != null && w.level == Level && Vector2.Distance(w.transform.position, p) <= nearbyRange) l.Add(w);
            return l;
        }

        public WorldItem NearestPickup()
        {
            WorldItem best = null; float bd = pickupRange;
            Vector2 p = transform.position;
            foreach (var w in WorldItem.All)
            {
                if (w == null || w.level != Level) continue;
                float d = Vector2.Distance(w.transform.position, p);
                if (d < bd) { bd = d; best = w; }
            }
            return best;
        }

        // ================================================================== moving items
        /// <summary>把物品从它现在所在的地方拿出来（身上、容器、装备、地面）。</summary>
        public bool Remove(Item it)
        {
            if (it == null) return false;
            if (carried.Remove(it) || topLayers.Remove(it) || bottomLayers.Remove(it)) return true;
            for (int i = 0; i < belt.Length; i++) if (belt[i] == it) { belt[i] = null; return true; }
            bool found = false;
            foreach (var s in new List<EquipSlot>(_slots.Keys))
                if (_slots[s] == it) { _slots.Remove(s); found = true; }
            if (found) return true;
            foreach (var c in new List<Item>(Containers())) if (c.contents.Remove(it)) return true;
            var wi = WorldItem.Find(it);
            if (wi != null) { wi.Despawn(); return true; }
            return false;
        }

        void AddTo(List<Item> list, Item it)
        {
            if (it.def.Stackable)
                foreach (var o in list)
                    if (o != it && o.def == it.def && o.count < it.def.maxStack)
                    {
                        int t = Mathf.Min(it.def.maxStack - o.count, it.count);
                        o.count += t; it.count -= t;
                        if (it.count <= 0) return;
                    }
            list.Add(it);
        }

        public bool PickUp(Item it)
        {
            if (it == null || !Remove(it)) return false;
            AddTo(carried, it);
            PrototypeHUD.Toast("捡起了 " + it.DisplayName);
            NotifyChanged();
            return true;
        }

        /// <summary>放回身上（口袋）。</summary>
        public void MoveToCarried(Item it)
        {
            if (it == null || carried.Contains(it)) return;
            Remove(it);
            AddTo(carried, it);
            NotifyChanged();
        }

        public void Drop(Item it)
        {
            if (it == null) return;
            Remove(it);
            Vector2 p = (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.35f;
            WorldItem.Spawn(it, p, Level);
            NotifyChanged();
        }

        public void DropAll()
        {
            foreach (var it in Worn()) { Remove(it); WorldItem.Spawn(it, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f, Level); }
            foreach (var it in new List<Item>(carried)) { carried.Remove(it); WorldItem.Spawn(it, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f, Level); }
            for (int i = 0; i < belt.Length; i++) if (belt[i] != null) { WorldItem.Spawn(belt[i], (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f, Level); belt[i] = null; }
            NotifyChanged();
        }

        public bool PutInto(Item it, Item bag)
        {
            if (it == null || bag == null || !bag.def.IsBag || it == bag) return false;
            if (bag.contents.Contains(it)) return false;
            if (it.def.IsBag) { PrototypeHUD.Toast("背包不能放进背包里"); return false; }
            if (bag.ContentsWeight + it.Weight > bag.def.capacity + 0.001f) { PrototypeHUD.Toast(bag.def.name + " 装不下了"); return false; }
            Remove(it);
            AddTo(bag.contents, it);
            NotifyChanged();
            return true;
        }

        public bool Equip(Item it)
        {
            if (it == null || !it.def.Wearable) return false;
            var d = it.def;
            Remove(it);
            if (d.layer == WearLayer.Top) topLayers.Add(it);
            else if (d.layer == WearLayer.Bottom) bottomLayers.Add(it);
            else
            {
                foreach (var s in d.slots)
                    if (_slots.TryGetValue(s, out var other) && other != it)
                    {
                        foreach (var s2 in new List<EquipSlot>(_slots.Keys)) if (_slots[s2] == other) _slots.Remove(s2);
                        AddTo(carried, other);
                    }
                foreach (var s in d.slots) _slots[s] = it;
            }
            PrototypeHUD.Toast((d.category == ItemCategory.Weapon ? "装备了 " : "穿上了 ") + d.name);
            NotifyChanged();
            return true;
        }

        public void Unequip(Item it)
        {
            if (it == null || !(IsWorn(it) || IsOnBelt(it))) return;
            Remove(it);
            AddTo(carried, it);
            NotifyChanged();
        }

        /// <summary>调整衣物的内外顺序：delta = +1 往外一层，-1 往里一层。</summary>
        public void MoveLayer(Item it, int delta)
        {
            var list = topLayers.Contains(it) ? topLayers : bottomLayers.Contains(it) ? bottomLayers : null;
            if (list == null) return;
            int i = list.IndexOf(it), j = Mathf.Clamp(i + delta, 0, list.Count - 1);
            if (i == j) return;
            list.RemoveAt(i);
            list.Insert(j, it);
            NotifyChanged();
        }

        public bool Use(Item it)
        {
            if (it == null || it.def.use == UseEffect.None) return false;
            if (_body == null) _body = GetComponent<BodyStatus>();
            switch (it.def.use)
            {
                case UseEffect.Drink:
                case UseEffect.Eat:
                    _body?.Restore(it.def.useAmount);
                    PrototypeHUD.Toast((it.def.use == UseEffect.Drink ? "喝了 " : "吃了 ") + it.def.name);
                    break;
                case UseEffect.Bandage:
                    if (_body != null)
                    {
                        var p = _body.MostInjured();
                        _body.Heal(p, it.def.useAmount);
                        PrototypeHUD.Toast("包扎了伤口");
                    }
                    break;
                case UseEffect.Painkiller:
                    if (_body != null) for (int i = 0; i < BodyStatus.PartCount; i++) if ((BodyPart)i != BodyPart.Lungs) _body.Heal((BodyPart)i, it.def.useAmount);
                    PrototypeHUD.Toast("吃了止痛药");
                    break;
            }
            if (it.count > 1) it.count--;
            else Remove(it);
            NotifyChanged();
            return true;
        }

        /// <summary>双击 / 默认操作：地上的捡起，能穿的穿上（穿着的脱下），能用的使用。</summary>
        public void DefaultAction(Item it)
        {
            if (it == null) return;
            if (WorldItem.Find(it) != null) { PickUp(it); return; }
            if (IsWorn(it)) { Unequip(it); return; }
            if (it.def.Wearable) { Equip(it); return; }
            if (it.def.use != UseEffect.None) { Use(it); return; }
            if (!carried.Contains(it)) MoveToCarried(it);
        }

        // ================================================================== timed actions
        /// <summary>一个需要时间的动作（穿脱、捡起、放进背包……），头顶显示进度条。</summary>
        class TimedAction
        {
            public string label;
            public float duration, t;
            public Action done;
        }

        readonly Queue<TimedAction> _queue = new Queue<TimedAction>();
        TimedAction _current;

        public bool Busy => _current != null;
        public float Progress01 => _current == null ? 0f : Mathf.Clamp01(_current.t / Mathf.Max(0.01f, _current.duration));
        public string CurrentLabel => _current != null ? _current.label : "";
        public int QueuedCount => _queue.Count;

        public void Enqueue(string label, float duration, Action done)
        {
            _queue.Enqueue(new TimedAction { label = label, duration = Mathf.Max(0.1f, duration), done = done });
        }

        /// <summary>打断所有动作（移动、攻击、被抓住时）。</summary>
        public void CancelActions(string reason = null)
        {
            if (_current == null && _queue.Count == 0) return;
            _current = null;
            _queue.Clear();
            if (!string.IsNullOrEmpty(reason)) PrototypeHUD.Toast(reason);
        }

        void UpdateActions(float dt)
        {
            if (_current == null && _queue.Count > 0) _current = _queue.Dequeue();
            var rig = GetComponentInChildren<Character3D>();
            if (rig != null) rig.busy = Mathf.MoveTowards(rig.busy, _current != null ? 1f : 0f, dt * 6f);
            if (_current == null) return;
            _current.t += dt;
            if (_current.t < _current.duration) return;
            var a = _current;
            _current = null;
            a.done?.Invoke();
        }

        /// <summary>穿 / 脱一件东西要多久（秒）。</summary>
        float WearTime(Item it, bool on)
        {
            var d = it.def;
            float t;
            if (d.category == ItemCategory.Weapon) t = 0.5f;
            else if (d.layer == WearLayer.Top) t = 1.6f + d.bulk * 0.5f + (d.skirtTo > 0f ? 0.6f : 0f);
            else if (d.layer == WearLayer.Bottom) t = 2.2f + d.bulk * 0.5f;
            else if (d.slots != null && System.Array.IndexOf(d.slots, EquipSlot.Feet) >= 0) t = d.slots.Length > 1 ? 3.5f : 1.8f;
            else if (d.IsBag) t = 1.2f;
            else t = 1f + 0.4f * (d.slots?.Length ?? 1);
            return on ? t : t * 0.7f;
        }

        static float MoveTime(Item it) => 0.35f + Mathf.Min(1.2f, it.Weight * 0.15f);

        public void RequestPickUp(Item it)
        {
            if (it == null) return;
            Enqueue("捡起 " + it.def.name, 0.5f + Mathf.Min(1f, it.Weight * 0.1f), () =>
            {
                var wi = WorldItem.Find(it);
                if (wi == null || wi.level != Level || Vector2.Distance(wi.transform.position, transform.position) > nearbyRange + 0.3f) return;
                PickUp(it);
            });
        }

        public void RequestDrop(Item it)
        {
            if (it == null) return;
            float t = IsWorn(it) ? WearTime(it, false) + 0.3f : 0.4f;
            Enqueue((IsWorn(it) ? "脱下并丢掉 " : "丢下 ") + it.def.name, t, () => Drop(it));
        }

        public void RequestEquip(Item it)
        {
            if (it == null || !it.def.Wearable || IsWorn(it)) return;
            float t = WearTime(it, true);
            if (WorldItem.Find(it) != null) t += 0.5f;
            Enqueue((it.def.category == ItemCategory.Weapon ? "拿起 " : "穿上 ") + it.def.name, t, () => Equip(it));
        }

        public void RequestUnequip(Item it)
        {
            if (it == null || !(IsWorn(it) || IsOnBelt(it))) return;
            Enqueue((it.def.category == ItemCategory.Weapon ? "收起 " : "脱下 ") + it.def.name, WearTime(it, false), () => Unequip(it));
        }

        public void RequestPutInto(Item it, Item bag)
        {
            if (it == null || bag == null) return;
            float t = MoveTime(it) + (IsWorn(it) ? WearTime(it, false) : 0f) + (WorldItem.Find(it) != null ? 0.4f : 0f);
            Enqueue("放进" + bag.def.name + "：" + it.def.name, t, () => PutInto(it, bag));
        }

        public void RequestToCarried(Item it)
        {
            if (it == null || carried.Contains(it)) return;
            if (WorldItem.Find(it) != null) { RequestPickUp(it); return; }
            float t = MoveTime(it) + (IsWorn(it) ? WearTime(it, false) : 0f);
            Enqueue("拿出 " + it.def.name, t, () => MoveToCarried(it));
        }

        public void RequestUse(Item it)
        {
            if (it == null || it.def.use == UseEffect.None) return;
            float t = it.def.use switch { UseEffect.Drink => 1.5f, UseEffect.Eat => 2.5f, UseEffect.Bandage => 3f, _ => 1.2f };
            string verb = it.def.use switch { UseEffect.Drink => "喝 ", UseEffect.Eat => "吃 ", UseEffect.Bandage => "包扎：", _ => "使用 " };
            Enqueue(verb + it.def.name, t, () => Use(it));
        }

        /// <summary>把衣物插到第 index 层（0 = 最里层）。穿在里层要先把外面的脱了再穿，所以更慢。</summary>
        public void RequestInsertLayer(Item it, WearLayer layer, int index)
        {
            if (it == null || it.def.layer != layer) { if (it != null) PrototypeHUD.Toast(it.def.name + " 不能穿在这里"); return; }
            var list = layer == WearLayer.Top ? topLayers : bottomLayers;
            int outer = Mathf.Max(0, list.Count - index - (list.Contains(it) ? 1 : 0));
            float t = (list.Contains(it) ? WearTime(it, false) : 0f) + WearTime(it, true) + outer * 1.2f;
            Enqueue((list.Contains(it) ? "调整穿法：" : "穿上 ") + it.def.name, t, () => InsertLayer(it, layer, index));
        }

        public void RequestDefault(Item it)
        {
            if (it == null) return;
            if (WorldItem.Find(it) != null) { RequestPickUp(it); return; }
            if (IsWorn(it) || IsOnBelt(it)) { if (IsOnBelt(it) && it.def.handheld) RequestEquipHand(it, it.def.slots != null && it.def.slots.Length > 0 ? it.def.slots[0] : EquipSlot.MainHand); else RequestUnequip(it); return; }
            if (it.def.Wearable) { RequestEquip(it); return; }
            if (it.def.use != UseEffect.None) { RequestUse(it); return; }
            RequestToCarried(it);
        }

        void InsertLayer(Item it, WearLayer layer, int index)
        {
            var list = layer == WearLayer.Top ? topLayers : bottomLayers;
            int old = list.IndexOf(it);
            if (WorldItem.Find(it) == null && !IsWorn(it) && !carried.Contains(it) && old < 0)
            {
                bool inBag = false;
                foreach (var c in Containers()) if (c.contents.Contains(it)) inBag = true;
                if (!inBag) return;
            }
            Remove(it);
            if (old >= 0 && old < index) index--;
            list.Insert(Mathf.Clamp(index, 0, list.Count), it);
            NotifyChanged();
        }

        // ================================================================== protection
        /// <summary>被抓 / 被咬时这个部位被挡住的概率。</summary>
        public float BlockChance(BodyPart p, bool bite)
        {
            float pass = 1f;
            foreach (var it in Worn())
            {
                if (!Covers(it, p)) continue;
                float v = (bite ? it.def.bite : it.def.scratch) * Mathf.Clamp01(it.condition);
                pass *= 1f - Mathf.Clamp01(v);
            }
            return 1f - pass;
        }

        static bool Covers(Item it, BodyPart p)
        {
            if (it.def.covers == null) return false;
            foreach (var c in it.def.covers) if (c == p) return true;
            return false;
        }

        /// <summary>挡住攻击后，最外面那件覆盖该部位的装备被磨损。返回被磨损的装备。</summary>
        public Item Wear(BodyPart p, float amount)
        {
            Item target = null;
            foreach (var kv in _slots) if (Covers(kv.Value, p) && kv.Value.condition > 0f) { target = kv.Value; break; }
            if (target == null)
            {
                var layers = p == BodyPart.Torso || p.ToString().Contains("Arm") ? topLayers : bottomLayers;
                for (int i = layers.Count - 1; i >= 0; i--) if (Covers(layers[i], p) && layers[i].condition > 0f) { target = layers[i]; break; }
            }
            if (target != null)
            {
                target.condition = Mathf.Max(0f, target.condition - amount);
                if (target.condition <= 0f) PrototypeHUD.Toast(target.def.name + " 被撕破了");
                NotifyChanged();
            }
            return target;
        }

        // ================================================================== stats
        void Recalc()
        {
            float top = 0f, bottom = 0f, warmth = 0f, weight = 0f;
            foreach (var it in topLayers) top += it.def.bulk;
            foreach (var it in bottomLayers) bottom += it.def.bulk;
            var under = GetSlot(EquipSlot.Undershirt);
            if (under != null) top += under.def.bulk;
            foreach (var it in Worn())
            {
                warmth += it.def.warmth * Mathf.Lerp(0.4f, 1f, it.condition);
                bool inHand = GetSlot(EquipSlot.MainHand) == it || GetSlot(EquipSlot.OffHand) == it;
                weight += inHand ? it.Weight : it.def.weight * 0.5f + it.ContentsWeight * (1f - it.def.reduction);
            }
            foreach (var it in carried) weight += it.Weight;
            foreach (var it in belt) if (it != null) weight += it.Weight * 0.8f;
            TopBulk = top; BottomBulk = bottom; Warmth = warmth; TotalWeight = weight;

            float enc = weight / Mathf.Max(0.1f, CarryLimit);
            float overheat = Mathf.Max(0f, warmth - comfortWarmth);
            float topEx = Mathf.Max(0f, top - 1.5f), botEx = Mathf.Max(0f, bottom - 1.2f);
            SwingMul = 1f / (1f + 0.15f * topEx);
            StaminaMul = 1f + 0.12f * topEx + 0.08f * overheat + Mathf.Max(0f, enc - 1f) * 0.8f;
            RegenMul = 1f / (1f + 0.15f * overheat);
            MoveMul = 1f / (1f + 0.15f * botEx);
            TurnMul = 1f / (1f + 0.3f * botEx);
            NoiseMul = 1f + 0.25f * botEx;
            CanRun = bottom < 5f && enc < 1.5f;
            if (enc > 1f) MoveMul *= Mathf.Max(0.4f, 1f - 0.6f * (enc - 1f));

            Debuffs.Clear();
            if (overheat > 0f) Debuffs.Add(overheat > 4f ? "严重过热：体力恢复很慢" : "过热：体力恢复变慢");
            if (topEx > 0f) Debuffs.Add("上身臃肿：挥武器变慢、更容易累");
            if (botEx > 0f) Debuffs.Add("下身臃肿：走得慢、转身慢、脚步声大");
            if (enc > 1f) Debuffs.Add(enc >= 1.5f ? "严重超重：跑不动" : "超重：移动变慢");
            else if (!CanRun) Debuffs.Add("裤子穿太多：跑不动");
        }
    }
}
