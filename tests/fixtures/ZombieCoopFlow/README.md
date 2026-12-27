# 丧尸模式联机个人资源回归

聚合入口：`python tools/run_runtime_regressions.py --filter ZombieCoopFlow`。

逐字提取生产 `ZombieModeRuntimeModule_Coop` 的有效参与者判定、开局／奖励准备屏障、安全区与撤离全员判定、个人收益收据、原资产钱包和入场退款队列，联结原奖励污染计算、Boss 波判定及撤离现金入口。提取来源与 SHA-256 写入 `Build/runtime-regressions/ZombieCoopFlow/source-hashes.txt`。

2026-10-16：撤离方法使用原生产文件的 using 声明独立编译，不能再由共用生成头掩盖缺失命名空间。真实 `BuildCoopHostWaiting` 与共享 `BossRushUIDepth.ApplyButtonDepth` 原方法一同编译、执行；验证创建等待按钮、隐藏选择面板、实际委托可再次打开确认且资格撤销后不再调用。原生 UI 对象、贴图和底层 ApplyDepth 绘制仍为明确隔离边界；不声称真实画面通过。完整真实 Delivery 子组仍独立执行 8 条断言并核本次 TargetPath。

覆盖 16 人动态参与者、死亡／断线／拒绝入场、选择准备、各人收益、重复结算、延迟收据、换槽隔离、切回原槽后领取与同一退款重复请求去重。钱包、NPC、Unity 对象、传输及个人存储都是内存替身，不读取玩家存档，不启动游戏。

结果属于 L2；不能证明原生库存寄存、真实场景加载、区域伤害、临时服务交互、物理掉落及 Steam 房间稳定性。真实操作步骤见 `docs/reports/testing/2026-10-13-联机全量适配验收.md`。

2026-10-20 首次入场恢复：夹具进一步执行生产 `ShowZombieModeCashInvestmentPrompt`、`AbortInitialization`、`RestoreInputState` 和完整 `ApplyCoopZombieWorld` 确认回调。UI 绘制端点在取得模拟输入租约后注入一次初始化异常，验证原 Show 立即释放输入、销毁半成品，准入解除未收费的 pending 并在同一局一秒后重建；旧 UI 回调不能收费。角色或 CharacterItem / Inventory / Slots 尚未装配时先等待；确认后暂缺本体仅保存尚未提交的意图，原本体恢复时收费与个人初始化各派发一次。原 body、物品根、Core、场景绑定、房间或世界结束使待确认意图失效，实际初始化返回失败或事件订阅、HUD、Starter UI 创建抛异常时均退出 pending、先通知 decline，再委托原 owner 以 InitializationFailed 清理，本局不会重新收费、转存或发信标。生产 InitializeCoopZombiePersonalRun 和 HUD Create/Cleanup 也直接提取执行；HUD 在 Run-only 登记前失败时立即销毁本次 root 并清字典。

本组 UI `Initialize`、输入租约接收器、收费、物品迁移／发信标、事件订阅及 Starter 绘制为明确的故障／计数端点；生产个人初始化的顺序、异常捕获、原 owner cleanup 派发和 HUD 半成品回收是真实执行代码，未声称执行 Unity 布局、官方资产装配、实际扣款或物品树迁移。原 owner 回滚转存、退款和 Run-only 逆序清理由 ZombieModeHostOwners 的源链接回归单独执行。UI 异常卡住同局入口是可执行证实的缺陷；玩家此次首次进入投诉尚无 L3 日志证明由同一个异常触发。隔离副本负向证据在 `Build/zombie-entry-negative-20261020/`：分别破坏 UI 失败恢复、输入释放、旧回调序号、待提交保存、原 body / root / Core 与场景绑定校验、已付费初始化异常捕获／owner cleanup 和未登记 HUD 销毁，要求对应执行断言转红，并按原字节恢复后重跑转绿。

本轮 2026-10-13 边界补充：钱包键冻结为 room:asset:abs(run)，当前 room 收据查自己的资产和 run；相同数字 run 跨房互不覆盖。个人实际 cash 清零后观察原钱包 MaxWave，并成功 Report 原 Campaign lease 才置 Extracted；世界 SuccessExit 先到不能 ACK 欠款。Tracker 真合同实现由 CampaignPlayability 单独验证，本夹具 adapter 记录原 lease 和波数，验证新局 99 波不污染旧局 5 波。原 client projection 失去 room/role 后调用既有 cleanup，冻结钱包仍可补账；真实 run-only cleanup 顺序由 ZombieModeHostOwners 链接。

周期 starter/reward-done 改用显式 repeat 路径，真实 SendCoopZombieCommand 现与 OnUpdate 一起提取执行；两个同样的手动 beacon 仍记录两次 Request。传输边界只记录选择的接口，不实现恒真去重；实际完整 Channel 的去重、lease 与 ACK 由 CoopProtocol 执行。当前 61 条断言通过，个人收据/退款和钱包结算不加世界绑定门。

2026-10-16 M04/M06：新增真实撤离资格、Starter 确认／提交、Select、Finalize、host skip、个人退款、迟加入 admission 与实际确认选项方法。断线撤离仅按最后真实圈内／倒计时资格，发原资产的完整已获得点数。选流派先发真实 starter 意图，只有房主确认该原资产后才调用原完整 pack；房主先跳过则回滚原库存转存并退全部暂扣现金／邀请函。退款失败保留原资产债务，换槽不发，恢复原槽重试恰好一次。新局到来先结清旧未确认入口；本场被跳过者下一场可选择。Active 中未被显式跳过的合法迟加入仍沿原付款、选择、host 确认和完整开局包参与后续玩法。只有被显式 skip 的本场玩家及非原确认资产拒绝个人准入；已暂扣的 skip 收据完整退款。仅选择在途不能提前把个人运行态推进 Active。

客端执行真实 host StarterReady 数组同步和 Campaign getter，离线／当前 Active 无要求，错误 run 或新槽不继承旧资格。房主等待页继续持有实际 KeepCoopHostStartChoice 判据，取消共享确认后可再次人工点击；真实 Show 的 anchor、token 与生命周期撤销分别记录。具体 Canvas 创建、输入租约、动画与 Unity 销毁仍属 L1，未作 L3。Grant 工厂、Rollback 外层、EntryDebt 的钱包／存盘接收器是显式计数／故障边界，不在此夹具复造原物树；真实转存／回滚另由 AuditModeLifecycle/transfer 执行。实际入口的 Execute→Register 与 ApplyWorld→Admission 调用由结构守卫钉住，不把这个派发适配器说成完整网络协议。

主组通过后顺序执行真实个人交付子组：同份 Complete、OnUpdate、Apply、钱包结算，链接完整 `CoopPersonalDelivery.cs` 和 codec。在线原资产必须实际提交并 ACK；离线合格者欠账保留，同时允许在线成员推进原生返程边界。新 generation 与未绑定世界不阻止既有永久收据重试；新槽拒收无 ACK，原槽重连后完整 7+7+7 净化点现金结算，重复包不增量。仅传输与原生返程函数采用内存边界，实际磁盘现金、Unity 清理和原生场景到达仍需 L3。

2026-10-18 联机审核补充：主组直接提取并执行生产 `SendCoopZombieCommand`、完整 `ExecuteCoopZombieCommand`、完整 `ApplyCoopZombieWorld`、安全区及撤离镜像、`RollZombieModeRewardOptions` 和奖励视图 `Select`。命令经过真实 codec 往返，验证同一场景内跨局、跨波迟到命令被拒绝，当前奖励重复消息只应用一次，starter / decline 保持当前局迟加入语义，未准入观察者不能部署世界安全区。客端下一局更换资产时清空上一局参与表；撤离提示不会因重复快照重建，倒计时开始时收起，取消后仅重开一次，退出阶段销毁旧区域；迟加入客端使用快照里的房主实际撤离坐标。已有安全圈跟随房主替换后的中心。实际重新 roll 奖励后，旧卡片回调不能消费下一组奖励；当前卡片仍可选择，换资产或离开奖励阶段时拒绝旧输入。

新增链接中的角色/场景加载、NPC 与世界特效工厂、UI 绘制、奖励目录数据、完整开局包和击杀奖励辅助为明确宿主边界；不声称这些替身证明原生场景或击杀效果正确。可靠个人交付子组继续执行原完整 Delivery。负向验证在 `Build/zombie-coop-negative-20261018/` 隔离副本执行，分别拆掉 run、wave、参与资格、cohort reset、撤离提示去重、安全圈移动及奖励 UI token 更新，要求实际回归在对应断言转红并按字节恢复。

本轮还执行完整投资回调，验证房主结束局时取消尚未确认的个人投资，旧回调不收费、不撤销下一局的待确认事务；重复确认只提交一次，场景 token 变更时不接受旧回调。特殊/精英技能派发器与 Harasser 实际 Tick/命中逻辑使用生产代码，验证房主死亡后仍追击已准入活人，近处观察者不成为靶点，客端不独立释放世界技能。

联机身份检查直接提取 `CaptureCoopZombieRunLease`、`IsCoopZombieRunLeaseCurrent`、`IsZombieModeRunValid`、`TickZombieMode` 和目标场景等待及其身份检查。覆盖房主断房、换房、失去房主角色、客端换房和单机加入房间；旧身份恢复也不能复活旧局。生产 retirement 只调用一次原宿主 cleanup，先于世界 tick；已发的个人永久收据、原资产退款与原 room 钱包保留。此处 cleanup 接收端为显式计数边界，完整 run-only 对象/协程清理由 `ZombieModeHostOwners` 执行真实宿主链证明。等待加载的旧入口在租约或 entrySequence 变化后终止，保留后续入场标记。Harasser 夹具另执行完整扫段命中方法，验证低帧率穿过已准入客机的位置时仍能命中。

真实 NPC 锚点与服务终端构建方法也提取执行：房主死亡后的自动服务靠已准入活人，客端选择奖励的服务靠实际命令角色，已有安全区优先，单机保持本机锚点。Unity 几何、NavMesh/物理采样、外观 prefab 与交互组件是明确边界；夹具不证明实际资源/导航可达性或可见模型。新增探针分别撤掉待投资清理、两个战斗目标查询、租约验证/永久撤销/入口序号、NPC 生存者锚点，要求对应生产执行断言转红。

2026-12-17 联机版同步单机 v2.8.1：选卡改为带卡片位置的 `Select(rewardType, cardRect, token)`，替身传空卡片；撤离现金改由生产 `CalculateZombieModeExtractionCashPayout` 逐字执行（投入点按比例、零头与赚得点相加，再乘腐化倍率；本夹具无腐化、倍率 1，原有到账数额断言不变）。主线新增的局外勋章、腐化契约、尸团、水墨横幅与切图幕布入口只记次数，运行状态补上投入 / 赚得点、零头与禁卡位字段。另逐字提取 `ApplyCoopZombieAmmo`，断言 `ammo` 回执经 `ApplyCoopZombiePersonal` 分流后只合进接收方自己的背包，不计入净化点。

组队返程直接编译 [CoopExtractionReturn](../../../Common/Coop/CoopExtractionReturn.cs)。执行夹具分别记录本机直达和原生投票对应的场景引用重载，检查基地目标、撤离幕布和保存参数。模拟投票未成行后再次申请，核对没有再次发放收益。另将客机入账后的回执延迟到转场或断线换房之后，再重放原消息。同房离线玩家保留补发，旧回执不能在新场或新房间触发投票。

团灭检查直接编译 WaveController 里的 FailZombieModeActive。单人失败由模式切回基地，联机全亡时留给原生死亡流程。未参战者仍然存活时只允许失败返程的投票，禁止挂成功撤离幕布或发出成功通知。重试期间若最后一人也死亡，取消后续请求。
