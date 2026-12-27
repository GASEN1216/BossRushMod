// ============================================================================
// ZombieModeEntryDebt.cs - 丧尸模式入场回滚的「欠玩家」账本（CR-2026-09-11-019）
// ============================================================================
// 为什么需要它：
//   入场时先扣尸潮邀请函、再扣现金，任一后续步骤失败就要把两样都退回去。
//   但退款发生在**切图途中**：`EconomyManager.Instance` 是场景里的 MonoBehaviour，
//   卸场景那一刻它已经被销毁，`EconomyManager.Add` 会返回 false（反编译源
//   `Duckov/Economy/EconomyManager.cs`：`Instance == null` 时直接 `return false`）。
//   邀请函那边同理：`ItemAssetsCollection.InstantiateSync` 在资源未就绪时返回 null。
//   修复前这两处都把返回值丢掉、还在 `finally` 里清掉事务状态，于是玩家花掉的
//   入场费和邀请函**永久蒸发**，而且没有任何地方记得欠了他。
//
// 原欠账键仍按槽位使用 long / int。支付前核对账本可写，支付后先采集资产快照、
// 再登记已交付回执、最后扣减旧键。销账失败或写后回读失败只重试账务，不再发钱物。
// 暂时读不到旧账时，在内存中按暂扣前核验过的存档身份保留增量，绝不按空账覆盖。
// 何时结账：
//   1. 官方 `EconomyManager.OnEconomyManagerLoaded`（`Awake` 与切换存档文件时都会触发，
//      此刻 `Instance` 已经赋值）——这是「经济回来了」最准确的信号；
//   2. 官方 `LevelManager.OnAfterLevelInitialized`，补偿经济 Awake 早于角色/仓库就绪的时序；
//   3. 每次准备进丧尸模式之前顺手结一次，保证老欠账不会一直挂着。
//   邀请函必须有入包、入仓、Buffer 或有效可拾取落地物回执；仅实例化成功不销账。
//
// 由 tests/ZombieModeEntryDebtGuard.py 守卫。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using Saves;

namespace BossRush
{
    /// <summary>入场回滚欠下的现金与邀请函。兼容旧档的两个原始欠账键。</summary>
    internal static class ZombieModeEntryDebt
    {
        /// <summary>欠玩家的现金总额（long）。</summary>
        internal const string CashKey = "BossRush_ZombieMode_RefundDebt_Cash";

        /// <summary>欠玩家的尸潮邀请函张数（int）。</summary>
        internal const string InvitationKey = "BossRush_ZombieMode_RefundDebt_Invitations";

        private const string LogPrefix = "[ZombieMode] ";

        /// <summary>幂等订阅标志（AGENTS 4.6：静态事件必须防重复订阅并成对退订）。</summary>
        private static bool subscribed;

        #region 订阅

        /// <summary>订阅官方经济加载与关卡就绪事件。幂等；由 ZombieMode 运行时模块的启动路径调用。</summary>
        internal static void Attach()
        {
            if (subscribed) return;
            try
            {
                EconomyManager.OnEconomyManagerLoaded += OnEconomyLoaded;
                LevelManager.OnAfterLevelInitialized += OnLevelReady;
                SavesSystem.OnCollectSaveData += FlushPending;
                SavesSystem.OnSetFile += ForgetCurrentOwner;
                subscribed = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 欠账账本订阅失败: " + e.Message);
            }
        }

        /// <summary>退订。幂等；由运行时模块销毁路径调用。</summary>
        internal static void Detach()
        {
            if (!subscribed) return;
            try
            {
                EconomyManager.OnEconomyManagerLoaded -= OnEconomyLoaded;
                LevelManager.OnAfterLevelInitialized -= OnLevelReady;
                SavesSystem.OnCollectSaveData -= FlushPending;
                SavesSystem.OnSetFile -= ForgetCurrentOwner;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 欠账账本退订失败: " + e.Message);
            }
            finally
            {
                subscribed = false;
            }
        }

        /// <summary>命名方法，不用 lambda：lambda 退订退不掉（AGENTS 4.6）。</summary>
        private static void OnEconomyLoaded()
        {
            TrySettleAll();
        }

        private static void OnLevelReady()
        {
            // 经济 Awake 时角色和仓库可能尚未加载；关卡就绪后再补一次。
            TrySettleAll();
        }

        #endregion

        #region 分槽欠账与回执

        internal const string OwnerKey = "BossRush_ZombieMode_RefundDebt_Owner_v1";
        internal const string CashReceiptKey = "BossRush_ZombieMode_RefundDebt_CashReceipt_v1";
        internal const string InvitationReceiptKey = "BossRush_ZombieMode_RefundDebt_InvitationReceipt_v1";

        private static readonly Account Cash = new Account(true);
        private static readonly Account Invitations = new Account(false);
        private static string currentOwner;
        private static int currentSlot = -1;

        // 每次真正读写都核对 GUID。删档新建即使槽号相同也不能继承内存中的旧义务。
        internal static string PrepareOwner()
        {
            try
            {
                if (SavesSystem.CurrentSlot < 0 || SavesSystem.IsSaving) return null;
                if (!SavesSystem.KeyExisits(OwnerKey))
                {
                    string created = Guid.NewGuid().ToString("N");
                    SavesSystem.Save(OwnerKey, created);
                    if (SavesSystem.Load<string>(OwnerKey) != created) return null;
                }
                return ReadOwner();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 退款凭据不可用: " + e.Message);
                return null;
            }
        }

        private static string ReadOwner()
        {
            string id = SavesSystem.Load<string>(OwnerKey);
            Guid parsed;
            if (!Guid.TryParseExact(id, "N", out parsed)) return null;
            currentSlot = SavesSystem.CurrentSlot;
            currentOwner = currentSlot + "/" + id;
            return currentOwner;
        }

        private static void ForgetCurrentOwner()
        {
            currentSlot = -1;
            currentOwner = null;
        }

        private static void FlushPending()
        {
            Cash.FlushPending();
            Invitations.FlushPending();
        }

        // 同一笔写入可能先改缓存、再在回读时失败。保存目标值和本次增量，
        // 恢复时分别识别“已写入”和“尚未写入”，不能再盲加一次。
        private sealed class Pending
        {
            internal long Extra;
            internal long Submitted;
            internal long Target;
            internal long DeliveredAgainst;
            internal Action Capture;
        }

        private sealed class Account
        {
            private readonly bool cash;
            private readonly string receiptKey;
            private readonly Dictionary<string, Pending> pending = new Dictionary<string, Pending>();
            private bool busy;

            internal Account(bool cash)
            {
                this.cash = cash;
                receiptKey = cash ? CashReceiptKey : InvitationReceiptKey;
            }

            // 缺键表示旧档无债。读取异常交给最外层处理，任何读错都不能进入覆盖写。
            private long LoadDebt()
            {
                if (cash)
                    return SavesSystem.KeyExisits(CashKey) ? Math.Max(0L, SavesSystem.Load<long>(CashKey)) : 0L;
                return SavesSystem.KeyExisits(InvitationKey) ? Math.Max(0, SavesSystem.Load<int>(InvitationKey)) : 0;
            }

            private bool WriteDebt(long amount)
            {
                if (cash) SavesSystem.Save<long>(CashKey, amount);
                else SavesSystem.Save<int>(InvitationKey, checked((int)amount));
                return LoadDebt() == amount;
            }

            private bool WriteReceipt(long value)
            {
                SavesSystem.Save<long>(receiptKey, value);
                return SavesSystem.KeyExisits(receiptKey) && SavesSystem.Load<long>(receiptKey) == value;
            }

            private Pending GetPending(string owner)
            {
                Pending state;
                if (!pending.TryGetValue(owner, out state)) pending.Add(owner, state = new Pending());
                return state;
            }

            private bool Defer(string owner, long amount)
            {
                if (owner == null) return false;
                Pending state = GetPending(owner);
                if (amount > (cash ? long.MaxValue : int.MaxValue) - state.Extra) return false;
                state.Extra += amount;
                return true;
            }

            // 正数回执为本次发放之前的旧键值。现金一次结完，邀请函每张单独提交。
            // 回执存在时只补销账，不再触发游戏的 Add / SendToPlayer。
            private bool Reconcile(string owner, ref long owed)
            {
                Pending state = GetPending(owner);
                long receipt = SavesSystem.Load<long>(receiptKey);
                if (receipt < 0 || (!cash && receipt > int.MaxValue)) return false;
                if (state.DeliveredAgainst > 0)
                {
                    if (receipt != 0 && receipt != state.DeliveredAgainst) return false;
                    if (receipt == 0)
                    {
                        state.Capture();
                        if (ReadOwner() != owner) return false;
                        receipt = state.DeliveredAgainst;
                        // 快照已进入缓存。若仅回执键不可写，仍用手里的交付凭据尝试扣减原键，
                        // 否则下一次保存会写出新资产和旧债。两处都失败时继续保留内存回执。
                        try
                        {
                            if (!WriteReceipt(receipt)) ModBehaviour.DevLog(LogPrefix + "[WARNING] 交付回执未写入，直接核销原键");
                        }
                        catch (Exception e)
                        {
                            ModBehaviour.DevLog(LogPrefix + "[WARNING] 交付回执异常，直接核销原键: " + e.Message);
                        }
                    }
                }
                if (receipt > 0)
                {
                    long remaining = cash ? 0L : receipt - 1;
                    if (owed == receipt)
                    {
                        if (!WriteDebt(remaining)) return false;
                        owed = remaining;
                    }
                    if (owed != remaining || !WriteReceipt(0L)) return false;
                    state.DeliveredAgainst = 0;
                    state.Capture = null;
                }
                while (state.Extra > 0)
                {
                    if (state.Submitted == 0)
                    {
                        if (state.Extra > (cash ? long.MaxValue : int.MaxValue) - owed) return false;
                        state.Target = owed + state.Extra;
                        state.Submitted = state.Extra;
                    }
                    if (owed != state.Target)
                    {
                        if (owed != state.Target - state.Submitted || !WriteDebt(state.Target)) return false;
                        owed = state.Target;
                    }
                    state.Extra -= state.Submitted;
                    state.Submitted = 0;
                }
                pending.Remove(owner);
                return true;
            }

            // 退费入口一旦把义务交给已验证的原档，就由账本负责重试，避免宿主清理二次退款。
            internal bool Book(long amount, string boundOwner)
            {
                if (amount <= 0) return true;
                string owner = boundOwner ?? PrepareOwner();
                if (owner == null && currentSlot == SavesSystem.CurrentSlot) owner = currentOwner;
                if (!Defer(owner, amount)) return false;
                FlushPending();
                return true;
            }

            internal void FlushPending()
            {
                if (busy || pending.Count == 0) return;
                busy = true;
                try
                {
                    if (SavesSystem.IsSaving) return;
                    string owner = ReadOwner();
                    if (owner == null || !pending.ContainsKey(owner)) return;
                    long owed = LoadDebt();
                    Reconcile(owner, ref owed);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 退款增量或回执待重试: " + e.Message);
                }
                finally { busy = false; }
            }

            internal long Read()
            {
                try
                {
                    FlushPending();
                    return LoadDebt();
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 欠账读取失败: " + e.Message);
                    return 0;
                }
            }

            internal bool Settle()
            {
                if (busy) return false;
                busy = true;
                try
                {
                    if (SavesSystem.IsSaving) return false;
                    long owed = LoadDebt();
                    if (owed == 0 && pending.Count == 0 && !SavesSystem.KeyExisits(receiptKey)) return true;
                    string owner = PrepareOwner();
                    if (owner == null || !Reconcile(owner, ref owed)) return false;
                    bool paid = false;
                    while (owed > 0)
                    {
                        // 先验证收据可写。未写入就不动资产，旧账仍可在下次就绪事件重试。
                        if (!WriteReceipt(0L)) return false;
                        Action capture;
                        if (cash)
                        {
                            if (!TryAddCash(owed)) return false;
                            capture = CaptureCash;
                        }
                        else if (!TryDeliverInvitation(out capture)) return false;
                        Pending state = GetPending(owner);
                        state.DeliveredAgainst = owed;
                        state.Capture = capture;
                        if (ReadOwner() != owner || !Reconcile(owner, ref owed)) return false;
                        paid = true;
                    }
                    if (paid) Notify(cash);
                    return true;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 结账未完成，保留回执: " + e.Message);
                    return false;
                }
                finally { busy = false; }
            }
        }

        internal static long ReadCash() { return Cash.Read(); }
        internal static int ReadInvitations() { return (int)Invitations.Read(); }
        internal static bool OweCash(long amount) { return Cash.Book(amount, null); }
        internal static bool OweInvitation(int count) { return Invitations.Book(count, null); }

        #endregion

        #region 入场回滚

        private static void Notify(bool cash)
        {
            try
            {
                NotificationText.Push(cash ? L10n.T("BossRush_ZombieMode_Notify_RefundedCash")
                    : L10n.T("BossRush_ZombieMode_Notify_RefundedInvitation"));
            }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "[WARNING] 退款提示失败: " + e.Message); }
        }

        private static bool TryAddCash(long amount)
        {
            return EconomyManager.Money <= long.MaxValue - amount && BossRushMoneyTransfer.TryAdd(amount, "ZombieMode");
        }

        private static void CaptureCash()
        {
            if (EconomyManager.Instance == null) throw new InvalidOperationException("Economy unavailable");
            SavesSystem.Save<EconomyManager.SaveData>("EconomyData", (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData());
        }

        private static bool CanRefundToCurrentSlot(string boundOwner)
        {
            if (boundOwner == null) return true;
            try { return ReadOwner() == boundOwner; }
            catch (Exception) { return false; }
        }

        internal static bool RefundCash(long amount, string boundOwner = null)
        {
            if (amount <= 0L) return true;
            if (!CanRefundToCurrentSlot(boundOwner) || !TryAddCash(amount)) return Cash.Book(amount, boundOwner);
            Notify(true);
            return true;
        }

        internal static bool RefundInvitation(string boundOwner = null)
        {
            Action capture;
            if (!CanRefundToCurrentSlot(boundOwner) || !TryDeliverInvitation(out capture)) return Invitations.Book(1, boundOwner);
            Notify(false);
            return true;
        }

        private static bool StorageReady()
        {
            return PlayerStorage.Instance != null && PlayerStorage.Instance.HasInitialized()
                && !PlayerStorage.Loading && PlayerStorage.Inventory != null && PlayerStorageBuffer.Instance != null;
        }

        /// <summary>先检查接收方；实例不等于交付，失败且仍无人持有的临时物品由本方法清理。</summary>
        private static bool TryDeliverInvitation(out Action capture)
        {
            capture = null;
            Item refund = null;
            int instanceId = 0;
            int firstNewTree = 0;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (!StorageReady() && (player == null || player.CharacterItem == null
                    || player.CharacterItem.Inventory == null)) return false;
                ZombieTideInvitationConfig.EnsureRuntimeFallbackRegistrationShell();
                if (ItemAssetsCollection.GetPrefab(BossRushItemIds.ZombieTideInvitation) == null) return false;
                refund = ItemAssetsCollection.InstantiateSync(BossRushItemIds.ZombieTideInvitation);
                if (refund == null) return false;
                instanceId = refund.GetInstanceID();
                firstNewTree = PlayerStorageBuffer.Buffer.Count;
                ItemUtilities.SendToPlayer(refund, true, StorageReady());
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 邀请函送达异常，核对交付结果: " + e.Message);
            }
            if (HasDeliveryReceipt(refund, instanceId, firstNewTree, out capture)) return true;
            try
            {
                if (refund != null) refund.DestroyTree();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 未交付邀请函清理失败: " + e.Message);
            }
            return false;
        }

        /// <summary>核对入包、入仓、缓冲区或可拾取落地物，覆盖交付之后通知回调才抛异常的情况。</summary>
        private static bool HasDeliveryReceipt(Item refund, int instanceId, int firstNewTree, out Action capture)
        {
            capture = null;
            if (instanceId == 0) return false;
            try
            {
                if (refund != null && !refund.IsBeingDestroyed)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player != null && player.CharacterItem != null
                        && ReferenceEquals(refund.GetCharacterItem(), player.CharacterItem))
                    {
                        capture = () => CharacterMainControl.Main.CharacterItem.Save("MainCharacterItemData");
                        return true;
                    }
                    if (PlayerStorage.Inventory != null && ReferenceEquals(refund.InInventory, PlayerStorage.Inventory))
                    {
                        capture = () => PlayerStorage.Inventory.Save("PlayerStorage");
                        return true;
                    }
                    ItemAgent agent = refund.ActiveAgent;
                    if (agent != null && agent.AgentType == ItemAgent.AgentTypes.pickUp
                        && ReferenceEquals(agent.Item, refund) && agent.gameObject.activeInHierarchy
                        && agent.GetComponent<InteractablePickup>() != null)
                    {
                        capture = () => { }; // 与直接退款一致，官方可交互落地物即交付。
                        return true;
                    }
                }
                // 官方 Push 先把树放进 Buffer，再销毁实例，最后才通知；不能把 Unity 的假 null 当失败。
                if (PlayerStorageBuffer.Instance != null)
                {
                    var buffer = PlayerStorage.IncomingItemBuffer;
                    for (int i = firstNewTree; buffer != null && i < buffer.Count; i++)
                    {
                        var tree = buffer[i];
                        if (tree != null && tree.rootInstanceID == instanceId
                            && tree.RootTypeID == BossRushItemIds.ZombieTideInvitation)
                        {
                            capture = PlayerStorageBuffer.SaveBuffer;
                            return true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 邀请函交付核对失败，欠账保留: " + e.Message);
            }
            return false;
        }

        #endregion

        #region 结账

        /// <summary>把能还的都还掉。两笔账互相独立：一笔还不上不影响另一笔。</summary>
        internal static void TrySettleAll()
        {
            TrySettleCash();
            TrySettleInvitations();
        }

        internal static bool TrySettleCash() { return Cash.Settle(); }
        internal static bool TrySettleInvitations() { return Invitations.Settle(); }

        #endregion

        /// <summary>销毁前只补账务，不再交付。仍未写入的增量只允许原档在本进程内接回。</summary>
        internal static void ResetStaticCaches()
        {
            FlushPending();
            ForgetCurrentOwner();
            Detach();
        }
    }
}
