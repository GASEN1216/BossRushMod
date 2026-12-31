using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    // SCHEMA+：遗失物仍由官方保存，只补一份稳定的屋号与屋内坐标。方位与棋盘上的当前格无关。
    internal readonly struct MyriadCorpse
    {
        internal readonly int Deck, Room;
        internal readonly float X, Y, Z;
        internal MyriadCorpse(int deck, int room, float x, float y, float z)
        {
            Deck = deck;
            Room = room;
            X = x;
            Y = y;
            Z = z;
        }
        internal bool Valid
        {
            get
            {
                return (uint)Deck < 4 && (uint)Room < (Deck == 3 ? 16 : MyriadGrid.Count)
                    && Math.Abs(X) <= MyriadGrid.Pitch / 2 && Math.Abs(Z) <= MyriadGrid.Pitch / 2
                    && Math.Abs(Y) <= 12f;
            }
        }
    }

    // 每枚印按「哪块牌、改成什么字」留一位。相同的字在不同牌上各有来历。
    // 次序是存档契约，扩展时只能在末尾追加，不随字帖界面的排序变化。
    internal static class MyriadInkIndex
    {
        // 第 30 位是「一笔勾销」附页，既不当一组字，也不占楼模的窗。
        internal const int ReturnPage = 1 << 29, All = (1 << 30) - 1, Needed = 6, Windows = 8;
        private static readonly string[] Names = MyriadStrokePage.Key;
        private static readonly string[] Forms = MyriadStrokePage.Forms;
        internal static int Count { get { return Forms.Length; } }
        internal static string Letters(int group) { return Forms[group]; }
        internal static int Bit(string key, char letter)
        {
            int start = 0;
            for (int i = 0; i < Forms.Length; i++)
            {
                if (Names[i] == key)
                {
                    int place = Forms[i].IndexOf(letter);
                    return place < 0 ? 0 : 1 << (start + place);
                }
                start += Forms[i].Length;
            }
            return 0;
        }

        internal static int Row(int ink, int group)
        {
            for (int i = 0; i < group; i++) ink >>= Forms[i].Length;
            return ink & ((1 << Forms[group].Length) - 1);
        }

        internal static int Groups(int ink)
        {
            int n = 0;
            for (int i = 0; i < Count; i++) if (Row(ink, i) != 0) n++;
            return n;
        }
    }

    internal sealed class MyriadStoryData
    {
        internal const int Chiefs = 12;
        internal bool Arrived, Signpost, Rested, Banished, AskedSurprise;
        internal int Visits, Deaths, HomePrints, Clues, Hidden, Heard, Masters, Seams, Lights, Book, BookPaid, Services, Plans;
        internal int PostRestVisits, EndingMask, Ending, FakeLoopHits;
        internal int Ink;
        internal bool InkQuestions;
        internal int InkGroups { get { return MyriadInkIndex.Groups(Ink); } }
        internal bool CanAskRooms { get { return InkGroups >= MyriadInkIndex.Needed && LightCount >= MyriadInkIndex.Windows; } }
        /// <summary>圈外那个假你：0 没凑近过，1 凑近过一回、它自己没了，2 已经转过脸来。</summary>
        internal int PaperMet;
        internal bool MirrorSeen, AllHeard, ReducedMotion, Chalk, Carved, Burnt, Mercy;
        internal bool SecondChapter { get { return Visits >= 2 && (Clues & 3) == 3; } }
        internal bool BranchOpen { get { return Visits >= 3 && Clues == 15 && Ending == 0; } }
        internal bool Blank { get { return BranchOpen && !Mercy && !Carved && !Burnt; } }
        internal bool SignedBefore { get { return (EndingMask & 1) != 0; } }
        internal bool LandlordPass { get { return (EndingMask & 4) != 0; } }

        // 入场装配只改快照，首访标志与带回的线索仍以出发前为准。真正落盘在 Enter。
        internal MyriadStoryData ForVisit()
        {
            var next = Copy();
            if (next.Visits < int.MaxValue) next.Visits++;
            return next;
        }

        internal bool Haunted { get { return Rested && !Banished; } }
        // 基地等两次真实回访。集齐徽饰、戏台谢幕、压住门缝都不能越过这两趟。
        internal bool HuangAtBase
        {
            get { return Ending == 1 ? PostRestVisits >= 2 : Ending != 0 || (EndingMask == 7 && !AllHeard); }
        }
        internal int[] Pity = new int[Chiefs];
        internal MyriadPattern? LastBeat;
        internal MyriadCorpse? Corpse;

        internal MyriadStoryData Copy()
        {
            var copy = (MyriadStoryData)MemberwiseClone();
            copy.Pity = (int[])Pity.Clone();
            return copy;
        }

        internal static int Bits(int mask)
        {
            int n = 0;
            for (; mask != 0; mask &= mask - 1) n++;
            return n;
        }

        internal int LightCount { get { return Bits(Lights); } }
        internal int Stamps { get { return Bits(Book); } }
        internal int Payable { get { int n = Stamps; return n >= 14 ? 3 : n >= 10 ? 2 : n >= 5 ? 1 : 0; } }
    }

    /// <summary>一个存档槽一个事实集。只有 Enter 成功后才接受局内事件，切槽或离开就丢弃未撤离的事实。</summary>
    internal sealed partial class MyriadPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_Myriad_Story_v1";
        private const string Prefix = "[MyriadStory] ";
        private const int Schema = 1;
        private readonly Action changed;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private BossRushSlotJsonStore<MyriadStoryData> store;
        private int slotRevision;
        private bool disposed, active, assembling, paying;
        private int runSlot = -1, clues, hidden, heard, masters, lights, book, ink;
        private BossRushSaveCacheCheckpoint rollback;
        private MyriadStoryData recovery;
        private int recoverySlot = -1;
        private float nextAttempt;
        private bool returnedToA, foundChalk;
        // 撤离通知会在载入基地前存盘。回访凭据只跟随这次返航，不进 JSON，也不随离图的 Leaving 清掉。
        internal sealed class HomeVisit
        {
            internal readonly int Slot;
            internal bool Arrived;
            internal HomeVisit(int slot) { Slot = slot; }
        }
        internal HomeVisit PendingHomeVisit { get; private set; }
        private int hiddenEnding;
        internal int ShownEndings(MyriadStoryData d) { return d.EndingMask & ~hiddenEnding; }
        internal void RevealEnding(int bit) { hiddenEnding &= ~bit; }

        internal MyriadPersistence(Action onSlotChanged = null)
        {
            changed = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = NewStore();
            store.EnsureSubscribed();
        }

        private BossRushSlotJsonStore<MyriadStoryData> NewStore()
        {
            return new BossRushSlotJsonStore<MyriadStoryData>(new BossRushSlotJsonStoreSpec<MyriadStoryData>
            {
                StorageKey = StorageKey, SchemaVersion = Schema, LogPrefix = Prefix, DisplayName = "万间",
                Encode = Encode, ReadSchemaVersion = ReadSchemaVersion, Decode = Decode, BeforeStore = null,
                CreateDefault = () => new MyriadStoryData(), NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = Collect, AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
        }

        internal MyriadStoryData Load()
        {
            if (disposed) return new MyriadStoryData();
            MyriadStoryData data = store.LoadOrInit();
            if (recovery != null && recoverySlot == SavesSystem.CurrentSlot) data = recovery;
            return data.Copy();
        }

        internal bool Writable
        {
            get
            {
                if (disposed || paying) return false;
                // 漏收切槽通知时，读取会同步换槽并撤销原交互。发起这次读取的旧回调不能接着写新槽。
                int revision = slotRevision;
                store.LoadOrInit();
                return revision == slotRevision && !disposed && SavesSystem.CurrentSlot >= 0 && recovery == null && rollback == null
                    && !store.HasWriteBarrier && !store.IsStoreFaulted;
            }
        }

        private bool Running { get { return Writable && active && runSlot == SavesSystem.CurrentSlot; } }

        // 装配时合屋、收藏册会暂记点灯。只有全部设施就绪才提交抵达、次数和鼓谱。
        // 同步装配期间允许 Stage，禁止钉牌、撤离等需要正式入场的动作。
        internal bool Enter(MyriadPattern pattern, Action assemble = null)
        {
            if (!Writable || active || assembling || (uint)pattern > 3) return false;
            int slot = SavesSystem.CurrentSlot;
            PendingHomeVisit = null;
            runSlot = slot;
            assembling = true;
            try
            {
                assemble?.Invoke();
                if (!Writable || !assembling || runSlot != slot || slot != SavesSystem.CurrentSlot) return false;
                var data = Load();
                data.Arrived = true;
                if (data.Visits < int.MaxValue) data.Visits++;
                data.LastBeat = pattern;
                if (!Commit(data, slot)) return false;
                returnedToA = data.Rested;
                active = true;
                return true;
            }
            finally
            {
                assembling = false;
                if (!active) Leaving();
            }
        }

        // 仅在本趟内暂记。房间号、棋盘、搜刮与本趟同行者都不进入 JSON。
        internal bool Stage(int clues = 0, int hidden = 0, int lights = 0, int book = 0, int heard = 0, int masters = 0, int ink = 0)
        {
            if (!Writable || !(active || assembling) || runSlot != SavesSystem.CurrentSlot ||
                (uint)ink > MyriadInkIndex.All ||
                (uint)heard > 63 || (uint)masters > 31 || !Masks(clues, hidden, lights, book)) return false;
            this.clues |= clues;
            this.hidden |= hidden;
            this.lights |= lights;
            this.book |= book;
            this.heard |= heard;
            this.masters |= masters;
            this.ink |= ink;
            return true;
        }

        internal bool Extract(int exitLights = 0, int stamps = 0)
        {
            if (!Running || (uint)exitLights > 63 || (exitLights & (exitLights - 1)) != 0 ||
                !Masks(0, 0, exitLights, stamps)) return false;
            var data = Load();
            if (data.HomePrints < 12) data.HomePrints++;
            data.Clues |= clues;
            data.Hidden |= hidden;
            data.Chalk |= foundChalk && data.Hidden == 7;
            data.Lights |= lights | exitLights;
            data.Book |= book | stamps;
            data.Heard |= heard;
            data.Masters |= masters;
            data.Ink |= ink;
            if (data.Masters == 31) data.Lights |= 1 << 19;
            if (data.EndingMask != 0) data.Lights |= 1 << 21;
            if (data.Stamps == 14) data.Lights |= 1 << 23;
            if (!Commit(data, runSlot)) return false;
            if (returnedToA && data.Rested && data.PostRestVisits < int.MaxValue)
                PendingHomeVisit = new HomeVisit(runSlot);
            Leaving();
            return true;
        }

        internal void ConfirmHome(HomeVisit visit)
        {
            if (visit == null || visit != PendingHomeVisit || visit.Arrived ||
                !BossRushSaveCoordinatorEngine.IsBaseLevelSafe()) return;
            visit.Arrived = true;
            TryCommitHomeVisit();
        }

        private bool TryCommitHomeVisit()
        {
            var visit = PendingHomeVisit;
            // Writable 会补处理漏掉的切槽通知，检查之后再核对一次凭据。
            if (visit == null || !visit.Arrived || !Writable || visit != PendingHomeVisit ||
                visit.Slot != SavesSystem.CurrentSlot) return false;
            var data = Load();
            if (!data.Rested || data.PostRestVisits == int.MaxValue) { PendingHomeVisit = null; return false; }
            data.PostRestVisits++;
            if (!Commit(data, visit.Slot)) return false;
            PendingHomeVisit = null;
            return true;
        }

        internal void Leaving()
        {
            active = assembling = returnedToA = foundChalk = false;
            hiddenEnding = 0;
            runSlot = -1;
            clues = hidden = heard = masters = lights = book = ink = 0;
        }

        internal bool SetInkQuestions(bool enabled)
        {
            if (!Writable || active || assembling || !BossRushSaveCoordinatorEngine.IsBaseLevelSafe()) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (!next.CanAskRooms) return false;
            if (next.InkQuestions == enabled) return true;
            next.InkQuestions = enabled;
            return Commit(next, slot);
        }

        internal bool PinSignpost()
        {
            if (!Running) return false;
            var next = Load();
            next.Signpost = true;
            return Commit(next, runSlot);
        }

        internal bool HangPlaque()
        {
            if (!Running) return false;
            var next = Load();
            return next.Blank && Finish(next, 1);
        }

        internal bool RecordLoopHit()
        {
            if (!Running) return false;
            var next = Load();
            if (next.LandlordPass) return false;
            if (next.FakeLoopHits < int.MaxValue) next.FakeLoopHits++;
            return Commit(next, runSlot);
        }

        internal bool TakeChalk()
        {
            if (!Running || foundChalk) return false;
            var next = Load();
            if (!next.SecondChapter || next.Chalk || (next.Hidden | hidden) != 7) return false;
            if (next.Hidden != 7) return foundChalk = true;
            next.Chalk = true;
            return Commit(next, runSlot);
        }

        // 三张手记尚未带回时，残粉笔随手记一并撤离。分岔只凭带回的手记。
        internal bool Pledge(bool burn)
        {
            if (!Running) return false;
            var next = Load();
            if (!next.Blank || !next.Chalk || next.Hidden != 7) return false;
            if (burn) next.Burnt = true;
            else next.Mercy = true;
            return Commit(next, runSlot);
        }

        internal bool Carve()
        {
            if (!Running) return false;
            var next = Load();
            if (!next.Blank || next.FakeLoopHits < 3) return false;
            next.Carved = true;
            return Commit(next, runSlot);
        }

        internal bool WinWhole()
        {
            if (!Running) return false;
            var next = Load();
            return next.BranchOpen && (next.Mercy || next.Burnt) && Finish(next, 2);
        }

        internal bool TakeOver()
        {
            if (!Running) return false;
            var next = Load();
            return next.BranchOpen && next.Carved && Finish(next, 4);
        }

        private bool Finish(MyriadStoryData next, int route)
        {
            int reveal = route & ~next.EndingMask;
            next.Ending = route;
            next.EndingMask |= route;
            next.Rested = route == 1;
            next.Carved = next.Burnt = next.Mercy = false;
            if (!Commit(next, runSlot)) return false;
            hiddenEnding = reveal;
            return true;
        }

        internal bool Rebranch()
        {
            if (!Writable || active || assembling) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (next.Ending == 0) return false;
            // 惊喜偏好、笔记、历次结局和谢幕留在本槽。重开后重新演本轮的第一次看楼模。
            next.Rested = next.AskedSurprise = next.MirrorSeen = false;
            next.Ending = next.PostRestVisits = 0;
            if (!Commit(next, slot)) return false;
            PendingHomeVisit = null;
            return true;
        }

        internal bool MarkMirrorSeen()
        {
            if (!Writable) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (next.Ending != 2 || next.MirrorSeen) return false;
            next.MirrorSeen = true;
            return Commit(next, slot);
        }

        internal bool MarkAllHeard()
        {
            if (!Writable) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (next.EndingMask != 7 || next.AllHeard) return false;
            next.AllHeard = true;
            return Commit(next, slot);
        }

        // 只往前记。头一回凑近记 1，扑过脸记 2。
        internal bool MarkPaper(int step)
        {
            if (!Writable) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (step < 1 || step > 2 || next.PaperMet >= step) return false;
            next.PaperMet = step;
            return Commit(next, slot);
        }

        internal bool SetReducedMotion(bool enabled)
        {
            if (!Writable) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (next.ReducedMotion == enabled) return true;
            next.ReducedMotion = enabled;
            return Commit(next, slot);
        }

        internal bool SetSurprise(bool banished, bool markAsked = true)
        {
            if (!Writable) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            if (!next.SignedBefore) return false;
            next.Banished = banished;
            if (markAsked && next.Rested) next.AskedSurprise = true;
            return Commit(next, slot);
        }

        internal bool JoinSeam(int seam)
        {
            if (!Running || (uint)seam > 3) return false;
            var next = Load();
            next.Seams |= 1 << seam;
            return Commit(next, runSlot);
        }

        // 以具名头目固定序号（1 至 12）记未出专属的连败数。门神两人只在最后一人倒下时传一次。
        internal bool RecordDrop(int chief, bool received)
        {
            if (!Running || chief < 1 || chief > MyriadStoryData.Chiefs) return false;
            var next = Load();
            int i = chief - 1;
            next.Pity[i] = received ? 0 : Math.Min(7, next.Pity[i] + 1);
            return Commit(next, runSlot);
        }

        internal bool SetService(int tenant, bool enabled)
        {
            if (!Writable || (uint)tenant >= 10) return false;
            int slot = SavesSystem.CurrentSlot;
            var next = Load();
            int bit = 1 << tenant;
            next.Services = enabled ? next.Services | bit : next.Services & ~bit;
            return Commit(next, slot);
        }

        internal bool RecordDeath(MyriadCorpse? corpse)
        {
            try
            {
                if (!Running) return false;
                var next = Load();
                if (next.Deaths < int.MaxValue) next.Deaths++;
                // 无可靠锚点时清掉上一次的位置，留给青灯屋兜底。
                next.Corpse = corpse.HasValue && corpse.Value.Valid ? corpse : null;
                return Commit(next, runSlot);
            }
            finally { Leaving(); }
        }

        internal bool Recovered()
        {
            if (!Running) return false;
            var next = Load();
            next.Corpse = null;
            return Commit(next, runSlot);
        }

        private bool Commit(MyriadStoryData next, int slot)
        {
            if (!Writable || slot != SavesSystem.CurrentSlot || !store.Store(next)) return false;
            string error;
            coordinator.RequestFlush(out error);
            return !disposed && slot == SavesSystem.CurrentSlot;
        }

        // 兑奖的实物必须已经在待提交的交付事务里。调用者在 false 时撤销交付，true 时才销毁预留原件。
        internal bool PublishBookReward(int tier)
        {
            if (!Writable || !OfficialQuestItems.CanCollectAssets(true)) return false;
            var before = Load();
            if (tier != before.BookPaid + 1 || tier > before.Payable) return false;
            var next = before.Copy();
            next.BookPaid = tier;
            return PublishWithInventory(before, next, true);
        }

        // 500574–500578 顺序占低五位。早期槽缺 plans 等同没有录入，互不借用委托册的位。
        internal bool IsPlanRecorded(int index)
        {
            return (uint)index < 5 && (Load().Plans & (1 << index)) != 0;
        }

        internal bool TryRecordPlan(int index)
        {
            if ((uint)index >= 5 || !Writable || !OfficialQuestItems.CanCollectAssets(false)) return false;
            var before = Load();
            if ((before.Plans & (1 << index)) != 0) return false;
            var next = before.Copy();
            next.Plans |= 1 << index;
            return PublishWithInventory(before, next);
        }

        // 工作台的原件已在录入槽。采集背包和这份登记的快照都成功后，调用方才可销毁原件。
        private bool PublishWithInventory(MyriadStoryData before, MyriadStoryData next, bool inboxOnly = false)
        {
            int slot = SavesSystem.CurrentSlot;
            bool accepted = false;
            paying = true;
            try
            {
                rollback = new BossRushSaveCacheCheckpoint(StorageKey, Prefix);
                if (!OfficialQuestItems.AssetCollector(inboxOnly)() || slot != SavesSystem.CurrentSlot ||
                    !store.Store(next) || !store.FlushPending()) return false;
                rollback = null;
                accepted = true;
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog(Prefix + "登记与物品快照提交失败 " + ex.Message);
            }
            finally
            {
                paying = false;
                if (!accepted && slot == SavesSystem.CurrentSlot)
                {
                    Restore();
                    if (store.IsStoreFaulted || ReferenceEquals(store.Current, next))
                    {
                        recovery = before;
                        recoverySlot = slot;
                    }
                }
            }
            if (!accepted) return false;
            string error;
            coordinator.RequestFlush(out error);
            return true;
        }

        private bool Restore()
        {
            if (rollback == null) return true;
            if (!rollback.Restore()) return false;
            rollback = null;
            return true;
        }

        private bool Flush()
        {
            if (paying || !Restore()) return false;
            if (!store.HasPendingWrite) return true;
            try
            {
                rollback = new BossRushSaveCacheCheckpoint(StorageKey, Prefix, false);
                if (store.FlushPending()) { rollback = null; return true; }
                Restore();
            }
            catch (Exception ex) { ModBehaviour.DevLog(Prefix + "暂缓写入 " + ex.Message); }
            return false;
        }

        // 官方收集回调内不调用 SaveFile；只有本键走完整的检查和回滚，再禁止门面直接补写。
        private bool Collect()
        {
            if (!disposed && !paying && (store.HasPendingWrite || recovery != null || rollback != null))
            {
                store.LoadOrInit();
                if (Restore() && Repair()) Flush();
            }
            return false;
        }

        private bool Repair()
        {
            if (!store.IsStoreFaulted && recovery == null) return true;
            if (SavesSystem.IsSaving || Time.unscaledTime < nextAttempt) return false;
            nextAttempt = Time.unscaledTime + 1f;
            int slot = SavesSystem.CurrentSlot;
            bool hasAccepted = recovery != null && recoverySlot == slot;
            MyriadStoryData accepted = hasAccepted ? recovery : store.HasPendingWrite ? store.Current : null;
            var replacement = NewStore();
            bool switched = false;
            try
            {
                replacement.EnsureSubscribed();
                replacement.LoadOrInit();
                if (slot != SavesSystem.CurrentSlot || replacement.IsStoreFaulted || replacement.HasWriteBarrier ||
                    (accepted != null && !replacement.Store(accepted))) return false;
                store.ShutdownSubscription();
                store = replacement;
                switched = true;
                recovery = null;
                recoverySlot = -1;
                return true;
            }
            finally { if (!switched) replacement.ShutdownSubscription(); }
        }

        internal void Tick()
        {
            if (disposed || paying) return;
            if (!active && PendingHomeVisit?.Arrived != true && !coordinator.HasDeferredFlush &&
                !store.IsStoreFaulted && rollback == null && recovery == null) return;
            store.LoadOrInit();
            bool recovering = store.IsStoreFaulted || recovery != null || rollback != null;
            if (disposed || !Restore() || !Repair()) return;
            if (TryCommitHomeVisit()) return;
            if (recovering && store.HasPendingWrite)
            {
                string error;
                coordinator.RequestFlush(out error);
            }
            else coordinator.Tick();
        }

        private void OnSlotChanged()
        {
            ++slotRevision;
            coordinator.NotifySlotChanged();
            PendingHomeVisit = null;
            Leaving();
            rollback = null;
            recovery = null;
            recoverySlot = -1;
            nextAttempt = 0;
            if (changed != null) changed();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            PendingHomeVisit = null;
            if (store.HasPendingWrite || coordinator.HasDeferredFlush || rollback != null || recovery != null)
            {
                store.LoadOrInit();
                if (!paying && Restore() && Repair()) coordinator.TryFlushOnHostDestroy();
            }
            Leaving();
            store.ResetAll();
            coordinator.Reset();
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return Prefix; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return false; } }
        string IBossRushSaveBatchSource.LastError { get { return store.LastError; } }
        bool IBossRushSaveBatchSource.CollectSnapshot(out string error)
        {
            error = paying ? "myriad_reward_in_progress" : null;
            return !paying;
        }
        bool IBossRushSaveBatchSource.FlushPending() { return Flush(); }
        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded() { }

        // 接入清单 §3。只认 schema=1，早期同版本没有的可选字段用缺省值。
        internal static int ReadSchemaVersion(string raw)
        {
            int version;
            var root = BossRushJsonParser.ParseOrNull(raw);
            return root != null && root.TryGetInt("schema", out version) ? version : -1;
        }

        private static bool Masks(int clues, int hidden, int lights, int book)
        {
            return (uint)clues <= 15 && (uint)hidden <= 7 && (uint)lights < (1 << 24) && (uint)book < (1 << 14);
        }

        private static bool Valid(MyriadStoryData d)
        {
            if (d == null || d.Visits < 0 || d.Deaths < 0 || d.Deaths > d.Visits || (uint)d.HomePrints > 12 || d.HomePrints > d.Visits ||
                d.Arrived != (d.Visits != 0) || (d.Rested && d.Clues != 15) ||
                d.PostRestVisits < 0 || (d.PostRestVisits > 0 && !d.Rested) || d.FakeLoopHits < 0 || (uint)d.PaperMet > 2 ||
                (uint)d.EndingMask > 7 || (d.Ending & d.EndingMask) != d.Ending ||
                (d.Ending & (d.Ending - 1)) != 0 || d.Rested != (d.Ending == 1) ||
                (d.EndingMask != 0 && d.Clues != 15) || (d.MirrorSeen && (d.EndingMask & 2) == 0) ||
                (d.AllHeard && d.EndingMask != 7) || (d.Chalk && d.Hidden != 7) ||
                ((d.Mercy || d.Burnt) && (!d.BranchOpen || !d.Chalk || (d.Mercy && d.Burnt))) ||
                (d.Carved && (!d.BranchOpen || d.FakeLoopHits < 3 || d.Mercy || d.Burnt)) ||
                (d.Banished && !d.SignedBefore) || (d.AskedSurprise && !d.Rested) ||
                (uint)d.Ink > MyriadInkIndex.All || (d.InkQuestions && !d.CanAskRooms) ||
                (uint)d.Masters > 31 || (uint)d.Heard > 63 ||
                !Masks(d.Clues,d.Hidden,d.Lights,d.Book) || (uint)d.Seams > 15 || (uint)d.Services >= 1024 || (uint)d.Plans >= 32 ||
                d.BookPaid < 0 || d.BookPaid > d.Payable || (d.LastBeat.HasValue && (uint)d.LastBeat.Value > 3) ||
                (d.Corpse.HasValue && !d.Corpse.Value.Valid) || d.Pity == null || d.Pity.Length != MyriadStoryData.Chiefs)
                return false;
            for (int i = 0; i < d.Pity.Length; i++) if ((uint)d.Pity[i] > 7) return false;
            return true;
        }

        private static bool Known(BossRushJsonValue obj, params string[] keys)
        {
            if (obj == null || obj.Kind != BossRushJsonKind.Object || obj.Properties.Count > keys.Length) return false;
            ulong used = 0;
            foreach (var property in obj.Properties)
            {
                int i = Array.IndexOf(keys, property.Name);
                if (i < 0 || i >= 64 || (used & (1UL << i)) != 0) return false;
                used |= 1UL << i;
            }
            return true;
        }

        private static bool Number(BossRushJsonValue root, string key, out int n)
        {
            n = 0;
            return root.GetProperty(key) == null || root.TryGetInt(key, out n);
        }

        private static bool Flag(BossRushJsonValue root, string key, out bool value)
        {
            value = false;
            return root.GetProperty(key) == null || root.TryGetBool(key, out value);
        }

        internal static MyriadStoryData Decode(string raw)
        {
            var root = BossRushJsonParser.ParseOrNull(raw);
            var d = new MyriadStoryData();
            int version, pattern = -1;
            if (!Known(root, "schema", "arrived", "visits", "deaths", "homePrints", "signpost", "clues", "hidden", "rested", "banished", "askedSurprise", "seams",
                    "heard", "masters", "lights", "book", "bookPaid", "ink", "inkQuestions", "pity", "services", "plans", "lastBeat", "corpse",
                    "postRestVisits", "endingMask", "ending", "fakeLoopHits", "paperMet", "mirrorSeen", "allHeard", "reducedMotion", "chalk", "carved", "burnt", "mercy") ||
                !root.TryGetInt("schema", out version) || version != Schema ||
                !Flag(root,"arrived",out d.Arrived) || !Number(root,"visits",out d.Visits) ||
                !Number(root,"deaths",out d.Deaths) ||
                !Number(root,"homePrints",out d.HomePrints) ||
                !Flag(root,"signpost",out d.Signpost) || !Number(root,"clues",out d.Clues) ||
                !Number(root,"hidden",out d.Hidden) || !Flag(root,"rested",out d.Rested) ||
                !Flag(root,"banished",out d.Banished) || !Flag(root,"askedSurprise",out d.AskedSurprise) ||
                !Number(root,"heard",out d.Heard) || !Number(root,"masters",out d.Masters) ||
                !Number(root,"seams",out d.Seams) || !Number(root,"lights",out d.Lights) ||
                !Number(root,"book",out d.Book) || !Number(root,"bookPaid",out d.BookPaid) ||
                !Number(root,"ink",out d.Ink) || !Flag(root,"inkQuestions",out d.InkQuestions) ||
                !Number(root,"services",out d.Services) || !Number(root,"plans",out d.Plans) ||
                !Number(root,"postRestVisits",out d.PostRestVisits) ||
                !Number(root,"endingMask",out d.EndingMask) ||
                !Number(root,"ending",out d.Ending) ||
                !Number(root,"fakeLoopHits",out d.FakeLoopHits) ||
                !Number(root,"paperMet",out d.PaperMet) ||
                !Flag(root,"mirrorSeen",out d.MirrorSeen) ||
                !Flag(root,"allHeard",out d.AllHeard) ||
                !Flag(root,"reducedMotion",out d.ReducedMotion) ||
                !Flag(root,"chalk",out d.Chalk) ||
                !Flag(root,"carved",out d.Carved) ||
                !Flag(root,"burnt",out d.Burnt) ||
                !Flag(root,"mercy",out d.Mercy) ||
                (root.GetProperty("lastBeat") != null &&
                    (!root.TryGetInt("lastBeat",out pattern) || pattern < -1 || pattern > 3))) return null;
            // 旧版唯一结局就是挂牌。保留已解锁的 N14，旧档其余扩展字段按零处理。
            if (d.Rested && root.GetProperty("ending") == null) d.Ending = 1;
            if (d.Rested && root.GetProperty("endingMask") == null) d.EndingMask = 1;
            if (pattern >= 0) d.LastBeat = (MyriadPattern)pattern;
            if (root.GetProperty("arrived") == null) d.Arrived = d.Visits > 0;
            if (root.GetProperty("visits") == null && d.Arrived) d.Visits = 1;
            if (root.GetProperty("pity") != null)
            {
                System.Collections.Generic.List<BossRushJsonValue> misses;
                if (!root.TryGetArray("pity",out misses) || misses.Count > d.Pity.Length) return null;
                for (int i = 0; i < misses.Count; i++)
                {
                    var item = misses[i];
                    if (item.Kind != BossRushJsonKind.Integer || item.IntegerValue < 0 || item.IntegerValue > 7) return null;
                    d.Pity[i] = (int)item.IntegerValue;
                }
            }
            var corpse = root.GetProperty("corpse");
            if (corpse != null)
            {
                int deck, room;
                float x, y, z;
                if (!Known(corpse,"deck","room","x","y","z") ||
                    !corpse.TryGetInt("deck",out deck) || !corpse.TryGetInt("room",out room) ||
                    !corpse.TryGetFloat("x",out x) || !corpse.TryGetFloat("y",out y) || !corpse.TryGetFloat("z",out z)) return null;
                d.Corpse = new MyriadCorpse(deck, room, x, y, z);
            }
            return Valid(d) ? d : null;
        }

        internal static string Encode(MyriadStoryData d)
        {
            if (!Valid(d)) return null;
            var w = new BossRushJsonWriter().BeginObject().Int("schema",Schema)
                .Bool("arrived",d.Arrived).Int("visits",d.Visits).Int("deaths",d.Deaths).Int("homePrints",d.HomePrints).Bool("signpost",d.Signpost)
                .Int("clues",d.Clues).Int("hidden",d.Hidden).Bool("rested",d.Rested).Bool("banished",d.Banished).Bool("askedSurprise",d.AskedSurprise).Int("seams",d.Seams)
                .Int("postRestVisits",d.PostRestVisits)
                .Int("endingMask",d.EndingMask)
                .Int("ending",d.Ending)
                .Int("fakeLoopHits",d.FakeLoopHits)
                .Int("paperMet",d.PaperMet)
                .Bool("mirrorSeen",d.MirrorSeen)
                .Bool("allHeard",d.AllHeard)
                .Bool("reducedMotion",d.ReducedMotion)
                .Bool("chalk",d.Chalk)
                .Bool("carved",d.Carved)
                .Bool("burnt",d.Burnt)
                .Bool("mercy",d.Mercy)
                .Int("heard",d.Heard).Int("masters",d.Masters)
                .Int("lights",d.Lights).Int("book",d.Book).Int("bookPaid",d.BookPaid).BeginArray("pity");
            foreach (int count in d.Pity) w.ItemInt(count);
            w.EndArray().Int("services",d.Services).Int("plans",d.Plans).Int("lastBeat",d.LastBeat.HasValue ? (int)d.LastBeat.Value : -1);
            // 没带回过拓印的槽不写新键，旧版仍能继续认这个槽。
            if (d.Ink!=0) w.Int("ink",d.Ink);
            if (d.InkQuestions) w.Bool("inkQuestions",true);
            if (d.Corpse.HasValue)
            {
                var c = d.Corpse.Value;
                w.BeginObject("corpse").Int("deck",c.Deck).Int("room",c.Room)
                    .Num("x",c.X).Num("y",c.Y).Num("z",c.Z).EndObject();
            }
            return w.EndObject().ToString();
        }
    }
}
