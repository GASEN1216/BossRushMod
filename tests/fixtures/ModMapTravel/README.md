# 快速出发交易

运行 `python tools/run_runtime_regressions.py --fixtures ModMapTravel`。

编译完整的 ModMapTravelRuntimeModule、ModMapTravelCatalog 和 BossRushMoneyTransfer。从源码提取五图 CanEnter、万间 CanTravel、宿主 ValidationHasActiveMode 以及选图的 Confirm、Alive。交互通过手动推进确认协程完成。Unity 对象和加载、会话创建和销毁、存档、钱包、UI 是替身。钱包按官方支付顺序在账户通知、剩余现金和支付通知处保留故障注入点。每次模拟离场会销毁会话对象。

另链接真实 BossRushPacks 和 BossRushPackAttributes。每张图单独提供一份符合最低资源版本的 pack.json，验证只开放本图。确认窗口打开后取消勾选、再从安装清单移除该包，确认时必须拒绝出发、没有付款尝试且余额不变。测试结束还原合集态。仅模拟官方安装清单和根目录定位，测试清单写在夹具独立输出目录。

从生产文件提取完整的 ModMapTravelData。分槽存储替身记录写入尝试，模拟同槽重读、回档、切槽和读取失败后的写屏障。望月川首次钉牌、原地重钉、重读后重钉都要再次提交，且只保留一个地图 ID，保留其他地图和槽位，钱包余额不变。回档后仍可补钉，读不出的记录不得覆盖。这组检查覆盖运行时提交，不验证游戏内交互物体和实际落盘。

同一工程还把生产 ModMapTravelPersistence 提取到 TravelStorage 命名空间，直接编译共享 JSON 编解码、BossRushSlotJsonStore、BossRushSaveCoordinatorEngine 和 BossRushSaveFileThrottle。独立用例用内存模拟官方 SavesSystem 的缓存、整档快照、采集事件和忙碌状态。检查出击时重钉仅写入并回读路牌键，回基地后合并写盘。模拟一次写入无效，验证回读不符返回失败，重钉时重读原槽并保留其他地图。再检查未知版本保护、官方保存忙碌时的延后采集、切槽取消旧请求及退订。

万间重钉必须再次调用 PinSignpost，不能写入共享路牌记录或扣款。万间另验钉牌之前禁止付费、钉牌失败不解锁、万间档案换槽与关停、确认中途缺失场景资源不扣款。路牌开放状态走万间档案的 signpost，夹具提供内存档案，实际写入失败和重载由 MyriadPersistence 验证。

逐图检查预读互斥、扣费后的短暂等待、界面关闭、纯账户与混合支付、现金支付、扣款前后通知故障、部分扣款、基地失败、长时间等待后失败、退款服务拒绝及重试、重入、回执串单、换档和成功回程。真实场景的装配完成时机由 ModMapTravelGuard 核对，实际进图、UI 与游戏经济系统仍需隔离副本验证。
