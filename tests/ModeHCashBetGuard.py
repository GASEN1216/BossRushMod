#!/usr/bin/env python3
"""
ModeHCashBetGuard — 鸭王杯「押钱 / 押背包物品」的结构与数值守卫（2026-09-24 owner 拍板）。

背景：仓库在出击地图上不存在，原来的真实押品链在比赛里一直用不了；owner 定改成玩家自己选押多少钱，
或者押背包里的物品，看比赛输赢、按赔率抽水，「总体下来玩家的钱是慢慢往下掉的，这才符合赌徒的性质」。

不变式：
1. 数值：每一档赔率、每一档押金，按表里的假定胜率算，期望拿回严格小于押金（庄家有抽水）；
   押注档第 0 档是「不押」；抽水在 (0, 50%) 之间；押物品的估值折算不高于官方商人收购口径（0.5），
   否则拿卖不上价的东西去押比卖掉划算。
2. 校准只能让赔付变少：假定胜率取 max(表, 实际胜率)，不得取 min。
3. 资金顺序：先把账本排进队列再动钱；钱没按预期变就把账本撤回；扣押金只从账户余额扣（不碰背包现金物品）。
4. 结算至多一次：只结算状态为 Reserved 且 runId / matchIndex 对得上的那一笔；退回同样只认 Reserved。
5. 押物品：记账时只扣入场费；赢了发奖品，凑不满的折成钱且不超过「赔付 − 估值」；先记录可恢复的固定计划，
   计划、实物/剩余义务、现金结清可恢复，未送达不销账；输了扣的钱不超过余额；退回不动钱。
6. 押注跟着这一场走：技术重试、恢复回落、挂起 / 关停 / 切图中止都不退，重锁时先沿用挂着的那一笔
   （旧版一中断就整额退回，打输了强退重进等于重掷）；只有放弃赛季、开新赛季对到上一季、F3 清理才退。
6b. 开战后不能白退（2026-09-29 owner 拍板）：进入交战给押注记 combatStarted，新押注清零；看台主动退出先按输结清再离场；
   放弃赛季、换季对到已开战的押注按输结清，没开战的才退回。技术中止、挂起不受影响。
6c. 群战沿用押注不能换边 / 换阵容（2026-10-01 审查 P1）：押注时把押哪一队写进账本 betSide（两种押法都写）；
   沿用押注时锁盘报价前恢复这一边，赛前页的队伍列头不能点（记了方向时，2026-12-09 起押哪边改成点列头）、收起「换一批」，
   点了也不生效；页面倍率显示押注时那一档。
6d. 名人堂「净赚」按季累计（2026-10-01 审查 P2）：结清时与账本同批累计 runNet / netMatchMask，名人堂以账本累计为准，
   会话快照只补账本里没计到的场次。
7. 接线：锁盘落盘成功后、生成之前下注；本场结算处结算；读档与开新赛季时对账；
   模块销毁时清掉静态缓存；押注只在每场赛前；下注成功后直接生成，不播「开盘」。
8. 入场费与预测胜率报价（2026-12-09 owner：「要收入场费，避免一直保守也能稳步增长」；「战力离预测越远倍率越高」）：
   每押一场收押金（押物品按估值）的 CashBetEntryFeePermille‰、最少 CashBetEntryFeeMin，与押金同批扣、写进账本 fee；
   赢输都不退，只有技术退回连押金一起退；自选上限给入场费留出余额；名人堂净赚与本场总结都扣掉它。
   群战锁盘时冻结押的那一队的预测胜率（_groupLockedWinPermille），押注用它作赔付分母，页面倍率也按它显示。
9. 局内筹码（2026-12-25 owner：「弄个局内赌注，初始给 xxx 钱，然后结算时最多给 2w 钱给玩家」，押物品同时下线）：
   玩家入口只押筹码——流程文件里不再出现从钱包押钱 / 押物品的调用，也没有押物品选择页；押筹码、筹码输赢、筹码退回的钱数恒为 0；
   单场上限 = 赢了拿回的不超过手上的筹码；打完六场才换钱，只换超过开局数的部分，不超过 SeasonCashOutCap（≤ 2 万），每季至多一次；
   筹码不进「押注输赢」与按季净赚的钱数。第 1–8 条里押钱 / 押物品的断言守的是旧档对账与三种押法共用的结清、退回、Commit。
10. 名人堂比筹码（2026-12-25 owner「只改名人堂」：按这一季最后的筹码排，不封顶，赛前页写最高纪录）：
   筹码赛季入堂记最后的筹码并带记号（anomalyId = ChipTag），封顶的只是换钱；旧档里押过真钱的那一季仍记净赚、不带记号。
   记分仍是三段（旧版本读得出、旧记录不用改）；排名筹码赛季在前，先比筹码、再比押中场数，旧赛季之间照旧。
每条断言都有内存变异探针，探针不转红本守卫自判失败。
"""
import os
import re
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FILES = {
    "config": "ModeH/ModeHConfig.cs",
    "service": "ModeH/ModeHCashBetService.cs",
    "chips": "ModeH/ModeHCashBetService_Chips.cs",
    "season": "ModeH/ModeHRuntimeModule_SeasonFlow.cs",
    "ui": "ModeH/ModeHUI.cs",
    "bet": "ModeH/ModeHRuntimeModule_BetFlow.cs",
    "match": "ModeH/ModeHRuntimeModule_MatchFlow.cs",
    "match_pages": "ModeH/ModeHRuntimeModule_MatchPages.cs",
    "combat": "ModeH/ModeHRuntimeModule_CombatFlow.cs",
    "module": "ModeH/ModeHRuntimeModule.cs",
    "scene": "ModeH/ModeHRuntimeModule_SceneFlow.cs",
    "ui_flow": "ModeH/ModeHRuntimeModule_UiFlow.cs",
    "recovery": "ModeH/ModeHRuntimeModule_Recovery.cs",
    "group": "ModeH/ModeHRuntimeModule_GroupFlow.cs",
    "hall": "ModeH/ModeHGroupHallOfFame.cs",
    "rows": "ModeH/ModeHUIPageRows.cs",
    "slider": "Common/UI/BossRushUISlider.cs",
}


def read(rel):
    with open(os.path.join(REPO_ROOT, rel), "r", encoding="utf-8-sig") as handle:
        return handle.read()


sys.path.insert(0, os.path.join(REPO_ROOT, "tests"))
from cs_source_util import clean_source


def strip_comments(code):
    return clean_source(code)


def body(code, signature):
    start = code.find(signature)
    if start < 0:
        return ""
    i = code.find("{", start)
    depth = 0
    while i < len(code):
        if code[i] == "{":
            depth += 1
        elif code[i] == "}":
            depth -= 1
            if depth == 0:
                return code[start:i + 1]
        i += 1
    return ""


def int_array(code, name):
    m = re.search(name + r"\s*=\s*\{([^}]*)\}", code)
    if not m:
        return None
    return [int(x.strip().rstrip("L")) for x in m.group(1).split(",") if x.strip()]


def const_int(code, name):
    m = re.search(r"const int " + name + r"\s*=\s*(-?\d+);", code)
    return int(m.group(1)) if m else None


def check(sources):
    errors = []
    src = dict((k, strip_comments(v)) for k, v in sources.items())

    def need(text, token, why):
        if token not in text:
            errors.append(why + "（缺少 %r）" % token)

    def forbid(text, token, why):
        if token in text:
            errors.append(why + "（不得出现 %r）" % token)

    def ordered(text, tokens, why):
        positions = [text.find(t) for t in tokens]
        if -1 in positions or positions != sorted(positions):
            errors.append(why + "（顺序 %r）" % (positions,))

    # ---- 1. 数值：按表算，期望拿回严格小于押金 ----
    config = src["config"]
    percents = int_array(config, "CashBetWalletPercents")
    win = int_array(config, "CashBetAssumedWinPermilleByOdds")
    cut = const_int(config, "CashBetHouseCutPermille")
    max_odds = const_int(config, "MaxOdds")
    item_value = const_int(config, "ItemBetValuePermille")
    if percents is None or win is None or cut is None or max_odds is None or item_value is None:
        errors.append("[数值] 找不到押钱档位 / 假定胜率 / 抽水 / MaxOdds / 物品估值折算常量")
    else:
        if not percents or percents[0] != 0:
            errors.append("[数值] 押注第 0 档必须是「不押」")
        if any(not 0 < a <= 100 for a in percents[1:]) or percents != sorted(percents):
            errors.append("[数值] 快捷档是余额百分比：从小到大、在 (0, 100] 之间")
        if not 0 < cut < 500:
            errors.append("[数值] 抽水必须在 (0‰, 500‰) 之间：没有抽水庄家就不赢")
        if not 0 < item_value <= 500:
            errors.append("[数值] 押物品估值不得高于官方商人收购口径 500‰：高了押物品比卖掉划算")
        if len(win) != max_odds + 1:
            errors.append("[数值] 假定胜率表必须按赔率 0–MaxOdds 下标排")
        fee_permille = const_int(config, "CashBetEntryFeePermille")
        fee_min = re.search(r"const long CashBetEntryFeeMin\s*=\s*(\d+)L;", config)
        if fee_permille is None or not 0 < fee_permille < 500 or fee_min is None or int(fee_min.group(1)) <= 0:
            errors.append("[入场费] 入场费比例必须在 (0‰, 500‰) 之间且有正的下限：没有入场费，押稳的一边就能稳步涨钱")
        for odds in range(1, min(len(win), max_odds + 1)):
            p = win[odds]
            if not 0 < p < 1000:
                errors.append("[数值] x%d 的假定胜率必须在 (0, 1000)‰" % odds)
                continue
            for amount in (1000, 5000, 20000, 1000000):
                payout = amount * (1000 - cut) // p // 10 * 10
                if payout * p >= amount * 1000:
                    errors.append("[数值] x%d 押 %d 的期望拿回不小于押金（庄家没赢）" % (odds, amount))

    service = src["service"]
    if const_int(service, "CustomSliderSteps") != 10000:
        errors.append("[自选金额] 金额精确到整数，滑条必须使用独立的 10000 步进度")
    forbid(service + src["bet"] + src["match_pages"], "CashBetAmounts", "[快捷档] 不再写死金额，按余额百分比")
    share = body(service, "internal static long WalletShare(")
    need(share, "Math.Min(share, GetMaximumStandingAmount(wallet, odds, quotedWinPermille))",
         "[快捷档] 按余额算出的金额要按本场上限封顶，否则押低胜率一边时锁盘必然失败")
    need(body(src["bet"], "private void ReserveStandingCashBet()"),
         "ModeHCashBetService.StandingChipsFor(_runState.RunId, odds, LockedGroupWinPermille())",
         "[快捷档] 锁盘按锁定的赔率与预测胜率算这一场押多少")
    custom = body(service, "internal static void SelectCustomStandingAmount(")
    need(custom, "Math.Max(0L, Math.Min(GetMaximumStandingAmount(MaximumStandingAmount, odds, quotedWinPermille), amount));",
         "[自选金额] 金额按当前钱包及赔率（群战按预测胜率）限幅")
    fee_body = body(service, "internal static long EntryFee(long stake, bool items = false)")
    need(fee_body, "if (!items && stake <= 0) return 0L;", "[入场费] 不押不收入场费")
    need(fee_body, "Math.Max(ModeHConfig.CashBetEntryFeeMin, fee)", "[入场费] 入场费有下限：小额押稳的一边不能白赚")
    maximum = body(service, "private static long MaximumStake(")
    need(maximum, "decimal.Floor((decimal)wallet * denominator / numerator)", "[自选金额] 上限必须按真实赔付分数计算，乘法不能在 long 上溢出")
    need(body(service, "internal static long StakeAffordable("), "Math.Min(stake, wallet - ModeHConfig.CashBetEntryFeeMin)", "[自选金额] 倍率小于 1 也不能超出扣掉最低入场费的钱包")
    need(maximum, "(long)Math.Min(StakeAffordable(wallet), limit)", "[入场费] 自选上限要给入场费留出余额")
    need(body(service, "internal static long AmountAtProgress("),
         "decimal.Floor((decimal)maximum * step / CustomSliderSteps)", "[自选金额] 进度到金额的乘除必须保留大额精度")
    need(src["bet"], "row.SliderMaximum = ModeHCashBetService.CustomSliderSteps;", "[自选金额] UI 不得把大额 long 直接传给 float 滑条")
    need(src["bet"], "ModeHCashBetService.AmountAtProgress(limit, value)", "[自选金额] 拖动金额必须通过归一化进度换算")
    need(src["bet"], "row.OnSliderChanged = delegate(int value)", "[自选金额] 页面必须接线实际金额选择")
    need(src["rows"], 'BossRushUISlider.Create("ModeH_OptionSlider"', "[自选金额] 必须复用共享整数滑条")
    need(src["slider"], "slider.wholeNumbers = true;", "[自选金额] 滑条必须为整数步进")
    # ---- 2. 校准只能让赔付变少 ----
    resolve = body(service, "internal static int ResolveAssumedWinPermille(int tier)")
    need(resolve, "Math.Max(table, observed)", "[校准] 假定胜率只能取表与实际胜率里较大的（赔付只降不升）")
    if "Math.Min(table" in resolve:
        errors.append("[校准] 假定胜率不得取较小值：实际胜率偏低时反而加赔会让押钱变成印钞机")
    payout = body(service, "internal static bool TryComputePayout(long stake, int odds, out long payout)")
    need(payout, "ResolveAssumedWinPermille(odds)", "[校准] 赔付必须用校准后的假定胜率")
    need(payout, "1000 - ModeHConfig.CashBetHouseCutPermille", "[数值] 赔付必须扣抽水")
    exact_payout = body(service, "private static bool TryComputePayout(long stake, int numerator, int denominator, out long payout)")
    need(exact_payout, "decimal.Floor((decimal)stake * numerator / denominator / 10m) * 10m;", "[数值] 大额赔付必须安全计算并保留取整口径")
    need(exact_payout, "if (gross > long.MaxValue) return false;", "[数值] 不可表示的赔付不得当作 0 结清")

    # ---- 3. 资金顺序 ----
    commit = body(service, "private bool Commit(")
    ordered(commit, ["_store.Store(candidate)", "EconomyManager.Pay(", "if (!moved)",
                     "_store.Store(previous)", "_coordinator.RequestFlush("],
            "[顺序] 先排账本、再动钱、钱没变就撤回账本、最后同批落盘")
    # 2026-11-26：别的订阅者可能在官方 OnMoneyChanged 里顺手改钱；补丁过的 Pay 可能扣了钱却返回 false。
    # 动没动钱看「官方返回 true 或账户余额确实变了」，不看净变化是否恰好等于 delta。
    forbid(commit, "EconomyManager.Money != before + delta", "[钱包] 不得按余额净变化判定是否动了钱")
    need(commit, "else if (delta > 0) moved = EconomyManager.Add(delta) || EconomyManager.Money != before;",
         "[钱包] 赔付：官方 Add 返回 true 或余额已变都算到账")
    need(commit, "moved = paid || EconomyManager.Money != before;", "[钱包] 押金：Pay 返回 false 但余额已变也算扣过，不能撤回账本")
    need(commit, "EconomyManager.Pay(new Cost(-delta), true, false)", "[钱包] 押金只从账户余额扣，不碰背包现金物品")
    need(commit, "if (!paid && EconomyManager.Money == before)", "[钱包] 官方拒付回退必须确认 Pay 失败且账户未变，不能重复扣款")
    need(commit, "if (cash > 0 && before > long.MaxValue - cash) EconomyManager.Add(delta);",
         "[钱包] 仅官方 Money + Cash 上溢拒付允许有符号账户回退")
    need(commit, "delta == long.MinValue || (delta < 0 && before < -delta)", "[钱包] 排账前复核负金额及扣款下界")
    need(service, "BeforeCollectSaveData = CollectCash", "[落盘] 账本必须与现金快照同批落盘")
    recovery = body(service, "private bool TryRecoverFaultedStore(")
    need(recovery, "bool restoreAccepted = slot >= 0 && _slot == slot;", "[恢复] 故障恢复只能接回原资产槽的 accepted 快照")
    ordered(recovery, ["replacement.EnsureSubscribed();", "replacement.LoadOrInit();",
                       "replacement.Store(accepted)", "_store.ShutdownSubscription();", "_store = replacement;"],
            "[恢复] 空 store 先订阅再接回快照，旧订阅只在新 store 可用后撤销")
    forbid(recovery, "_cashSnapshotRequired = false", "[恢复] 不得清掉未保存的现金义务")
    forbid(recovery, "_itemSnapshotRequired = false", "[恢复] 不得清掉未保存的物品义务")
    need(body(service, "internal void Tick()"), "if (!TryRecoverFaultedStore()) return;",
         "[恢复] 宿主 tick 必须先恢复故障账本再驱动保存与实物结算")

    # ---- 4. 至多一次 ----
    settle = body(service, "internal bool TrySettle(string runId, int matchIndex, bool won, long lossCharge, long winCash, string prizes, out long payout)")
    need(settle, "previous.status != StatusReserved", "[一次] 只结算挂着的那一笔")
    need(settle, "previous.matchIndex != matchIndex", "[一次] 结算要对上这一场")
    need(settle, "string.Equals(previous.runId, runId, StringComparison.Ordinal)", "[一次] 结算要对上这一季")
    need(settle, "candidate.status = StatusSettled", "[一次] 结算后状态改成已结算")
    need(settle, "candidate.settlementResult = won ? 1 : 2;", "[结果] 零返还赢注也必须冻结真实胜负")
    need(body(service, "internal static bool IsWinningRecord("), "record.settlementResult == 1", "[结果] 赢输优先读取独立结果")
    need(body(src["bet"], "private void AppendCashBetReportLine("), "ModeHCashBetService.IsWinningRecord(record)",
         "[结果] 结算页不得把零返还赢注说成输")
    need(body(src["ui_flow"], "private string DescribeSummaryBet("), "if (ModeHCashBetService.IsWinningRecord(record))",
         "[结果] 本场总结不得只按返还金额判现金输赢")
    forbid(src["ui_flow"] + src["group"], "Math.Abs(net)", "[净赚] long 最小值不得用绝对值导致页面抛错")
    forbid(src["group"], "Math.Abs(score)", "[净赚] long 最小值不得用绝对值导致页面抛错")
    refund = body(service, "internal bool TryRefund(string context, out long refunded)")
    need(refund, "previous.status != StatusReserved", "[一次] 只退回挂着的那一笔")
    # 签名尾部 2026-10-01 加了可选的 betSide，按前缀定位
    reserve = body(service, "internal bool TryReserve(string runId, int matchIndex, int odds, long amount, out string failureReasonId,")
    need(reserve, "previous.status == StatusReserved", "[一次] 上一笔没结清不得再押")
    need(reserve, "amount > MaximumStake(EconomyManager.Money, numerator, denominator)", "[锁盘] 必须重新核对当前余额与实际赔付倍率")
    need(reserve, "candidate.payoutNumerator = numerator;", "[锁盘] 冻结本场抽水后的分子")
    need(reserve, "candidate.payoutDenominator = denominator;", "[锁盘] 冻结本场实际胜率分母")
    need(reserve, "candidate.settlementResult = 0;", "[结果] 新押注不得继承上一场胜负")
    need(reserve, "long fee = EntryFee(amount);", "[入场费] 押钱按押金收入场费")
    need(reserve, "EconomyManager.Money - amount < fee", "[入场费] 押金加入场费超过余额就不押")
    need(reserve, "candidate.fee = fee;", "[入场费] 入场费写进账本（退回与净赚都按它）")
    need(reserve, "return Commit(previous, candidate, -(amount + fee), out failureReasonId);", "[入场费] 押金与入场费同批扣")
    need(body(service, "internal static int ResolveWinPermille(int odds, int quotedWinPermille)"),
         "if (quotedWinPermille > 0) return Math.Min(990, quotedWinPermille);", "[报价] 群战按预测胜率作赔付分母，夹在合法范围")
    forbid(settle, "fee", "[入场费] 结清（赢或输）都不退入场费")
    need(body(service, "private static void AccumulateRunNet(ModeHCashBetRecord candidate, ModeHCashBetRecord previous, long gross)"),
         "gross - previous.amount - previous.fee", "[入场费] 名人堂按季净赚要扣入场费")
    need(settle, "TryComputeReservedPayout(previous, out gross)", "[结算] 使用账本冻结的赔付，恢复不能换赔率")
    reserve_items = body(service, "internal bool TryReserveItems(string runId, int matchIndex, int odds, long value, string items, out string failureReasonId,")
    need(reserve_items, "previous.status == StatusReserved", "[一次] 上一笔没结清不得再押物品")

    # ---- 5. 押物品的钱 ----
    need(reserve_items, "return Commit(previous, candidate, -fee, out failureReasonId);", "[物品] 押物品记账时只扣入场费，不扣估值")
    need(reserve_items, "long fee = EntryFee(value, items: true);", "[入场费] 押物品按估值收入场费")
    need(reserve_items, "if (EconomyManager.Money < fee)", "[入场费] 交不起入场费就不押物品")
    need(reserve_items, "candidate.fee = fee;", "[入场费] 押物品的入场费写进账本")
    need(settle, "delta = won ? Math.Max(0L, Math.Min(winCash, gross - previous.amount)) : 0L;",
         "[物品] 押物品赢了折成的钱不超过赔付减估值（东西本来就留着，奖品另发）")
    need(settle, "charged = Math.Min(lossCharge, Math.Max(0L, EconomyManager.Money));", "[物品] 押物品输了扣的钱不超过余额")
    need(refund, "long delta = SaturatingAdd(previous.kind == KindItems ? 0L : previous.amount, previous.fee);",
         "[物品] 押物品退回只退入场费；技术退回连入场费一起退")

    # ---- 6. 押注跟着这一场走 ----
    bet = src["bet"]
    retry = body(src["match"], "private void RequestTechnicalRetry(string reasonId)")
    forbid(retry, "RefundCashBet(", "[沿用] 技术重试不得退押注（强退重进不能重掷）")
    forbid(src["match"], "RefundCashBet(", "[沿用] 恢复回落 / 技术重试都不退押注")
    abort = body(src["scene"], "private void TryReturnRealStakeOnAbort(string context)")
    forbid(abort, "RefundCashBet(", "[沿用] 挂起 / 关停 / 切图中止不退押注，回来重打照算")
    lock_bet = body(bet, "private void ReserveStandingCashBet()")
    ordered(lock_bet, ["ModeHCashBetRecord carried = CarriedBetForCurrentMatch();", "if (carried != null)",
                       "ModeHItemBetStake.RebindFromLedger(", "ModeHCashBetService.TryReserveChips("],
            "[沿用] 重锁时先沿用挂着的那一笔（不重押；旧档押的物品按账本认领），没有才押筹码")
    ordered(body(src["ui_flow"], "private void AbandonSeasonFromRecovery()"),
            ["if (!TryResolveCashBetBeforeAbandon())", "ModeHStakeJournalDto journal =", "RequestSeasonWrite("],
            "[退回] 放弃赛季必须先结清押注，再归还仓库押品和归档赛季")
    abandon_bet = body(bet, "private bool TryResolveCashBetBeforeAbandon()")
    ordered(abandon_bet, ["ReconcileCashBetOnRestore();", "FindCashBetReport(savedSeason, record) != null) return false;",
                         'RefundCashBet("abandon_season");'],
            "[退回] 已存胜负先结算，仍有义务不得改成退本金，未决押注才能退款")
    need(abandon_bet, "return record != null && record.status != ModeHCashBetService.StatusReserved;",
         "[退回] 退款失败仍须保留 Reserved 义务")
    need(body(bet, "private void ReconcileCashBetOnRestore()"), 'RefundCashBet("restore_other_run");',
         "[退回] 读档对到上一季的押注原样退回")

    # ---- 6b. 开战后不能白退 ----
    ordered(src["combat"], ["ModeHCashBetService.TryMarkCombatStarted(_runState.RunId, _runState.MatchIndex);",
                            'TryPersistSeason("match_fighting");'],
            "[开战] 进入交战给押注记已开战，随这次赛季落盘一起写")
    if service.count("candidate.combatStarted = 0;") != 2:
        errors.append("[开战] 押钱与押物品两种新押注都要清掉上一笔的开战标记")
    ordered(body(src["match"], "private void ExitFromSpectator()"),
            ["ForfeitStartedCashBet(CarriedBetForCurrentMatch()", 'RequestExit(ModeHExitReason.UserMapReturn, "spectator_exit");'],
            "[开战] 看台主动退出先把本场押注按输结清，再离场")
    need(abandon_bet, 'if (record.combatStarted != 0) ForfeitStartedCashBet(record, "abandon_season");',
         "[开战] 放弃赛季时已开战的押注按输结清")
    need(body(bet, "private void ReconcileCashBetOnRestore()"),
         'if (record.combatStarted != 0) ForfeitStartedCashBet(record, "restore_other_run");',
         "[开战] 换季对到已开战的押注按输结清")

    # ---- 6c. 群战沿用押注不能换边 / 换阵容 ----
    group = src["group"]
    if service.count("candidate.betSide = NormalizeBetSide(betSide);") != 2:
        errors.append("[换边] 押钱与押物品两种新押注都要把押哪一队写进账本")
    for call in ("ModeHCashBetService.TryReserveChips(",):
        at = bet.find(call)
        if at < 0 or "LockedGroupBetSide(), LockedGroupWinPermille())" not in bet[at:bet.find(";", at)]:
            errors.append("[换边] %s 必须带上锁盘那一刻押的队与它的预测胜率（LockedGroupBetSide(), LockedGroupWinPermille()）" % call)
    ordered(body(group, "private bool EnsureGroupOddsQuote(out string failureReasonId)"),
            ["ModeHCashBetRecord carried = RestoreCarriedGroupBetSide();",
             "_groupLockedWinPermille = carried == null ? ModeHGroupOdds.WinPermille(mine, theirs)",
             "carried.payoutDenominator > 0 ? carried.payoutDenominator : ModeHCashBetService.ResolveAssumedWinPermille(carried.odds);"],
            "[报价] 锁盘冻结当场胜率，沿用押注时战报必须保留原账本报价")
    ordered(body(group, "private bool EnsureGroupOddsQuote(out string failureReasonId)"),
            ["RestoreCarriedGroupBetSide();", "int mine = _groupBetOnRed"],
            "[换边] 沿用押注时锁盘报价前先恢复押注时那一边（结算按 _groupLockedBetOnRed）")
    need(body(group, "private void SelectGroupBetSide(bool red)"), "if (IsGroupBetSideLocked(CarriedGroupBet())) return;",
         "[换边] 沿用押注且记了方向时不能换边")
    need(body(group, "private void RerollGroupRoster()"), "if (CarriedGroupBet() != null) return;",
         "[换边] 沿用押注的这一场不能「换一批」")
    page = body(group, "private ModeHPageContent BuildGroupPageContent()")
    ordered(page, ["ModeHCashBetRecord carried = RestoreCarriedGroupBetSide();", "bool sideOpen = !IsGroupBetSideLocked(carried);",
                   "page.PlayerSidePick = BuildGroupSidePick(false, sideOpen, carried);",
                   "page.EnemySidePick = BuildGroupSidePick(true, sideOpen, carried);", "if (left > 0 && carried == null && !CoopRosterLocked)"],
            "[换边] 赛前页先恢复押注方向，再按需锁住队伍列头与收起「换一批」")
    pick = body(src["bet"], "private ModeHActionData BuildGroupSidePick(bool red, bool open, ModeHCashBetRecord carried)")
    need(pick, "OnClick = open ? (Action)delegate { SelectGroupBetSide(red); } : null,", "[换边] 记了方向时队伍列头不能点")
    need(pick, "picked && carried != null ? FormatPayoutMultiplier(carried)", "[换边] 沿用押注时列头倍率显示账本冻结的那一档")
    need(page, "carried != null ? FormatPayoutMultiplier(carried) : ModeHGroupOdds.FormatPayout(ResolveGroupWinPermille(_groupBetOnRed))",
         "[换边] 沿用押注时页面显示账本冻结的倍率，否则按预测胜率")
    decode = body(service, "private static ModeHCashBetRecord Decode(string json)")
    encode = body(service, "private static string Encode(ModeHCashBetRecord record)")
    need(decode, 'root.TryGetInt("betSide", out value)', "[存档] 押注方向读档恢复（旧档缺省 0）")
    need(encode, 'sb.Append(",\\"betSide\\":")', "[存档] 押注方向随账本落盘")
    for key in ("payoutNumerator", "payoutDenominator", "settlementResult"):
        need(decode, 'root.TryGetInt("' + key + '", out record.' + key + ')', "[存档] 冻结倍率字段存在时必须合法")
        need(encode, '\\"' + key + '\\":', "[存档] 冻结赔付分数随账本保存")
    need(decode, 'ReadOptionalLong(root, "amount", out record.amount)', "[存档] 非法已声明金额不能默认为 0")
    need(decode, 'ReadOptionalLong(root, "fee", out record.fee)', "[存档] 入场费读档恢复（旧档缺省 0）")
    need(decode, "record.fee < 0", "[存档] 入场费不得为负")
    need(encode, '\\"fee\\":', "[存档] 入场费随账本落盘")
    summary = body(src["ui_flow"], "private string DescribeSummaryBet(")
    need(summary, "record.payout - record.amount - record.fee", "[入场费] 本场总结的净赚扣入场费")
    need(summary, "-record.amount - record.fee", "[入场费] 输了的净赚连入场费一起算")

    # ---- 6d. 名人堂净赚按季累计 ----
    ordered(settle, ["candidate.status = StatusSettled;", "AccumulateRunNet(candidate, previous, gross);",
                     "Commit(previous, candidate, delta, out reason)"],
            "[净赚] 结清时把本场净赚与账本同批累计")
    season_net = body(bet, "private long ComputeGroupSeasonNet()")
    need(season_net, "net = current.runNet;", "[净赚] 名人堂净赚以账本按季累计为准（跨会话）")
    need(season_net, "if (bit != 0 && (counted & bit) != 0) continue;", "[净赚] 会话快照不得重复计入账本已累计的场次")
    for key in ("netRunId", "runNet", "netMatchMask"):
        need(encode, '\\"%s\\":' % key, "[存档] 按季净赚随账本落盘")
        need(decode, '"%s"' % key, "[存档] 按季净赚读档恢复")

    # ---- 7. 接线 ----
    lock = body(src["match"], "private void LockLoadoutAndStartMatch()")
    ordered(lock, ['TryPersistSeason("loadout_locked", true)', "ReserveStandingCashBet();", "StartMatchSpawning();"],
            "[接线] 锁盘落盘成功后、生成之前下注")
    need(src["combat"], "SettleCashBetForMatch(won);", "[接线] 本场分出胜负处必须结算押注")
    settle_flow = body(bet, "private void SettleReservedBet(ModeHCashBetRecord record, bool won)")
    need(settle_flow, "ModeHCashBetService.TrySettleItems(", "[接线] 实物结算必须走可恢复计划")
    item_settle = body(service, "internal bool TrySettleItems(string runId, int matchIndex, bool won, long runSeed)")
    need(item_settle, "ModeHItemBetStake.ForfeitLocked()", "[接线] 押物品输了要收走押上的东西")
    ordered(item_settle, ["ModeHItemBetStake.PreparePrizePlan(", "Commit(previous, plan, 0L, out reason)",
                         "ModeHItemBetStake.DeliverPrizes(pending)", "_store.Store(candidate)",
                         "_coordinator.RequestFlush(out error, true)", "bool settled = TrySettle("],
            "[物品] 固定计划先入账，实物与剩余义务同存，再结清现金和统计")
    need(item_settle, "ModeHItemBetEntry.PrizeQuality(entries)", "[物品] 奖品品质跟押上的东西走")
    need(item_settle, "TryComputeReservedPayout(previous, out expectedPayout)", "[物品] 奖品价值使用冻结赔付")
    need(item_settle, "expectedPayout - previous.amount", "[物品] 奖品价值只取赔付减本金")
    need(item_settle, "if (previous.itemSettlement == 0)", "[物品] 已准备计划不得重掷")
    need(item_settle, "previous.itemSettlement == 1", "[物品] 重试只读已记录的输赢")
    need(item_settle, "candidate.missingValue = ModeHItemBetStake.ForfeitLocked();", "[物品] 缺失估值也必须可恢复")
    need(item_settle, "if (candidate.pendingItems == previous.pendingItems) return false;", "[物品] 未送达保留义务")
    need(item_settle, "if (!CanMoveMoney(out reason) || !ModeHItemBetStake.CanSnapshotPlayer()) return false;",
         "[物品] 收走或交付前必须先确认写入边界与主角就绪")
    need(reserve_items, "_itemSnapshotRequired = true;", "[物品] 锁盘身份必须与背包同存")
    need(refund, "if (previous.kind == KindItems && previous.itemSettlement != 0) return false;",
         "[物品] 放弃赛季不得抹掉已确定输赢的交付义务")
    collect = body(service, "private bool CollectCash()")
    ordered(collect, ["if (_staging) return false;", "ModeHItemBetStake.CollectPlayerSnapshot(_slot)",
                      "if (!_cashSnapshotRequired) return true;"], "[物品] 官方采集必须先过 staging 与资产快照门")
    need(commit, "_cashSnapshotRequired |= delta != 0;", "[现金] 零金额计划不能抹掉此前未保存的钱包义务")
    need(service, "return _cashSnapshotRequired || _itemSnapshotRequired;", "[物品] pending 已入缓存后仍保留资产采集义务")
    reconcile = body(bet, "private void ReconcileCashBetOnRestore()")
    ordered(reconcile, ["record.itemSettlement != 0", "SettleReservedBet(record, record.itemSettlement == 1);", "if (sameRun) return;"],
            "[恢复] 无活动赛季时也要先偿还已确定的实物欠账")
    need(src["module"], "ModeHCashBetService.Tick();", "[恢复] 宿主必须驱动欠账与 IO 重试")
    module = src["module"]
    if module.count("RestoreFromSaveIfPresent();\n") and module.count("ReconcileCashBetOnRestore();") < 2:
        errors.append("[接线] 两处读档恢复之后都要对账挂着的押注")
    reset = body(module, "internal static void ResetModeHStaticCaches()")
    need(reset, "ModeHCashBetService.ResetStaticCaches();", "[生命周期] 模块销毁要退订押钱账本的存档事件并清缓存（§4.6）")
    need(reset, "ModeHItemBetStake.ResetStaticCaches();", "[生命周期] 模块销毁要丢掉押物品的引用（§4.6）")
    need(src["scene"], "ReconcileCashBetOnRestore();", "[接线] 开新赛季时对账上一季挂着的押注")
    draft_page = body(src["match"], "private ModeHPageContent BuildDraftPageContent()")
    forbid(draft_page, "AppendCashBetRow(page);",
           "[页面] 选人页不显示单场押注选择，押注应放在每场开打前页面")
    need(body(src["match_pages"], "private ModeHPageContent BuildBriefPageContent()"), "AppendCashBetRow(page);",
         "[页面] 每场开打前的看盘页要挂押注行")
    need(body(src["match_pages"], "private ModeHPageContent BuildOddsPageContent()"), "AppendCashBetRow(page);",
         "[页面] 赔率页要挂押注行")
    for signature in ("private ModeHPageContent BuildBriefPageContent()", "private ModeHPageContent BuildOddsPageContent()"):
        need(body(src["match_pages"], signature), "carried != null ? FormatPayoutMultiplier(carried)",
             "[页面] 单挑重进也必须展示已锁本场的真实返还倍率")
    forbid(body(src["ui_flow"], "private void DecorateSettlementPage(ModeHPageContent page)"), "AppendCashBetRow(page);",
           "[页面] 结算页不得提前押尚未显示双方属性的下一场；押注只在赛前页")
    forbid(bet, "ModeHBetRevealView", "[页面] 赔率已在赛前展示，不再播放开盘动画")

    # ---- 9. 局内筹码 ----
    chips = src["chips"]
    player_path = bet + src["match_pages"] + src["ui_flow"] + group + src["match"]
    for call in ("ModeHCashBetService.TryReserve(", "ModeHCashBetService.TryReserveItems(", "ModeHItemBetStake.TryLock(",
                 "ModeHItemBetStake.Toggle(", "ItemBetPicker", "EconomyManager.Money"):
        forbid(player_path, call, "[筹码] 玩家入口只押筹码：流程里不得再从钱包押钱 / 押物品")
    forbid(src["ui"], "ItemBet", "[筹码] 押物品选择页已下线，不得留页面入口")
    start = re.search(r"const long SeasonStartingChips\s*=\s*(\d+)L;", config)
    cap = re.search(r"const long SeasonCashOutCap\s*=\s*(\d+)L;", config)
    if start is None or cap is None or int(start.group(1)) <= 0 or not 0 < int(cap.group(1)) <= 20000:
        errors.append("[筹码] 开局筹码必须为正，一季最多换的钱必须在 (0, 20000]（owner 定 2 万封顶）")
    reserve_chips = body(chips, "internal bool TryReserveChips(string runId, int matchIndex, int odds, long amount, out string failureReasonId,")
    need(reserve_chips, "previous.status == StatusReserved", "[筹码] 上一笔没结清不得再押")
    need(reserve_chips, "long chips = ChipsOf(previous, runId);", "[筹码] 换季从开局那一份起算，不带上一季的筹码")
    need(reserve_chips, "amount > MaximumChipStake(chips, odds, quotedWinPermille)", "[筹码] 锁盘按手上的筹码与本场报价复核上限")
    need(reserve_chips, "candidate.chips = chips - amount;", "[筹码] 押出去的从手上的筹码里扣")
    need(reserve_chips, "candidate.kind = KindChips;", "[筹码] 押筹码单列一种押法（旧版本读到会拒读，不会当成押金赔真钱）")
    need(reserve_chips, "candidate.payoutDenominator = denominator;", "[筹码] 冻结本场胜率分母")
    need(reserve_chips, "candidate.betSide = NormalizeBetSide(betSide);", "[筹码] 押哪一队写进账本")
    need(reserve_chips, "candidate.combatStarted = 0;", "[筹码] 新押注清掉上一笔的开战标记")
    need(reserve_chips, "candidate.settlementResult = 0;", "[筹码] 新押注不得继承上一场胜负")
    need(reserve_chips, "candidate.fee = 0;", "[筹码] 押筹码不收入场费")
    need(reserve_chips, "return Commit(previous, candidate, 0L, out failureReasonId);", "[筹码] 押筹码不动玩家的钱")
    need(body(chips, "internal static long ChipsOf(ModeHCashBetRecord record, string runId)"),
         "? Math.Max(0L, record.chips) : ModeHConfig.SeasonStartingChips;", "[筹码] 这一季没押过就是开局那一份")
    need(body(chips, "internal static long MaximumChipStake(long chips, int odds, int quotedWinPermille)"),
         "(long)Math.Min(chips, decimal.Floor((decimal)chips * denominator / numerator))",
         "[筹码] 单场上限：不超过手上的筹码，赢了拿回的也不超过手上的筹码")
    need(body(chips, "internal static long ChipShare(long chips, int percent, int odds, int quotedWinPermille)"),
         "return Math.Min(share, MaximumChipStake(chips, odds, quotedWinPermille));", "[筹码] 快捷档按本场上限封顶")
    need(body(chips, "internal static void SelectCustomStandingChips("),
         "Math.Max(0L, Math.Min(MaximumChipStake(ChipsFor(runId), odds, quotedWinPermille), amount));", "[筹码] 自选按手上的筹码与本场报价限幅")
    need(body(chips, "internal static long SeasonCashOutAmount(long chips)"),
         "Math.Max(0L, Math.Min(ModeHConfig.SeasonCashOutCap, chips - ModeHConfig.SeasonStartingChips))",
         "[筹码] 只换超过开局数的部分，不超过上限")
    ordered(settle, ["if (previous.kind == KindChips) delta = 0L;", "candidate.status = StatusSettled;",
                     "if (previous.kind == KindChips) candidate.chips = SaturatingAdd(previous.chips, gross);",
                     "Commit(previous, candidate, delta, out reason)"],
            "[筹码] 筹码输赢只动筹码，钱数为 0")
    need(body(service, "private static void AccumulateRunNet(ModeHCashBetRecord candidate, ModeHCashBetRecord previous, long gross)"),
         "if (previous.kind == KindChips) return;", "[筹码] 筹码不进按季净赚的钱数")
    ordered(refund, ["long delta = SaturatingAdd(",
                     "if (previous.kind == KindChips) { candidate.chips = SaturatingAdd(previous.chips, previous.amount); delta = 0L; }",
                     "Commit(previous, candidate, delta, out reason)"],
            "[筹码] 筹码退回筹码，不退成钱")
    cash_out = body(chips, "internal bool TryCashOutSeason(string runId, out long paid)")
    ordered(cash_out, ["previous.status == StatusReserved", "string.Equals(previous.cashedRunId, runId, StringComparison.Ordinal)",
                       "!string.Equals(previous.chipRunId, runId, StringComparison.Ordinal)) return false;",
                       "long amount = SeasonCashOutAmount(previous.chips);", "candidate.cashedRunId = runId;",
                       "Commit(previous, candidate, amount, out reason)"],
            "[筹码] 换钱每季至多一次：挂着一笔、换过、不是这一季的筹码都不换；先记账再发钱")
    need(decode, "record.kind > KindChips || !DecodeChips(root, record)", "[存档] 筹码字段声明了就必须合法")
    need(body(chips, "private static bool DecodeChips(BossRushJsonValue root, ModeHCashBetRecord record)"),
         "record.chips >= 0 && record.cashedAmount >= 0", "[存档] 筹码与已换金额不得为负")
    need(encode, "EncodeChips(sb, record);", "[存档] 筹码随账本落盘")
    encode_chips = body(chips, "private static void EncodeChips(StringBuilder sb, ModeHCashBetRecord record)")
    for key in ("chipRunId", "chips", "cashedRunId", "cashedAmount", "pendingChipRunId", "pendingChipAmount", "pendingChipTotal"):
        need(encode_chips, '\\"%s\\":' % key, "[存档] 筹码随账本落盘")
        need(body(chips, "private static bool DecodeChips(BossRushJsonValue root, ModeHCashBetRecord record)"), '"%s"' % key,
             "[存档] 筹码读档恢复")
    ordered(body(bet, "private void SettleCashBetForMatch(bool won)"),
            ["SettleReservedBet(CarriedBetForCurrentMatch(), won);", "CashOutSeasonChipsIfDue();"],
            "[筹码] 第六场结完当场换钱")
    due = body(bet, "private void CashOutSeasonChipsIfDue()")
    ordered(due, ["record.status == ModeHCashBetService.StatusReserved",
                  "string.Equals(season.runState.runId, record.chipRunId, StringComparison.Ordinal)",
                  "!HasFinalMatchReport(season)) return;", "ModeHCashBetService.TryCashOutSeason(record.chipRunId, out paid)"],
            "[筹码] 没打完六场、还有一笔没结清、不是这一季的筹码都不换")
    need(body(bet, "private static bool HasFinalMatchReport(ModeHSeasonDto season)"),
         "reports[i].matchIndex >= ModeHConfig.SeasonMatchCount", "[筹码] 打完六场 = 第六场有战报")
    ordered(reconcile, ["if (sameRun) return;", "finally", "CashOutSeasonChipsIfDue();"],
            "[筹码] 读档 / 换档 / 进图对账之后补换没换成的筹码")
    ordered(body(src["season"], "private void FinishSeason(string reasonId)"),
            ['TryPersistSeason("season_ended");', "CashOutSeasonChipsIfDue();", "RequestExit(ModeHExitReason.SeasonComplete, reasonId);"],
            "[筹码] 赛季收尾离场前再试一次换钱，本场总结才写得出换到多少")
    ordered(summary, ["if (record.status != ModeHCashBetService.StatusSettled) return string.Empty;",
                      "if (record.kind == ModeHCashBetService.KindChips)",
                      "anyMoney = true;\n            if (ModeHCashBetService.IsWinningRecord(record))"],
            "[筹码] 本场总结里筹码不计进「押注输赢」的钱数")
    need(season_net, "|| record.kind == ModeHCashBetService.KindChips", "[筹码] 名人堂净赚不把筹码当钱加")
    need(season_net, "ModeHCashBetService.SeasonCashOutAmount(ledger.chips)", "[筹码] 名人堂净赚按这一季筹码能换到的钱算")
    if chips.count("Commit(") != 4:
        errors.append("[筹码] 记账限于押筹码、当季兑付、登记欠款、补发欠款")
    ordered(cash_out, ["string.Equals(previous.pendingChipRunId, runId, StringComparison.Ordinal)",
                       "amount > long.MaxValue - previous.pendingChipTotal", "pending.pendingChipRunId = runId;",
                       "pending.pendingChipTotal += amount;", "Commit(previous, pending, 0L, out reason)"],
            "[筹码] 同一季只登记一次，累计不得溢出，登记时不动钱包")
    ordered(body(chips, "internal bool TryPayPendingChips(out long paid)"),
            ["candidate.pendingChipTotal = 0;", "Commit(previous, candidate, previous.pendingChipTotal, out reason)"],
            "[筹码] 欠款清零与对应入账同批提交")
    ordered(due, ["ModeHCashBetService.TryPayPendingChips(out paid)", "record.status == ModeHCashBetService.StatusReserved"],
            "[筹码] 新季下注不妨碍旧债补付")
    ordered(body(src["scene"], "private void BeginSeasonSetup("),
            ["ReconcileCashBetOnRestore();", "if (!CanReplaceChipSeason(ModeHProfilePersistence.LoadCurrent()))",
             'AbortSetup("chip_settlement_pending", false);', "ModeHRuntimeGates.SetRunOwnerActive(true);"],
            "[筹码] 未保存的最终战报不得被新季覆盖")
    need(body(src["ui_flow"], "private void ConfirmAbandonSeasonFromRecovery()"), "Body = DescribeAbandonedBets(),",
         "[恢复] 普通放弃确认应预览本次结算")
    need(body(src["recovery"], "private void PresentRecoveryFailure("), "Warning = DescribeAbandonedBets(),",
         "[恢复] 版本变化无法续赛也应使用同一份押注预览")

    # ---- 10. 名人堂比筹码 ----
    hall = src["hall"]
    hof_score = body(src["bet"], "private long ComputeGroupSeasonScore(out string tag)")
    need(hof_score, "ModeHCashBetService.ChipsFor(_runState.RunId)", "[名人堂] 筹码赛季记这一季最后的筹码")
    need(hof_score, "bool chipSeason = net == ModeHCashBetService.SeasonCashOutAmount(chips);",
         "[名人堂] 净赚里只有筹码换的钱才算筹码赛季；旧档里押过真钱的那一季仍记净赚")
    need(hof_score, "tag = chipSeason ? ModeHGroupHallOfFame.ChipTag : string.Empty;", "[名人堂] 筹码赛季带记号，和押真钱的旧赛季分开")
    need(hof_score, "return chipSeason ? chips : net;", "[名人堂] 筹码赛季的成绩不封顶（封顶的只是换钱）")
    hof_record = body(src["group"], "private ModeHHallOfFameRecordDto BuildGroupHallOfFameRecord()")
    ordered(hof_record, ["ComputeGroupSeasonScore(out seasonTag)", "record.anomalyId = seasonTag;"], "[名人堂] 入堂记录写成绩和筹码记号")
    forbid(hof_record, "ComputeGroupSeasonNet()", "[名人堂] 入堂成绩不得直接用封顶后的净赚")
    need(body(hall, "internal static bool IsChipRecord(ModeHHallOfFameRecordDto record)"),
         "IsGroupRecord(record) && string.Equals(record.anomalyId, ChipTag, StringComparison.Ordinal)",
         "[名人堂] 筹码赛季按记号认，旧记录不带记号")
    need(body(hall, "internal static bool TryDecodeScore("), "return parts.Length == 3", "[名人堂] 记分仍是三段，旧版本读得出、旧记录不用改")
    ordered(body(hall, "internal static int CompareRank("),
            ["if (chips != IsChipRecord(b)) return chips ? -1 : 1;", "if (chips && an != bn) return bn.CompareTo(an);",
             "if (aw != bw) return bw.CompareTo(aw);", "if (an != bn) return bn.CompareTo(an);"],
            "[名人堂] 筹码赛季在前、先比筹码再比押中场数；旧赛季照旧先比押中场数再比净赚")
    need(body(hall, "internal static bool TryGetBestChips("), "if (!IsChipRecord(records[i]) || !TryDecodeScore(",
         "[名人堂] 最高纪录只看筹码赛季，不把旧赛季的净赚当筹码")
    hof_page = body(src["group"], "private ModeHPageContent BuildGroupHallOfFamePageContent()")
    ordered(hof_page, ["card.Subtitle = ModeHGroupHallOfFame.IsChipRecord(record)", 'L10n.T("筹码 ", "Chips ") + FormatMoney(score)',
                       'L10n.T("净赚 ", "Net ") + FormatSignedMoney(score)'], "[名人堂] 筹码赛季写筹码，旧赛季仍写净赚")
    need(body(src["bet"], "private static string DescribeChipBalance(long chips)"), "+ DescribeBestChips();", "[名人堂] 赛前页押注行写上最高纪录")
    need(body(src["bet"], "private static string DescribeBestChips()"),
         "ModeHGroupHallOfFame.TryGetBestChips(ModeHHallOfFamePersistence.GetRecords(), out best)", "[名人堂] 最高纪录取自名人堂里的筹码赛季")
    return errors


def main():
    sources = dict((k, read(v)) for k, v in FILES.items())
    errors = check(sources)
    probes = [
        ("chips", "                    || string.Equals(previous.pendingChipRunId, runId, StringComparison.Ordinal)\n", ""),
        ("chips", "amount > long.MaxValue - previous.pendingChipTotal", "false"),
        ("chips", "pending.pendingChipRunId = runId;", ""),
        ("chips", "pending.pendingChipTotal += amount;", "pending.pendingChipTotal = amount;"),
        ("chips", "Commit(previous, pending, 0L, out reason)", "Commit(previous, pending, amount, out reason)"),
        ("chips", "candidate.pendingChipTotal = 0;", ""),
        ("chips", "Commit(previous, candidate, previous.pendingChipTotal, out reason)", "Commit(previous, candidate, 0L, out reason)"),
        ("bet", "ModeHCashBetService.TryPayPendingChips(out paid)", "false"),
        ("scene", "if (!CanReplaceChipSeason(ModeHProfilePersistence.LoadCurrent()))", "if (false)"),
        ("ui_flow", "Body = DescribeAbandonedBets(),", ""),
        ("recovery", "Warning = DescribeAbandonedBets(),", ""),
        ("service", "if (!paid && EconomyManager.Money == before)", "if (!paid)"),
        ("service", "moved = paid || EconomyManager.Money != before;", "moved = paid;"),
        ("service", "else if (delta > 0) moved = EconomyManager.Add(delta) || EconomyManager.Money != before;",
         "else if (delta > 0) moved = EconomyManager.Add(delta);"),
        ("service", "if (cash > 0 && before > long.MaxValue - cash) EconomyManager.Add(delta);", "EconomyManager.Add(delta);"),
        ("service", "bool restoreAccepted = slot >= 0 && _slot == slot;", "bool restoreAccepted = true;"),
        ("service", "if (!TryRecoverFaultedStore()) return;", ""),
        ("service", "CustomSliderSteps = 10000;", "CustomSliderSteps = 2147483647;"),
        ("service", "decimal.Floor((decimal)maximum * step / CustomSliderSteps)", "decimal.Floor((decimal)(maximum * step) / CustomSliderSteps)"),
        ("service", "Math.Max(0L, Math.Min(GetMaximumStandingAmount(MaximumStandingAmount, odds, quotedWinPermille), amount));", "amount;"),
        ("service", "(long)Math.Min(StakeAffordable(wallet), limit)", "(long)Math.Min(wallet, limit)"),
        ("service", "return Math.Min(share, GetMaximumStandingAmount(wallet, odds, quotedWinPermille));", "return share;"),
        ("bet", "ModeHCashBetService.StandingChipsFor(_runState.RunId, odds, LockedGroupWinPermille());", "ModeHCashBetService.StandingAmount;"),
        ("service", "Math.Max(ModeHConfig.CashBetEntryFeeMin, fee)", "fee"),
        ("service", "            if (!items && stake <= 0) return 0L;\n", ""),
        ("service", "return Commit(previous, candidate, -(amount + fee), out failureReasonId);",
         "return Commit(previous, candidate, -amount, out failureReasonId);"),
        ("service", "EconomyManager.Money - amount < fee", "false"),
        ("service", "if (EconomyManager.Money < fee)", "if (false)"),
        ("service", "                candidate.fee = fee;\n                return Commit(previous, candidate, -(amount",
         "                return Commit(previous, candidate, -(amount"),
        ("service", "                long delta = gross;\n", "                long delta = gross + previous.fee;\n"),
        ("service", "gross - previous.amount - previous.fee", "gross - previous.amount"),
        ("service", "if (quotedWinPermille > 0) return Math.Min(990, quotedWinPermille);", ""),
        ("service", 'ReadOptionalLong(root, "fee", out record.fee)', "true"),
        ("service", "|| record.fee < 0) return null;", ") return null;"),
        ("config", "CashBetEntryFeePermille = 50;", "CashBetEntryFeePermille = 0;"),
        ("group", "_groupLockedWinPermille = carried == null ? ModeHGroupOdds.WinPermille(mine, theirs)", "_groupLockedWinPermille = carried == null ? 500"),
        ("group", "carried.payoutDenominator > 0 ? carried.payoutDenominator", "carried.payoutDenominator > 0 ? 500"),
        ("service", "long fee = EntryFee(value, items: true);", "long fee = EntryFee(value);"),
        ("ui_flow", "record.payout - record.amount - record.fee", "record.payout - record.amount"),
        ("ui_flow", "-record.amount - record.fee", "-record.amount"),
        ("service", "decimal.Floor((decimal)wallet * denominator / numerator)", "decimal.Floor((decimal)wallet)"),
        ("service", "if (gross > long.MaxValue) return false;", ""),
        ("service", "candidate.payoutDenominator = denominator;", "candidate.payoutDenominator = 0;"),
        ("service", "TryComputeReservedPayout(previous, out gross)", "TryComputePayout(previous.amount, previous.odds, out gross)"),
        ("service", "candidate.settlementResult = won ? 1 : 2;", "candidate.settlementResult = 0;"),
        ("ui_flow", "            if (ModeHCashBetService.IsWinningRecord(record))\n", "            if (record.payout > 0)\n"),
        ("group", ": L10n.T(\"净赚 \", \"Net \") + FormatSignedMoney(score);",
         ": L10n.T(\"净赚 \", \"Net \") + FormatMoney(Math.Abs(score));"),
        ("slider", "slider.wholeNumbers = true;", "slider.wholeNumbers = false;"),
        ("service", "Math.Max(table, observed)", "Math.Min(table, observed)"),
        ("config", "CashBetHouseCutPermille = 80;", "CashBetHouseCutPermille = 0;"),
        # 表里的胜率偏低（赔多了）离线证明不了——公式对任何表都保证按表算是亏的，偏差只能靠实机分档统计与自动校准；
        # 这里只钉「胜率必须是 (0, 1000)‰ 的合法值」
        ("config", "{ 1000, 850, 700, 550, 420, 300 }", "{ 1000, 1850, 700, 550, 420, 300 }"),
        ("config", "ItemBetValuePermille = 500;", "ItemBetValuePermille = 1000;"),
        ("match", "ReserveStandingCashBet(); //", "//"),
        ("combat", "SettleCashBetForMatch(won);", ""),
        ("service", "if (previous.status != StatusReserved || previous.matchIndex != matchIndex",
         "if (previous.matchIndex != matchIndex"),
        ("service", "EconomyManager.Pay(new Cost(-delta), true, false)", "EconomyManager.Pay(new Cost(-delta), true, true)"),
        ("service", "if (cash > 0 && before > long.MaxValue - cash) EconomyManager.Add(delta);", "if (false) EconomyManager.Add(delta);"),
        ("service", "return Commit(previous, candidate, -fee, out failureReasonId);",
         "return Commit(previous, candidate, -value, out failureReasonId);"),
        ("service", "delta = won ? Math.Max(0L, Math.Min(winCash, gross - previous.amount)) : 0L;", "delta = won ? gross : 0L;"),
        ("service", "candidate.pendingItems = ModeHItemBetEntry.Encode(ModeHItemBetStake.DeliverPrizes(pending));", "candidate.pendingItems = string.Empty;"),
        ("service", "ModeHItemBetEntry.PrizeQuality(entries)", "ModeHConfig.MaxGameQuality"),
        ("service", "long delta = SaturatingAdd(previous.kind == KindItems ? 0L : previous.amount, previous.fee);",
         "long delta = SaturatingAdd(previous.amount, previous.fee);"),
        ("service", "long delta = SaturatingAdd(previous.kind == KindItems ? 0L : previous.amount, previous.fee);",
         "long delta = previous.kind == KindItems ? 0L : previous.amount;"),
        ("module", "ModeHCashBetService.ResetStaticCaches();", ""),
        ("module", "ModeHItemBetStake.ResetStaticCaches();", ""),
        ("scene", "        private void TryReturnRealStakeOnAbort(string context)\n        {\n",
         "        private void TryReturnRealStakeOnAbort(string context)\n        {\n            RefundCashBet(\"abort_\" + context);\n"),
        ("bet", "            if (carried != null)\n            {\n                // 押注跟着这一场走",
         "            if (false)\n            {\n                // 押注跟着这一场走"),
        ("service", "candidate.missingValue = ModeHItemBetStake.ForfeitLocked();", "candidate.missingValue = 0L;"),
        ("service", "if (_itemSnapshotRequired && !ModeHItemBetStake.CollectPlayerSnapshot(_slot)) return false;", ""),
        ("service", "if (previous.itemSettlement == 0)", "if (true)"),
        ("service", "_cashSnapshotRequired |= delta != 0;", "_cashSnapshotRequired = delta != 0;"),
        ("module", "ModeHCashBetService.Tick();", ""),
        ("ui_flow", "if (!TryResolveCashBetBeforeAbandon())", "if (false)"),
        ("bet", "|| FindCashBetReport(savedSeason, record) != null) return false;", ") return false;"),
        ("combat", "            ModeHCashBetService.TryMarkCombatStarted(_runState.RunId, _runState.MatchIndex);\n", ""),
        ("service", "                candidate.missingValue = 0;\n                candidate.combatStarted = 0;\n                candidate.fee = fee;\n                return Commit(previous, candidate, -(amount",
         "                candidate.missingValue = 0;\n                candidate.fee = fee;\n                return Commit(previous, candidate, -(amount"),
        ("match", "            try { ForfeitStartedCashBet(CarriedBetForCurrentMatch(), \"spectator_exit\"); }",
         "            try { }"),
        ("bet", 'if (record.combatStarted != 0) ForfeitStartedCashBet(record, "abandon_season");', "if (false) { }"),
        ("bet", 'if (record.combatStarted != 0) ForfeitStartedCashBet(record, "restore_other_run");', "if (false) { }"),
        ("group", "            ModeHCashBetRecord carried = RestoreCarriedGroupBetSide(); // 沿用押注", "            // 沿用押注"),
        ("group", "            if (IsGroupBetSideLocked(CarriedGroupBet())) return;", ""),
        ("group", "            if (CarriedGroupBet() != null) return;", ""),
        ("group", "if (left > 0 && carried == null && !CoopRosterLocked)", "if (left > 0 && !CoopRosterLocked)"),
        ("group", "bool sideOpen = !IsGroupBetSideLocked(carried);", "bool sideOpen = true;"),
        ("bet", "OnClick = open ? (Action)delegate { SelectGroupBetSide(red); } : null,",
         "OnClick = (Action)delegate { SelectGroupBetSide(red); },"),
        ("group", "carried != null ? FormatPayoutMultiplier(carried) : ModeHGroupOdds.FormatPayout(ResolveGroupWinPermille(_groupBetOnRed))",
         "ModeHGroupOdds.FormatPayout(ResolveGroupWinPermille(_groupBetOnRed))"),
        ("bet", "odds, amount, out failure,\n                    LockedGroupBetSide(), LockedGroupWinPermille()))",
         "odds, amount, out failure,\n                    LockedGroupBetSide()))"),
        ("service", "                candidate.betSide = NormalizeBetSide(betSide);\n                candidate.status = StatusReserved;\n                candidate.payout = 0;\n                candidate.settlementResult = 0;\n                candidate.kind = KindCash;",
         "                candidate.status = StatusReserved;\n                candidate.payout = 0;\n                candidate.settlementResult = 0;\n                candidate.kind = KindCash;"),
        ("service", 'if (root.TryGetInt("betSide", out value)) record.betSide = NormalizeBetSide(value);', ""),
        ("service", "                AccumulateRunNet(candidate, previous, gross);\n", ""),
        ("bet", "                        net = current.runNet;\n", ""),
        ("bet", "                if (bit != 0 && (counted & bit) != 0) continue;", ""),
        # ---- 9. 局内筹码 ----
        ("bet", "if (!ModeHCashBetService.TryReserveChips(_runState.RunId,", "if (!ModeHCashBetService.TryReserve(_runState.RunId,"),
        ("bet", "            long chips = ModeHCashBetService.ChipsFor(_runState.RunId);\n            ModeHOptionRow row",
         "            long chips = Duckov.Economy.EconomyManager.Money;\n            ModeHOptionRow row"),
        ("ui", "        HallOfFame = 6\n", "        HallOfFame = 6,\n        ItemBet = 7\n"),
        ("config", "SeasonCashOutCap = 20000L;", "SeasonCashOutCap = 200000L;"),
        ("config", "SeasonStartingChips = 10000L;", "SeasonStartingChips = 0L;"),
        ("chips", "return Commit(previous, candidate, 0L, out failureReasonId);", "return Commit(previous, candidate, -amount, out failureReasonId);"),
        ("chips", "long chips = ChipsOf(previous, runId);", "long chips = previous.chips;"),
        ("chips", "amount > MaximumChipStake(chips, odds, quotedWinPermille)", "amount > chips"),
        ("chips", "candidate.chips = chips - amount;", "candidate.chips = chips;"),
        ("chips", "candidate.kind = KindChips;", "candidate.kind = KindCash;"),
        ("chips", "                candidate.combatStarted = 0;\n", ""),
        ("chips", "                candidate.betSide = NormalizeBetSide(betSide);\n", ""),
        ("chips", "candidate.fee = 0;", "candidate.fee = EntryFee(amount);"),
        ("chips", "? Math.Max(0L, record.chips) : ModeHConfig.SeasonStartingChips;", "? Math.Max(0L, record.chips) : EconomyManager.Money;"),
        ("chips", "(long)Math.Min(chips, decimal.Floor((decimal)chips * denominator / numerator))", "chips"),
        ("chips", "return Math.Min(share, MaximumChipStake(chips, odds, quotedWinPermille));", "return share;"),
        ("chips", "Math.Max(0L, Math.Min(MaximumChipStake(ChipsFor(runId), odds, quotedWinPermille), amount));", "amount;"),
        ("chips", "Math.Max(0L, Math.Min(ModeHConfig.SeasonCashOutCap, chips - ModeHConfig.SeasonStartingChips))",
         "Math.Max(0L, chips - ModeHConfig.SeasonStartingChips)"),
        ("chips", "Math.Max(0L, Math.Min(ModeHConfig.SeasonCashOutCap, chips - ModeHConfig.SeasonStartingChips))",
         "Math.Max(0L, Math.Min(ModeHConfig.SeasonCashOutCap, chips))"),
        ("chips", "                    || string.Equals(previous.cashedRunId, runId, StringComparison.Ordinal)\n", ""),
        ("chips", "if (string.IsNullOrEmpty(runId) || previous.status == StatusReserved\n", "if (string.IsNullOrEmpty(runId)\n"),
        ("chips", "                candidate.cashedRunId = runId;\n", ""),
        ("chips", "record.chips >= 0 && record.cashedAmount >= 0", "true"),
        ("service", "if (previous.kind == KindChips) delta = 0L;", ""),
        ("service", "                if (previous.kind == KindChips) candidate.chips = SaturatingAdd(previous.chips, gross);\n", ""),
        ("service", "                if (previous.kind == KindChips) return; // 筹码不是钱", "                // 筹码不是钱"),
        ("service", "candidate.chips = SaturatingAdd(previous.chips, previous.amount); delta = 0L; }", "candidate.chips = SaturatingAdd(previous.chips, previous.amount); }"),
        ("service", "record.kind > KindChips || !DecodeChips(root, record)", "record.kind > KindChips"),
        ("service", "                EncodeChips(sb, record);\n", ""),
        ("bet", "            CashOutSeasonChipsIfDue(); // 第六场结完当场换钱", "            // 第六场结完当场换钱"),
        ("bet", "                    || !HasFinalMatchReport(season)) return;", "                    ) return;"),
        ("bet", "reports[i].matchIndex >= ModeHConfig.SeasonMatchCount", "reports[i].matchIndex >= ModeHConfig.FirstMatchIndex"),
        ("bet", "                CashOutSeasonChipsIfDue(); // 押注都结清之后", "                // 押注都结清之后"),
        ("season", "                CashOutSeasonChipsIfDue(); //", "                //"),
        ("ui_flow", "            if (record.kind == ModeHCashBetService.KindChips)\n                return L10n.T(\" · 押 \"",
         "            if (false)\n                return L10n.T(\" · 押 \""),
        ("bet", "                    || record.kind == ModeHCashBetService.KindChips // 筹码不是钱", "                    // 筹码不是钱"),
        ("bet", "net = ModeHCashBetService.SaturatingAdd(net, ModeHCashBetService.SeasonCashOutAmount(ledger.chips));",
         "net = ModeHCashBetService.SaturatingAdd(net, ledger.chips);"),
        ("bet", "return chipSeason ? chips : net;", "return chipSeason ? ModeHCashBetService.SeasonCashOutAmount(chips) : net;"),
        ("bet", "bool chipSeason = net == ModeHCashBetService.SeasonCashOutAmount(chips);", "bool chipSeason = true;"),
        ("bet", "tag = chipSeason ? ModeHGroupHallOfFame.ChipTag : string.Empty;", "tag = string.Empty;"),
        ("bet", "ModeHCashBetService.ChipsFor(_runState.RunId) : ModeHConfig.SeasonStartingChips;", "ModeHConfig.SeasonStartingChips : ModeHConfig.SeasonStartingChips;"),
        ("group", "ComputeGroupSeasonScore(out seasonTag)", "ComputeGroupSeasonNet()"),
        ("group", "record.anomalyId = seasonTag;", "record.anomalyId = string.Empty;"),
        ("hall", "            if (chips != IsChipRecord(b)) return chips ? -1 : 1;\n", ""),
        ("hall", "            if (chips && an != bn) return bn.CompareTo(an);\n", ""),
        ("hall", "IsGroupRecord(record) && string.Equals(record.anomalyId, ChipTag, StringComparison.Ordinal)", "IsGroupRecord(record)"),
        ("hall", "return parts.Length == 3", "return parts.Length >= 3"),
        ("hall", "if (!IsChipRecord(records[i]) || !TryDecodeScore(", "if (!TryDecodeScore("),
        ("group", "card.Subtitle = ModeHGroupHallOfFame.IsChipRecord(record)", "card.Subtitle = false"),
        ("bet", "\n                + DescribeBestChips();", ";"),
        ("bet", "if (!ModeHGroupHallOfFame.TryGetBestChips(ModeHHallOfFamePersistence.GetRecords(), out best)) return string.Empty;",
         "best = 0L;"),
    ]
    for key, before, after in probes:
        if sources[key].count(before) != 1:
            errors.append("[探针] 锚点失效：%s %r" % (FILES[key], before))
            continue
        mutated = dict(sources)
        mutated[key] = sources[key].replace(before, after, 1)
        if not check(mutated):
            errors.append("[探针] 变异没被拦住：%s %r → %r" % (FILES[key], before, after))
    if errors:
        print("ModeHCashBetGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("ModeHCashBetGuard: PASS（数值、校准方向、资金顺序、至多一次、旧档押钱 / 押物品、押注沿用、接线、局内筹码、名人堂比筹码；%d 个内存变异探针）" % len(probes))
    return 0


if __name__ == "__main__":
    sys.exit(main())
