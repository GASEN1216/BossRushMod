# 星愿许愿台

游戏访问 https://wish.ballplus.asia/v1/wishes 。阿里云管理 ballplus.asia 解析，wish 记录以 CNAME 指向 bossrush-wish-gateway.pages.dev，TTL 为 10 分钟。该主机绑定在同名 Pages 项目中。Pages 网关使用 WISH 服务绑定调用 bossrush-wishes，玩家无需连接 workers.dev。旧客户端仍可能直接访问历史地址。

Worker 使用 WISH_CONFIG secret 读取飞书应用和表格配置，READ_LIMIT、WRITE_LIMIT 分别对读取和提交限流。服务绑定不复制应用密钥。不要将配置放进客户端、日志、仓库或 Pages。应用仅需鉴权、查看字段、读取和创建记录。

## 修改服务时

1. 在项目根目录运行 node --test tools/wish-relay/worker.test.mjs。服务与网关分别在 tools/wish-relay 和 tools/wish-relay/gateway 维护。仅在更改相应部分且获得部署授权后，在各自目录中运行 wrangler deploy 或 wrangler pages deploy public --project-name bossrush-wish-gateway --branch main。
2. GET /v1/health 验证域名、证书、服务绑定和服务配置可读。POST /v1/check 用与提交相同的请求格式检查六个字段和飞书表的列类型。它不创建记录，无法证明应用拥有写权限。读取接口只允许返回时间和心愿内容。
3. 运行 python -B -X utf8 tools/check_wish_network.py，从 Globalping 电信、联通、移动和新加坡探测公开健康地址。保留测量链接和各运营商结果。可用 --id 回读已有测量。更换入口或 TLS 配置后应在发布前完成验证，不能只看开发机是否连通。
4. 客户端更新时同时核对单机和联机两个发行分支的 WishEndpoint 与 tools/workshop_wishes.py。工坊计划及上传前检查都要求协议有效、资源完整、配置不进入客户端。更换入口时保留旧入口为历史用户提供服务，避免客户端重复提交。
