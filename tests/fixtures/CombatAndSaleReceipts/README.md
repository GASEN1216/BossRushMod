# 群系武器次级受击与商店成交回执

运行 `python tools/run_runtime_regressions.py --fixtures CombatAndSaleReceipts`。夹具从当前源文件提取次级伤害投递、花瓣减伤比例、穿戴者受击回调和一键出售循环。游戏对象和官方成交事件由内存适配器提供，异步入口由 .NET Task 驱动。覆盖有盾与无盾、有效与零伤害、商店忙碌、无成交返回、错配的物品或商店、窗口关闭时回收待确认订阅，以及到账后的通知异常。Unity 碰撞体选取、Harmony 安装和 UI 生命周期仍需实机验证。
