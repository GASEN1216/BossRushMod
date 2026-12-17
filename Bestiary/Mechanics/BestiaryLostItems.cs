// ============================================================================
// BestiaryLostItems.cs - 偷东西（P11，词条 thief）的失物账：被摸走的那件现在在哪、最后怎么结
// ============================================================================
// 归 BestiaryRaid 所有（出击开、关跟着这一趟），习性层经 BestiaryEcology.Lost 调 Steal / ThiefGone，只活在内存里，不写存档。
// 状态机是纯判据 BestiaryMechanicJudge.LostStep（夹具 MechanicTests 逐格测）：每件失物只有两种结局——捡回或送回，各只进一次。
//   在小偷身上（Held）：小偷倒下 / 被收回 → 落在原地（官方 ItemExtensions.Drop 建拾取物）并标图钉「失物」；
//   撤离、切图、主角倒下 → 经官方 ItemUtilities.SendToPlayer 送回（先背包，满了进仓库），按类型与数量核一次到没到。
//   在地上（Ground）：主角捡起（物品回到某个背包 / 槽位里，或捡起时合进了同类那一堆）→ 捡回，摘图钉；撤离 / 切图 / 倒下 → 送回。
// 偷哪件：主角背包（CharacterItem.Inventory）里不是装备（带格子 / 槽位或武器、护甲、头盔、背包标签）、不是任务要的
//   （Quest / Special 标签或官方愿望单的任务需求）、不是粘手的（官方 Sticky）、格子没锁、价值（官方 GetTotalRawValue）
//   不超过群系档位 × 2000 的那些里按种子挑一件（口径照 GreedyMimicInventory.Eligible）。整件摸走（一堆就整堆）。
// 摸走时官方 Item.Detach 出包，物品移到主场景根下（同官方 Drop 的前两步），不挂在小偷身上——小偷被销毁时物品不跟着没。
// 官方切图先经 ModRaidSceneBridge 的 NotifySaveBeforeLoadScene 前缀归还，再收集角色与仓库快照。
// 官方事件：撤离 LevelManager.OnEvacuated 在存主角之前广播，SceneLoader.onStartedLoadingScene 是切图的后备入口，
//   只在有没结的失物时订阅（私有布尔防重复、委托缓存在字段），全结了、出击关闭时退订（BestiaryEcologyGuard D4 钉这两对）。
// 主角倒下：Patches/Combat/CharacterOnDeadPatch 的前缀一行转到 OnCharacterDead（官方 CharacterMainControl.OnDead 订在
//   Health.OnDeadEvent 上的时机早于 LevelManager 订主角倒下，所以在官方记遗体 DeadBodyManager.RecordDeath 之前送回）；不是主角 O(1) 返回。
// 宿主防崩（§4.7）：每一步各自 try/catch；送回没核上记一条 Debug.LogWarning（存档相关的关键路径）。
// 拾荒叼材料（2026-12-09）：BestiaryDrops.DropStack 落在地上的百兽志材料经 NoteDropped 记进一个 16 格的环（只存引用）；
//   拾荒成员翻到尸体跟前经 BestiaryEcology 调 Scoop 叼走 3 米内最近的一叠（像官方捡起那样只销毁拾取体），记一条 FromGround 账、
//   挂「叼着东西」图钉，最多同时 CarryCap 叠（给小偷留格）。这类账不走 LostStep：拾荒者倒下落在脚下、被收回或没了落回原处，
//   落地就结账并重新记进环；撤离、切图、主角倒下、出击关闭时销毁（地上的材料本来就带不走），从不送给主角、不提示。
// ============================================================================

using System;
#if BOSSRUSH_DEV
using System.Collections.Generic;
#endif
using Duckov.Scenes;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryLostItems : IDisposable
    {
        /// <summary>同一趟同时在外的失物最多几件（小偷一次只揣一件、偷完 20 秒冷却，四件够用）。</summary>
        internal const int Capacity = 4;
        /// <summary>拾荒家族同时最多叼着几叠（给小偷留格）。</summary>
        internal const int CarryCap = 2;
        /// <summary>地上的百兽志材料记最近几叠（环形，只存引用；读时剔掉被捡走 / 销毁 / 没有拾取体的）。</summary>
        internal const int GroundCapacity = 16;

        private sealed class Entry
        {
            internal Item Item;
            internal int TypeId, Count, Scene = -1, Pin;
            internal bool OwnPin, MissingAfterReturn;
            /// <summary>拾荒叼走的地上材料（不是主角的东西）：不走 LostStep，Origin 是叼走前躺的位置。</summary>
            internal bool FromGround;
            internal Vector3 Origin;
            internal BestiaryLostState State;
            internal CharacterMainControl Thief;
            internal Vector3 LastPos;

            internal void Clear()
            {
                Item = null;
                TypeId = Count = Pin = 0;
                Scene = -1;
                OwnPin = MissingAfterReturn = FromGround = false;
                Origin = Vector3.zero;
                State = BestiaryLostState.None;
                Thief = null;
                LastPos = Vector3.zero;
            }
        }

        private readonly Entry[] entries = new Entry[Capacity];
        private readonly Item[] ground = new Item[GroundCapacity];
        private int groundNext;
        private readonly BestiaryMapPins pins;
        private int open, playerScene = -1;
        private bool listening, disposed, closing, leaving, warned, sending;
        private Action<EvacuationInfo> evacHandler;
        private Action<SceneLoadingContext> loadingHandler;
        /// <summary>读数（F3 与全自动验收读回）：摸走、落地、捡回、送回、送回没核上的件数。</summary>
        private int stolen, dropped, recovered, returned, unverified;
        /// <summary>读数：拾荒叼走、叼着的落了地的叠数。</summary>
        private int scooped, carryDropped;
        /// <summary>最近一次「没结的全部送回」是因为什么（读数，F3 与全自动验收核撤离 / 切图 / 倒下走对了路）。</summary>
        private BestiaryLostEvent lastReturn = BestiaryLostEvent.ReturnCall;

        internal BestiaryLostItems(BestiaryMapPins pins)
        {
            this.pins = pins;
            for (int i = 0; i < entries.Length; i++) entries[i] = new Entry();
        }

        /// <summary>所有未结账目，含拾荒叼走的材料。</summary>
        internal int Open { get { return open; } }

        // ---------------- 摸走 ----------------

        /// <summary>
        /// 习性层调（小偷贴到主角身边、冷却过了）：从主角背包里挑一件能偷的整件摸走、标小偷、提示一句。返回失物格号，没偷成为 -1。
        /// </summary>
        internal int Steal(CharacterMainControl player, CharacterMainControl thief, int tier, int seed, int salt)
        {
            if (disposed || closing || leaving || sending || player == null || thief == null) return -1;
            int slot = FreeSlot();
            if (slot < 0) return -1;
            try
            {
                Inventory pack = player.CharacterItem != null ? player.CharacterItem.Inventory : null;
                if (pack == null) return -1;
                int cap = BestiaryMechanicRules.ThiefCap(tier);
                int count = 0;
                for (int i = 0; i < pack.Content.Count; i++) if (Stealable(pack, i, cap)) count++;
                int pick = BestiaryMechanicJudge.PickSteal(count, seed, salt);
                if (pick < 0) return -1;
                Item item = null;
                for (int i = 0, k = 0; i < pack.Content.Count; i++)
                {
                    if (!Stealable(pack, i, cap)) continue;
                    if (k++ == pick) { item = pack.Content[i]; break; }
                }
                if (item == null) return -1;
                int amount = item.Stackable ? item.StackCount : 1;
                int typeId = item.TypeID;
                Vector3 position = thief.transform.position;
                sending = true;
                try { item.Detach(); }
                catch (Exception ex) { WarnOnce("摘下失物", ex); }
                finally { sending = false; }
                if (item == null || item.IsBeingDestroyed || HasInventoryOwner(item)) return -1;
                Entry e = entries[slot];
                e.Clear();
                e.Item = item;
                e.TypeId = typeId;
                e.Count = amount;
                e.State = BestiaryLostState.Held;
                e.Thief = thief;
                e.LastPos = position;
                e.Scene = playerScene;
                open++;
                stolen++;
                Listen();
                try
                {
                    item.transform.SetParent(null);
                    Scene? main = MultiSceneCore.MainScene;
                    if (main.HasValue) SceneManager.MoveGameObjectToScene(item.gameObject, main.Value);
                }
                catch (Exception ex) { WarnOnce("移动失物", ex); }
                // 稀有小偷本来就挂着家族图钉：不另挂，也不归这里摘。
                try
                {
                    if (!pins.HasOn(thief))
                    {
                        e.Pin = pins.PinOn(thief, playerScene, BestiaryLocalization.PinThief, BestiaryPinStyle.Rare);
                        e.OwnPin = e.Pin != 0;
                    }
                }
                catch (Exception ex) { WarnOnce("标记小偷", ex); }
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "失物摸走 type=" + e.TypeId + ",count=" + amount
                    + ",instance=" + item.GetInstanceID() + ",slot=" + slot);
                Notice(BestiaryLocalization.NoticeStolen);
                return slot;
            }
            catch (Exception ex)
            {
                WarnOnce("摸走", ex);
                return Holding(slot, thief) ? slot : -1;
            }
        }

        /// <summary>这件能不能被摸走（口径照 GreedyMimicInventory.Eligible；判据 BestiaryMechanicJudge.CanSteal）。</summary>
        private static bool Stealable(Inventory pack, int index, int cap)
        {
            Item item = pack.Content[index];
            if (item == null || item.IsBeingDestroyed || item.InInventory != pack || pack.IsIndexLocked(index)) return false;
            bool equipment = item.Inventory != null || (item.Slots != null && item.Slots.Count > 0)
                || item.Tags.Contains("Weapon") || item.Tags.Contains("Gun") || item.Tags.Contains("Helmat")
                || item.Tags.Contains("Armor") || item.Tags.Contains("Backpack");
            bool quest = item.Tags.Contains("Quest") || item.Tags.Contains("Special") || ItemWishlist.GetWishlistInfo(item.TypeID).isQuestRequired;
            return BestiaryMechanicJudge.CanSteal(item.GetTotalRawValue(), cap, equipment, quest, item.Sticky);
        }

        /// <summary>这只小偷身上还揣着这一格的失物没有（格子可能已经结了、又被别的小偷用上）。</summary>
        internal bool Holding(int slot, CharacterMainControl thief, bool fromGround = false)
        {
            if (slot < 0 || slot >= entries.Length || thief == null) return false;
            Entry e = entries[slot];
            return e.State == BestiaryLostState.Held && e.FromGround == fromGround && ReferenceEquals(e.Thief, thief);
        }

        // ---------------- 拾荒叼走地上的材料（2026-12-09） ----------------

        /// <summary>
        /// BestiaryDrops.DropStack 落地分支调：百兽志材料记进本趟的地上环。没有出击、不是材料的直接返回。
        /// 绝不抛：调用方的 catch 会把这一叠当成没丢出去而销毁。
        /// </summary>
        internal static void NoteDropped(Item item)
        {
            try
            {
                if (item == null || BestiaryItemCatalog.KindOf(item.TypeID) != BestiaryItemKind.Material) return;
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                BestiaryRaid raid = module != null ? module.Raid : null;
                BestiaryLostItems lost = raid != null ? raid.LostItems : null;
                if (lost != null) lost.NoteGround(item);
            }
            catch (Exception) { /* 宿主防崩：记不上就不会被叼，材料照样躺在地上 */ }
        }

        private void NoteGround(Item item)
        {
            if (disposed || closing || leaving || item == null) return;
            ground[groundNext] = item;
            groundNext = (groundNext + 1) % ground.Length;
        }

        /// <summary>
        /// 习性层调（拾荒成员翻到尸体跟前）：叼走 at 周围 radius 米内最近、还躺在地上的一叠材料。照官方捡起只销毁拾取体
        /// （官方 Drop 把物品本身放在主场景根下），记一条 FromGround 账、挂「叼着东西」图钉、播摸走特效（不计进小偷那项）；不提示。
        /// 返回账格号，没叼成为 -1。
        /// </summary>
        internal int Scoop(CharacterMainControl carrier, Vector3 at, float radius)
        {
            if (disposed || closing || leaving || sending || carrier == null || CarriedCount() >= CarryCap) return -1;
            int slot = FreeSlot();
            if (slot < 0) return -1;
            try
            {
                int pick = -1;
                float best = radius * radius;
                Vector3 origin = Vector3.zero;
                for (int i = 0; i < ground.Length; i++)
                {
                    Item it = ground[i];
                    if (it == null) continue;
                    ItemAgent agent = it.IsBeingDestroyed || HasInventoryOwner(it) || it.AgentUtilities == null ? null : it.AgentUtilities.ActiveAgent;
                    if (agent == null) { ground[i] = null; continue; }
                    Vector3 p = agent.transform.position;
                    float d2 = (p - at).sqrMagnitude;
                    if (d2 > best) continue;
                    best = d2;
                    pick = i;
                    origin = p;
                }
                if (pick < 0) return -1;
                Item item = ground[pick];
                ground[pick] = null;
                item.AgentUtilities.ReleaseActiveAgent();
                if (item == null || item.IsBeingDestroyed || HasInventoryOwner(item)) return -1;
                Entry e = entries[slot];
                e.Clear();
                e.Item = item;
                e.TypeId = item.TypeID;
                e.Count = item.Stackable ? item.StackCount : 1;
                e.State = BestiaryLostState.Held;
                e.Thief = carrier;
                e.LastPos = carrier.transform.position;
                e.Scene = playerScene;
                e.FromGround = true;
                e.Origin = origin;
                open++;
                scooped++;
                Listen();
                try
                {
                    if (!pins.HasOn(carrier))
                    {
                        e.Pin = pins.PinOn(carrier, playerScene, BestiaryLocalization.PinCarrying, BestiaryPinStyle.Other);
                        e.OwnPin = e.Pin != 0;
                    }
                }
                catch (Exception ex) { WarnOnce("标记拾荒", ex); }
                BestiaryFxThiefBundle.Steal(origin + Vector3.up * 0.3f, carrier.transform, false);
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "拾荒叼走 type=" + e.TypeId + ",count=" + e.Count + ",slot=" + slot);
                return slot;
            }
            catch (Exception ex)
            {
                WarnOnce("叼走", ex);
                return Carrying(slot, carrier) ? slot : -1;
            }
        }

        /// <summary>这只拾荒成员还叼着这一格的材料没有（格子可能已经结了、又被别人用上）。</summary>
        internal bool Carrying(int slot, CharacterMainControl carrier)
        {
            return Holding(slot, carrier, fromGround: true);
        }

        /// <summary>习性层调（拾荒成员倒下 killed=true、被收回或注销 false）：叼着的那叠落在它脚下 / 落回原处。不是它叼着的什么都不做。</summary>
        internal void CarrierGone(int slot, CharacterMainControl carrier, Vector3 at, bool killed)
        {
            ReleaseHeld(slot, carrier, at, killed, fromGround: true);
        }

        private int CarriedCount()
        {
            int n = 0;
            for (int i = 0; i < entries.Length; i++) if (entries[i].FromGround && entries[i].State == BestiaryLostState.Held) n++;
            return n;
        }

        /// <summary>
        /// 叼着的那叠怎么结：拾荒者倒下落在它脚下（LastPos），被收回或没了落回原处（Origin），落地后结账、重新记进地上环；
        /// 撤离、切图、主角倒下、出击关闭时销毁。地上的材料不归主角，从不送回。
        /// </summary>
        private void CarryStep(Entry e, BestiaryLostEvent ev)
        {
            if (e.State != BestiaryLostState.Held) return;
            Item item = e.Item;
            UnpinOwn(e);
            bool land = (ev == BestiaryLostEvent.ThiefDown || ev == BestiaryLostEvent.ThiefRecalled) && !leaving && !closing;
            bool landed = false;
            if (item != null && !item.IsBeingDestroyed && !HasInventoryOwner(item))
            {
                if (land)
                {
                    try
                    {
                        Vector3 at = ev == BestiaryLostEvent.ThiefDown ? e.LastPos : e.Origin;
                        landed = item.Drop(at + Vector3.up * 0.4f, true, Vector3.forward, 360f) != null;
                        if (landed) carryDropped++;
                    }
                    catch (Exception ex) { WarnOnce("放下叼着的材料", ex); }
                }
                if (!landed && item != null && !item.IsBeingDestroyed && (item.AgentUtilities == null || item.AgentUtilities.ActiveAgent == null))
                    SkyIslandInventoryTransaction.DestroyUnowned(item);
            }
            e.State = BestiaryLostState.None;
            Close(e);
            if (landed) NoteGround(item);
            if (open == 0) Unlisten();
        }

        // ---------------- 小偷倒下 / 被收回 ----------------

        /// <summary>习性层调（小偷倒下 killed=true、被收回或注销 false）：它揣着的那件落在 at，标图钉。不是它揣着的什么都不做。</summary>
        internal void ThiefGone(int slot, CharacterMainControl thief, Vector3 at, bool killed)
        {
            ReleaseHeld(slot, thief, at, killed, fromGround: false);
        }

        private void ReleaseHeld(int slot, CharacterMainControl holder, Vector3 at, bool killed, bool fromGround)
        {
            if (disposed || !Holding(slot, holder, fromGround)) return;
            Entry e = entries[slot];
            e.LastPos = at;
            Step(e, killed ? BestiaryLostEvent.ThiefDown : BestiaryLostEvent.ThiefRecalled);
        }

        // ---------------- 每秒 ----------------

        /// <summary>BestiaryRaid.Tick 每秒调：记主角所在子场景；小偷没了（没经回调）按最后位置落地；地上的被捡走了就结。没有在外的 O(1)。</summary>
        internal void Tick(int scene)
        {
            playerScene = scene;
            if (open == 0 || disposed || sending) return;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                try
                {
                    if (e.State == BestiaryLostState.Held)
                    {
                        if (e.Thief == null) Step(e, BestiaryLostEvent.ThiefRecalled);
                        else e.LastPos = e.Thief.transform.position;
                    }
                    else if (e.State == BestiaryLostState.Ground && PickedUp(e))
                        Step(e, BestiaryLostEvent.PickedUp);
                }
                catch (Exception ex) { WarnOnce("失物每秒", ex); }
            }
            if (open == 0) Unlisten();
        }

        /// <summary>地上的那件被捡走了：回到了某个背包 / 槽位，或捡起时合进同类那一堆（原件销毁）。</summary>
        private static bool PickedUp(Entry e)
        {
            Item item = e.Item;
            return HasInventoryOwner(item) || (!e.MissingAfterReturn && (item == null || item.IsBeingDestroyed));
        }

        private static bool HasInventoryOwner(Item item)
        {
            return item != null && (item.InInventory != null || item.PluggedIntoSlot != null);
        }

        // ---------------- 送回 ----------------

        /// <summary>结清没送回的失物。已经捡回的就地结账，交付失败的留在账上供重试。</summary>
        internal bool ReturnAll(BestiaryLostEvent cause)
        {
            if (sending) return false;
            if (open == 0) { Unlisten(); return true; }
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                if (e.State != BestiaryLostState.Held && e.State != BestiaryLostState.Ground) continue;
                try
                {
                    // Dev 主动归还只处理主角失物。离场时清掉材料也不能改写失物的归还原因。
                    if (e.FromGround && cause == BestiaryLostEvent.ReturnCall && !closing) continue;
                    if (!e.FromGround) lastReturn = cause;
                    // 拾取可能刚刚发生，还没轮到 Tick。已入包的原件不能再次交给官方合堆。
                    Step(e, e.State == BestiaryLostState.Ground && PickedUp(e) ? BestiaryLostEvent.PickedUp : cause);
                }
                catch (Exception ex) { WarnOnce("送回", ex); }
            }
            if (open == 0) Unlisten();
            return open == 0;
        }

        /// <summary>CharacterOnDeadPatch 前缀调：主角倒下时在官方记遗体之前送回。不是主角、没有出击、没有在外的都 O(1) 返回。</summary>
        internal static void OnCharacterDead(CharacterMainControl c)
        {
            try
            {
                if (c == null || !c.IsMainCharacter) return;
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                BestiaryRaid raid = module != null ? module.Raid : null;
                BestiaryLostItems lost = raid != null ? raid.LostItems : null;
                if (lost != null && lost.open > 0) lost.ReturnAll(BestiaryLostEvent.PlayerDead);
            }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "主角倒下时送回失物失败：" + e.Message); }
        }

        /// <summary>在官方快照之前结清当前关卡的失物，旧角色卸载后同一份库存才能被新角色读回。</summary>
        internal static void OnBeforeSceneSave(LevelManager level)
        {
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                BestiaryRaid raid = module != null ? module.Raid : null;
                if (level == null || level != LevelManager.Instance || raid == null || raid.Level != level) return;
                raid.LostItems.ReturnForDeparture(BestiaryLostEvent.SceneChange);
            }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "切图保存前送回失物失败：" + e.Message); }
        }

        private void ReturnForDeparture(BestiaryLostEvent cause)
        {
            leaving = true;
            ReturnAll(cause);
        }

        // ---------------- 状态机一步 ----------------

        private void Step(Entry e, BestiaryLostEvent ev)
        {
            BestiaryLostState next;
            // 拾荒叼走的地上材料不走失物状态机（LostStep 与它的夹具只管从主角包里摸走的）。
            if (e.FromGround) { CarryStep(e, ev); return; }
            BestiaryLostAction act = BestiaryMechanicJudge.LostStep(e.State, ev, out next);
            switch (act)
            {
                case BestiaryLostAction.Drop:
                    e.State = next;
                    if (!DropAt(e)) Step(e, BestiaryLostEvent.ReturnCall);
                    break;
                case BestiaryLostAction.SendBack:
                    if (!SendBack(e)) break;
                    e.State = next;
                    returned++;
                    UnpinOwn(e);
                    Close(e);
                    break;
                case BestiaryLostAction.Settle:
                    e.State = next;
                    UnpinOwn(e);
                    recovered++;
                    Close(e);
                    break;
            }
        }

        private bool DropAt(Entry e)
        {
            UnpinOwn(e);
            Item item = e.Item;
            if (item == null || item.IsBeingDestroyed) return false;
            try
            {
                item.Drop(e.LastPos + Vector3.up * 0.4f, true, Vector3.forward, 360f);
                e.Pin = pins.PinAt(e.LastPos, e.Scene, BestiaryLocalization.PinLostItem, BestiaryPinStyle.Rare);
                e.OwnPin = e.Pin != 0;
                e.Thief = null;
                dropped++;
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("落地", ex);
                return false;
            }
        }

        /// <summary>经官方 SendToPlayer 送回（先插槽 / 背包，满了进仓库），以实际归属或收据确认交付。</summary>
        private bool SendBack(Entry e)
        {
            if (sending) return false;
            Item item = e.Item;
            if (HasInventoryOwner(item)) return true;
            if (item == null || item.IsBeingDestroyed) return false;
            sending = true;
            bool ok = false;
            try
            {
                if (!TrimRemainder(item, e.Count)) return false;
                int instanceId = item.GetInstanceID();
                // 玩家拾取时可能已吸收了部分堆叠，归还这一次实际剩下的数量。
                int remaining = item.Stackable ? item.StackCount : 1;
                if (item.AgentUtilities != null && item.AgentUtilities.ActiveAgent != null) item.AgentUtilities.ReleaseActiveAgent();
                int before = CountOwned(e.TypeId);
                try
                {
                    if (!HasInventoryOwner(item)) ItemUtilities.SendToPlayer(item, false, true);
                }
                catch (Exception ex) { WarnOnce("送回", ex); }
                // 官方先变更库存，再通知监听方。即便通知抛错，也要读回交付结果，避免重复归还。
                bool owned = HasInventoryOwner(item) || SkyIslandInventoryTransaction.HasBufferReceipt(instanceId, e.TypeId);
                int received = CountOwned(e.TypeId) - before;
                if (!owned && received > 0)
                {
                    // 官方 Combine 先加目标、后减来源。中间的库存通知可能抛出，重试前要扣掉已收的那份。
                    e.Count = Math.Max(0, remaining - received);
                    if (!TrimRemainder(item, e.Count)) return false;
                }
                ok = owned || received >= remaining;
                if (!ok && (leaving || closing) && item != null && !item.IsBeingDestroyed)
                {
                    // 关卡即将释放。只把核过的剩余原件交给官方待领取缓冲，并读回同实例收据。
                    try { PlayerStorage.Push(item, true); }
                    catch (Exception ex) { WarnOnce("关闭时交仓库", ex); }
                    owned = SkyIslandInventoryTransaction.HasBufferReceipt(instanceId, e.TypeId);
                    ok = owned || HasInventoryOwner(item);
                }
                // 官方先登记缓冲，再销毁来源。通知中途抛错时，收据对应的无主原件不能再供拾取。
                if (owned && item != null && !HasInventoryOwner(item))
                    SkyIslandInventoryTransaction.DestroyUnowned(item);
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "失物归还 type=" + e.TypeId + ",count=" + remaining + ",instance=" + instanceId
                    + ",destination=" + (item != null && item.PluggedIntoSlot != null ? "equipped"
                        : item != null && item.InInventory != null ? (item.InInventory == PlayerStorage.Inventory ? "storage" : "inventory")
                        : owned ? "buffer" : "merge") + ",delta=" + received + ",verified=" + ok);
            }
            catch (Exception ex) { WarnOnce("核对送回", ex); }
            finally { sending = false; }
            if (!ok)
            {
                // 归还中消失且没有收据，下一次不能再把这次消失解释为玩家拾取。
                e.MissingAfterReturn = item == null || item.IsBeingDestroyed;
                unverified++;
                Debug.LogWarning(BestiaryData.LogPrefix + "失物送回没核上：类型 " + e.TypeId + " × " + e.Count);
                // 普通归还失败时恢复原拾取体；出击关闭时，仍在小偷身上的原件也要留在现场可拾取。
                if ((e.State == BestiaryLostState.Ground || closing) && item != null && !item.IsBeingDestroyed
                    && !SkyIslandInventoryTransaction.HasOwner(item))
                {
                    try
                    {
                        item.Drop(e.LastPos + Vector3.up * 0.4f, true, Vector3.forward, 360f);
                        if (e.State == BestiaryLostState.Held)
                        {
                            e.State = BestiaryLostState.Ground;
                            e.Thief = null;
                            dropped++;
                        }
                    }
                    catch (Exception ex) { WarnOnce("恢复失物拾取", ex); }
                }
            }
            return ok;
        }

        private bool TrimRemainder(Item item, int count)
        {
            if (item == null || item.IsBeingDestroyed || !item.Stackable || item.StackCount <= count) return true;
            try { item.StackCount = count; }
            catch (Exception ex) { WarnOnce("核对剩余数量", ex); }
            if (item == null || item.IsBeingDestroyed) return true;
            if (item.StackCount > count) return false;
            if (count == 0) SkyIslandInventoryTransaction.DestroyUnowned(item);
            return true;
        }

        /// <summary>统计主角背包与仓库中这一类型的数量，核对两个官方合堆去向。</summary>
        private static int CountOwned(int typeId)
        {
            LevelManager level = LevelManager.Instance;
            CharacterMainControl main = level != null ? level.MainCharacter : null;
            Inventory pack = main != null && main.CharacterItem != null ? main.CharacterItem.Inventory : null;
            return CountIn(pack, typeId) + CountIn(PlayerStorage.Inventory, typeId);
        }

        private static int CountIn(Inventory pack, int typeId)
        {
            if (pack == null) return 0;
            int n = 0;
            for (int i = 0; i < pack.Content.Count; i++)
            {
                Item it = pack.Content[i];
                if (it != null && !it.IsBeingDestroyed && it.TypeID == typeId) n += it.Stackable ? it.StackCount : 1;
            }
            return n;
        }

        private void UnpinOwn(Entry e)
        {
            try { if (e.OwnPin) pins.Remove(e.Pin); }
            catch (Exception ex) { WarnOnce("移除图钉", ex); }
            e.Pin = 0;
            e.OwnPin = false;
        }

        /// <summary>结了：放掉引用，格子空出来（状态留着「已结」直到格子被再用）。</summary>
        private void Close(Entry e)
        {
            e.Item = null;
            e.Thief = null;
            if (open > 0) open--;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].State == BestiaryLostState.None || BestiaryMechanicJudge.LostSettled(entries[i].State)) return i;
            return -1;
        }

        // ---------------- 官方事件（只在有没结的失物时订阅） ----------------

        private void Listen()
        {
            if (listening || disposed) return;
            if (evacHandler == null) evacHandler = Evacuated;
            if (loadingHandler == null) loadingHandler = LoadingScene;
            LevelManager.OnEvacuated += evacHandler;
            SceneLoader.onStartedLoadingScene += loadingHandler;
            listening = true;
        }

        private void Unlisten()
        {
            if (!listening) return;
            listening = false;
            LevelManager.OnEvacuated -= evacHandler;
            SceneLoader.onStartedLoadingScene -= loadingHandler;
        }

        private void Evacuated(EvacuationInfo info)
        {
            try { ReturnForDeparture(BestiaryLostEvent.Evacuated); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "撤离时送回失物失败：" + e.Message); }
        }

        private void LoadingScene(SceneLoadingContext context)
        {
            try { ReturnForDeparture(BestiaryLostEvent.SceneChange); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "切图时送回失物失败：" + e.Message); }
        }

        /// <summary>出击关闭：没结的兜底送回（正常早在撤离 / 切图 / 倒下时结了），退订，清引用。幂等。</summary>
        public void Dispose()
        {
            if (disposed || closing || sending) return;
            closing = true;
            try { ReturnAll(BestiaryLostEvent.ReturnCall); }
            catch (Exception e) { WarnOnce("关闭", e); }
            disposed = true;
            Unlisten();
            if (open > 0)
                Debug.LogWarning(BestiaryData.LogPrefix + "出击关闭仍有 " + open + " 件失物未确认交付");
        }

        private static void Notice(string key)
        {
            try { Duckov.UI.NotificationText.Push(LocalizationHelper.GetLocalizedText(key)); }
            catch (Exception) { /* 宿主防崩：提示条不在时不提示 */ }
        }

        private void WarnOnce(string where, Exception e)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "失物（" + where + "）：" + e.Message);
        }

#if BOSSRUSH_DEV
        /// <summary>只读（全自动验收 assert:lost_*）：摸走、落地、捡回、送回、送回没核上的件数，还有几件在外、订没订官方事件。</summary>
        internal string DevDescribe()
        {
            return "stolen=" + stolen + ",dropped=" + dropped + ",recovered=" + recovered + ",returned=" + returned
                + ",unverified=" + unverified + ",open=" + open + ",listening=" + listening + ",last_return=" + lastReturn
                + ",scooped=" + scooped + ",carry_dropped=" + carryDropped + ",stolen_open=" + DevOpenStolen;
        }

        internal int DevOpenStolen { get { return open - CarriedCount(); } }
        internal bool DevTheftBalanced { get { return stolen == recovered + returned + DevOpenStolen; } }
        internal int DevStolen { get { return stolen; } }
        internal int DevScooped { get { return scooped; } }
        internal int DevCarryDropped { get { return carryDropped; } }
        internal int DevDropped { get { return dropped; } }
        internal int DevRecovered { get { return recovered; } }
        internal int DevReturned { get { return returned; } }
        internal int DevUnverified { get { return unverified; } }
        internal bool DevListening { get { return listening; } }
        internal BestiaryLostEvent DevLastReturn { get { return lastReturn; } }

        /// <summary>全自动验收：第一件处在 state 的失物（格号；位置、图钉、物品）。没有返回 -1。</summary>
        internal int DevFind(BestiaryLostState state, out Vector3 at, out int pin, out Item item)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                if (e.State != state || e.FromGround) continue;
                at = e.LastPos;
                pin = e.Pin;
                item = e.Item;
                return i;
            }
            at = Vector3.zero;
            pin = 0;
            item = null;
            return -1;
        }

        /// <summary>验收取样时仍在外的实物。部分合堆按剩余数量，已入包但尚未轮到 Tick 结账的实例由背包计数。</summary>
        internal Dictionary<int, int> DevOutstandingCounts()
        {
            var counts = new Dictionary<int, int>();
            foreach (Entry e in entries)
            {
                if (e.State != BestiaryLostState.Held && e.State != BestiaryLostState.Ground || e.FromGround) continue;
                Item item = e.Item;
                if (item == null || item.IsBeingDestroyed || HasInventoryOwner(item)) continue;
                int previous;
                counts.TryGetValue(e.TypeId, out previous);
                counts[e.TypeId] = previous + (item.Stackable ? item.StackCount : 1);
            }
            return counts;
        }

        /// <summary>全自动验收「送回」：照撤离同一条路把没结的全送回（只改这一趟的内存与主角背包，不写存档）。</summary>
        internal void DevReturnAll() { ReturnAll(BestiaryLostEvent.ReturnCall); }

        /// <summary>只读（全自动验收 p11_thief_bait）：主角背包里按生产口径（Stealable）能被摸走的件数与其中 typeId 这一类的件数。</summary>
        internal static int DevStealable(CharacterMainControl player, int tier, int typeId, out int ofType)
        {
            ofType = 0;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) return -1;
            int cap = BestiaryMechanicRules.ThiefCap(tier), count = 0;
            for (int i = 0; i < pack.Content.Count; i++)
            {
                if (!Stealable(pack, i, cap)) continue;
                count++;
                if (pack.Content[i].TypeID == typeId) ofType++;
            }
            return count;
        }
#endif
    }
}
