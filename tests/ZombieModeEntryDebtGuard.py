"""Guard: 丧尸模式入场回滚不再吞掉玩家的入场费与邀请函（CR-2026-09-11-019）。

## 为什么要有这份

入场先扣邀请函、再扣现金，任一后续步骤失败就要把两样退回去。但退款发生在**切图途中**：
`EconomyManager` 是场景里的 MonoBehaviour，卸场景那一刻 `Instance` 已被销毁，
官方 `Add` 直接 `return false`；`ItemAssetsCollection.InstantiateSync` 在资源未就绪时返回 null。
修复前两处都把返回值丢掉，还在 `finally` 里无条件清事务状态，于是玩家花掉的入场费与邀请函
**永久蒸发**，而且没有任何地方记得欠了他。

修复后的结构由本守卫钉住：

1. **账本是模块自有类型**（AGENTS 4.15）：退款与欠账的算法在 `ZombieModeEntryDebt`，
   `ZombieModeRuntimeModule` 根据账本结果清理它持有的入场事务状态，宿主只保留转发；
2. **不吞**：宿主两处退款都必须先看账本返回值，返回 false 就 `return`（保留事务状态待重试），
   绝不能再出现无条件清状态的 `finally`；
3. **落存档**：两个原始类型 key（SCHEMA+，老档读出 0），写入一律回读核对
   （官方 `SavesSystem.Save` 在没有当前存档文件时只打日志就返回）；
4. **先送达再销账**：支付前确认回执可写，支付后再采集资产、登记收据、销旧账；邀请函逐张核实送达；
5. **接得回来**：订阅官方 `OnEconomyManagerLoaded` 与 `OnAfterLevelInitialized`（命名方法、幂等、成对退订），
   另在每次入场扣款前顺手结一次账。

它证明的是接线与顺序；真实的切图时序、ES3 落盘与官方送达仍要实机 smoke。
行为本身由执行回归 `tests/fixtures/ZombieModeEntryDebt` 逐条断言。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tests'))
from cs_source_util import clean_source

LEDGER = 'ZombieMode/ZombieModeEntryDebt.cs'
ENTRY = 'ZombieMode/ZombieModeEntryHostBridge.cs'
MODULE = 'ZombieMode/ZombieModeRuntimeModule.cs'
MANIFEST = 'compile_official.bat'
RUNNER = 'tools/run_runtime_regressions.py'

errors = []


def read(rel):
    path = ROOT / rel
    if not path.exists():
        errors.append('读不到 ' + rel)
        return ''
    return clean_source(path.read_text(encoding='utf-8-sig'))


def body(src, signature, label):
    start = src.find(signature)
    if start < 0:
        errors.append('%s 找不到 %s' % (label, signature))
        return ''
    opening = src.find('{', start)
    if opening < 0:
        errors.append('%s 的 %s 没有块体' % (label, signature))
        return ''
    depth = 0
    for i in range(opening, len(src)):
        if src[i] == '{':
            depth += 1
        elif src[i] == '}':
            depth -= 1
            if depth == 0:
                return src[start:i + 1]
    errors.append('%s 的 %s 花括号不配对' % (label, signature))
    return ''


def require(haystack, needle, why):
    if needle not in haystack:
        errors.append('%s（找不到 %r）' % (why, needle))


def forbid(haystack, needle, why):
    if needle in haystack:
        errors.append('%s（不该出现 %r）' % (why, needle))


ledger = read(LEDGER)
entry = read(ENTRY)
module = read(MODULE)
manifest = (ROOT / MANIFEST).read_text(encoding='utf-8', errors='ignore')
runner = (ROOT / RUNNER).read_text(encoding='utf-8')

# ---- 1. 存档 key 冻结且互不相同 ----
keys = dict(re.findall(r'internal const string (\w+Key) = "([^"]+)";', ledger))
if keys.get('CashKey') != 'BossRush_ZombieMode_RefundDebt_Cash':
    errors.append('现金欠账的存档 key 变了（发布后冻结）：%r' % keys.get('CashKey'))
if keys.get('InvitationKey') != 'BossRush_ZombieMode_RefundDebt_Invitations':
    errors.append('邀请函欠账的存档 key 变了（发布后冻结）：%r' % keys.get('InvitationKey'))

for key in ("Owner", "CashReceipt", "InvitationReceipt"):
    if keys.get(key + "Key") != "BossRush_ZombieMode_RefundDebt_" + key + "_v1":
        errors.append("欠账所有者或回执键变更: " + key)

# ---- 2. 写入必须回读核对 ----
write = body(ledger, "private bool WriteDebt(", LEDGER)
for token in ("SavesSystem.Save<long>(CashKey, amount);", "SavesSystem.Save<int>(InvitationKey, checked((int)amount));",
              "return LoadDebt() == amount;"):
    require(write, token, "欠款金额必须按旧键类型写入并回读")
write_receipt = body(ledger, "private bool WriteReceipt(", LEDGER)
require(write_receipt, "return SavesSystem.KeyExisits(receiptKey) && SavesSystem.Load<long>(receiptKey) == value;",
        "支付前后每次写入回执都须核对键和值")

# ---- 3. 只允许展示读取退化到 0；修改前不得吞掉读取故障 ----
read_debt = body(ledger, "private long LoadDebt()", LEDGER)
for token in ("Math.Max(0L, SavesSystem.Load<long>(CashKey))", "Math.Max(0, SavesSystem.Load<int>(InvitationKey))"):
    require(read_debt, token, "负数应按空账读取")
forbid(read_debt, "catch", "加载欠款时不能把读取异常伪装成零")
require(body(ledger, "internal long Read()", LEDGER), "catch (Exception e)", "展示读取必须 no-throw")
flush = body(ledger, "internal void FlushPending()", LEDGER)
if not 0 <= flush.find("long owed = LoadDebt();") < flush.find("Reconcile(owner, ref owed);"):
    errors.append("增量写入前必须确认旧欠款可读")
require(flush, "!pending.ContainsKey(owner)", "重试必须绑定原档身份")

# ---- 4. 退款：先核对账户变动和实物交付，未交付交给原档 ----
refund_cash = body(ledger, "internal static bool RefundCash(", LEDGER)
require(body(ledger, "private static bool TryAddCash(", LEDGER), 'BossRushMoneyTransfer.TryAdd(amount, "ZombieMode")',
        "退款必须复用能辨别到账后通知异常的转账接口")
require(refund_cash, "!TryAddCash(amount)) return Cash.Book(amount, boundOwner);", "现金未交付必须挂到原档")
refund_inv = body(ledger, "internal static bool RefundInvitation(", LEDGER)
require(refund_inv, "!TryDeliverInvitation(out capture)) return Invitations.Book(1, boundOwner);",
        "邀请函未交付必须挂到原档")

# ---- 5. 支付前检查回执可写；支付后先采集再销账 ----
settle = body(ledger, "internal bool Settle()", LEDGER)
for call in ("if (!TryAddCash(owed)) return false;", "if (!TryDeliverInvitation(out capture)) return false;"):
    if not 0 <= settle.find("if (!WriteReceipt(0L)) return false;") < settle.find(call) < settle.find("state.DeliveredAgainst = owed;"):
        errors.append("交付必须先检查可写，未送达时停下，不得销账: " + call)
reconcile = body(ledger, "private bool Reconcile(", LEDGER)
if not 0 <= reconcile.find("state.Capture();") < reconcile.find("!WriteReceipt(receipt)") < reconcile.find("!WriteDebt(remaining)") < reconcile.find("!WriteReceipt(0L)"):
    errors.append("必须按资产快照、付款回执、销旧账、清回执的顺序提交")
require(reconcile, "long remaining = cash ? 0L : receipt - 1;", "邀请函每张独立确认")
require(reconcile, "if (owed != state.Target)", "写后读取异常不得重复累计同一增量")
require(body(ledger, "private static void CaptureCash()", LEDGER), "EconomyManager.Instance.GenerateSaveData()", "结账采集真实余额")
deliver = body(ledger, "private static bool TryDeliverInvitation(", LEDGER)
for token in ('if (!StorageReady()', 'ItemAssetsCollection.GetPrefab(', 'if (refund == null) return false;',
              'if (HasDeliveryReceipt(refund, instanceId, firstNewTree, out capture)) return true;', 'refund.DestroyTree();'):
    require(deliver, token, '邀请函交付必须门控、核对并清理未交付实例')
receipt = body(ledger, 'private static bool HasDeliveryReceipt(', LEDGER)
for token in ('refund.GetCharacterItem()', 'refund.InInventory', 'ItemAgent.AgentTypes.pickUp',
              'agent.GetComponent<InteractablePickup>() != null', 'tree.rootInstanceID == instanceId'):
    require(receipt, token, '回执核对必须覆盖背包/仓库/可拾取落地物/缓冲区')

# ---- 6. 订阅：命名方法、幂等、成对退订 ----
attach = body(ledger, 'internal static void Attach()', LEDGER)
require(attach, 'if (subscribed) return;', '订阅必须幂等（AGENTS 4.6）')
require(attach, 'EconomyManager.OnEconomyManagerLoaded += OnEconomyLoaded;', '订阅官方「经济加载完成」')
detach = body(ledger, 'internal static void Detach()', LEDGER)
require(detach, 'EconomyManager.OnEconomyManagerLoaded -= OnEconomyLoaded;', '必须成对退订')
require(attach, 'LevelManager.OnAfterLevelInitialized += OnLevelReady;', '经济 Awake 之后还要在关卡就绪补偿')
require(detach, 'LevelManager.OnAfterLevelInitialized -= OnLevelReady;', '关卡事件必须成对退订')
for event, handler in (("OnCollectSaveData", "FlushPending"), ("OnSetFile", "ForgetCurrentOwner")):
    require(attach, f"SavesSystem.{event} += {handler};", "存档事件未订阅")
    require(detach, f"SavesSystem.{event} -= {handler};", "存档事件未退订")
require(detach, 'subscribed = false;', '退订后复位标志')
if re.search(r'OnEconomyManagerLoaded\s*[+-]=\s*(?:delegate|\()', ledger):
    errors.append('订阅不许用 lambda / 匿名委托：退订退不掉（AGENTS 4.6）')

# ---- 7. 宿主只做转发，且不再无条件清事务状态 ----
host_cash = body(entry, 'private void RefundZombieModeCashIfNeeded()', ENTRY)
require(host_cash, 'module.RefundZombieModeCashIfNeeded();', '宿主现金退款入口必须转发给 RuntimeModule')
forbid(host_cash, 'EconomyManager', '现金经济与事务状态属于 RuntimeModule/债务账本')
module_cash = body(module, 'internal void RefundZombieModeCashIfNeeded()', MODULE)
require(module_cash, 'if (!ZombieModeEntryDebt.RefundCash(entryTransaction.CashWithheldAmount, entryTransaction.RefundOwner)) return;',
        'RuntimeModule 必须按账本返回值决定是否清事务状态')
forbid(module_cash, 'finally', '退款路径不许再有无条件清事务状态的 finally')
for token in ('entryTransaction.CashTemporarilyHeld = false;',
              'entryTransaction.CashWithheldAmount = 0L;',
              'runState.ConfirmedCashInvested = 0L;'):
    require(module_cash, token, '了结之后仍要清掉这一项事务状态：' + token)

host_inv = body(entry, 'private void RefundZombieModeInvitationIfNeeded()', ENTRY)
require(host_inv, 'module.RefundZombieModeInvitationIfNeeded();', '宿主邀请函退款入口必须转发给 RuntimeModule')
forbid(host_inv, 'ItemAssetsCollection', '实例化属于账本，宿主不该直接造物品（AGENTS 4.15）')
module_inv = body(module, 'internal void RefundZombieModeInvitationIfNeeded()', MODULE)
require(module_inv, 'if (!ZombieModeEntryDebt.RefundInvitation(entryTransaction.RefundOwner)) return;',
        'RuntimeModule 必须按账本返回值决定清不清事务状态')
forbid(module_inv, 'finally', '邀请函返还路径不许再有无条件清事务状态的 finally')
require(module_inv, 'entryTransaction.InvitationTemporarilyHeld = false;', '了结之后要清邀请函事务状态')

# ---- 8. 扣款前顺手结一次旧账 ----
host_commit = body(entry, 'private bool CommitZombieModeEntryResourcesShell(out ZombieModeFailureReason reason)', ENTRY)
require(host_commit, 'module.CommitZombieModeEntryResourcesShell(out reason)', '宿主资源提交入口必须转发给 RuntimeModule')
commit = body(module, 'internal bool CommitZombieModeEntryResourcesShell(out ZombieModeFailureReason reason)', MODULE)
settle_at = commit.find('ZombieModeEntryDebt.TrySettleAll();')
pay_at = commit.find('EconomyManager.Pay(')
if settle_at < 0:
    errors.append('入场扣款前要先把上一次欠下的现金/邀请函结清')
elif 0 <= pay_at < settle_at:
    errors.append('结清旧账必须排在本次扣款之前')

if not 0 <= commit.find("entryTransaction.RefundOwner = ZombieModeEntryDebt.PrepareOwner();") < pay_at:
    errors.append("暂扣前必须绑定原档退款身份")
for token in ("ItemUtilities.GetItemCount(BossRushItemIds.ZombieTideInvitation) >= before",
              "beforeMoney - Duckov.Economy.EconomyManager.Money", "beforeCash - Duckov.Economy.EconomyManager.Cash",
              "entryTransaction.CashWithheldAmount = debited;", "if (debited != pendingCash)"):
    require(commit, token, "确认扣款异常时必须核验实扣资产")

# ---- 9. 模块生命周期 ----
require(body(module, 'public override void OnAwake(ModBehaviour owner)', MODULE),
        'ZombieModeEntryDebt.Attach();', '运行时模块启动时接上账本')
require(body(module, 'public override void OnDestroy()', MODULE),
        'ZombieModeEntryDebt.ResetStaticCaches();', '运行时模块销毁时退订账本')

# ---- 10. 登记 ----
if 'ZombieMode\\ZombieModeEntryDebt.cs' not in manifest:
    errors.append('账本没登记进 compile_official.bat（源码在但不会被编译）')
if '"ZombieModeEntryDebt"' not in runner:
    errors.append('执行回归没登记进 tools/run_runtime_regressions.py')

if errors:
    for e in errors:
        print('  - ' + e)
    print('ZombieModeEntryDebtGuard: FAIL')
    raise SystemExit(1)

print('ZombieModeEntryDebtGuard: PASS（旧键及回执冻结、写入回读、读失败禁止覆盖；'
      '付不出去落账本、落不下如实返回 false；结账先到账再销账、邀请函逐张推进；'
      '订阅命名方法且幂等成对；宿主只转发且不再无条件清状态；扣款前先结旧账；编译清单与回归清单已登记）')
