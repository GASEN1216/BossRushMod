# 许愿台响应回归

运行 python tools/run_runtime_regressions.py --fixtures WishDanmaku，或通过 WishDanmakuJsonEscapeGuard.py 运行同一项目。

真实代码包括共享 JSON 读写、提交和弹幕拉取两个完整管线。用 .NET JSON 写出器构造带转义的独立响应样本，检查生产读侧逐字还原、时间与内容对应、空数组、错误的结构和状态、数量限制以及提交成功回调。

替身只提供 Unity 宿主、HTTP 响应、非活动期、固定语言和版本等外围条件。协程逐步执行，不请求外网，不读写本机弹幕缓存，不覆盖游戏内显示、服务部署或真实网络连通性。
