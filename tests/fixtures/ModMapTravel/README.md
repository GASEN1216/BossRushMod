# 快速出发交易

运行 `python tools/run_runtime_regressions.py --fixtures ModMapTravel`。

编译完整的 ModMapTravelRuntimeModule、ModMapTravelCatalog 和 BossRushMoneyTransfer。从源码提取四图 CanEnter、宿主 ValidationHasActiveMode 以及选图的 Confirm、Alive。交互通过手动推进确认协程完成。Unity 对象和加载、会话创建和销毁、存档、钱包、UI 是替身。钱包按官方支付顺序在账户通知、剩余现金和支付通知处保留故障注入点。每次模拟离场会销毁会话对象。

另链接真实 BossRushPacks 和 BossRushPackAttributes。每张图单独提供一份符合最低资源版本的 pack.json，验证只开放本图。确认窗口打开后取消勾选、再从安装清单移除该包，确认时必须拒绝出发、没有付款尝试且余额不变。测试结束还原合集态。仅模拟官方安装清单和根目录定位，测试清单写在夹具独立输出目录。

逐图检查预读互斥、扣费后的短暂等待、界面关闭、纯账户与混合支付、现金支付、扣款前后通知故障、部分扣款、基地失败、长时间等待后失败、退款服务拒绝及重试、重入、回执串单、换档和成功回程。真实场景的装配完成时机由 ModMapTravelGuard 核对，实际进图、UI 与游戏经济系统仍需隔离副本验证。
