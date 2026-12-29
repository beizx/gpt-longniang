# GPT龙娘

一只会在 Windows 桌面散步、飞行、发表情的龙娘。脚下可同时显示两个账号的 Codex 订阅剩余额度，点击可查看重置时间。

[下载 Windows 版](https://github.com/beizx/gpt-longniang/releases/latest) · [查看动作源码](源码/Motion.cs)

## 使用

从 Release 下载 `GPTLongniang-Windows.zip`，解压后双击 `GPT龙娘.exe`。表情和动画已嵌入程序，无需另装素材包。运行环境为 64 位 Windows 10 或 11 和 .NET Framework 4.8。

| 操作 | 效果 |
| --- | --- |
| 单击角色或脚下数字 | 查看剩余额度与本地重置时间，可刷新或常驻 |
| 鼠标中键点击角色 | 打开全部 26 张表情，点击缩略图连续点播 |
| 右键角色或托盘图标 | 点播动作、调节碎碎念频率、切换置顶、关闭自动活动 |
| 拖动或快速甩出 | 移动到指定屏幕，或触发抛掷和落地回弹 |
| 滚轮 | 切换四档大小 |

![GPT龙娘表情面板](gallery.png)

26 个表情均有专属动作，每组八张主要动作帧。点播后，龙娘先抬手或拿出道具，再进入主动作。动作结束时会收起道具、眨眼或起身，再回到待机表情。起手和收尾时都可以直接点播下一组动作或拖动角色。行走和飞行各有 16 帧循环。面板打开时暂停散步，按 Esc 或点击外部关闭。自动碎碎念使用本地台词，不调用模型。

程序按需解码表情动作，复用当前动作的帧缓冲，并提前准备下一帧。行走和飞行会保留循环帧，移动时复用已有画面。关闭气泡和额度卡片后，窗口会缩小绘制区域。

## AI 额度与账户

右键龙娘或托盘图标，打开「AI 额度与账户」。也可以点击额度卡片上的「AI」。选择「添加平台」，输入该平台的查询凭据，测试成功后才保存。同一平台可以添加多个账户。卡片的「设为常显」切换脚下显示，「设置」用于修改或移除。要恢复原来的 Codex 显示，选中 Codex 卡片。

平台面板打开时每五分钟更新，关闭后仅自动更新常显的外部账户。Codex 保留自己的刷新周期。所有外部凭据保存在 Windows 当前用户通过 DPAPI 加密的 `%LOCALAPPDATA%\GPTLongniang\services.dat` 中。建议使用最小权限的独立只读凭据。自定义服务会收到你输入的密钥，请只使用可信地址。

| 平台 | 需要填写 | 可显示的数据 |
| --- | --- | --- |
| 阿里云百炼（中国站） | RAM AccessKey ID 和 Secret，可选账单里的 API Key ID | 本月已出账税前费用、账单提供的用量和单位、整个云账户可用余额 |
| 阿里云 · 学生代金券（中国站） | RAM AccessKey ID 和 Secret，只需查询代金券权限（QueryCashCoupons） | 云工开物 300 元学生券余额、剩余比例、已用金额、北京时间到期时间 |
| DeepSeek、Kimi 中国站、硅基流动中国站 | API Key | API 账户余额 |
| OpenRouter | API Key 或管理密钥 | 密钥用量与剩余限额，或账户剩余积分 |
| OpenAI、Anthropic | 组织 Admin Key | UTC 本月组织费用 |
| xAI | Management Key 和 Team ID | 团队预付余额 |
| 智谱 GLM、Z.ai | 对应站点的 Coding Plan 密钥 | 接口提供的 Token 窗口剩余比例 |
| 自定义 HTTPS | 可信 GET 地址、Bearer 密钥、JSON 数值路径和单位 | 选择已用量或剩余额度，路径可写 data.0.balance |

百炼调用费用按北京时间自然月汇总。RAM 只需允许查询账户余额（QueryAccountBalance）和实例账单（DescribeInstanceBill）。可在账单实例 ID 中找到分号前的 API Key ID，填入后仅汇总该 ID 的费用和用量。旧账单可能不含该字段。账单有延迟，暂时未匹配时不会显示零消费。云账户余额是账户共享资金，不能当成某个密钥的免费 Token 余量。普通 sk- 推理密钥及 Token Plan 专属密钥请通过面板内的「百炼用量页」查看。

「阿里云 · 学生代金券」独立于百炼和云账户余额。留空券号时自动匹配一张有效的云工开物 300 元学生券。若有多张，请输入指定券 ID 或券号。验证后绑定该券，换券时在设置中清空原券 ID 再验证即可。已用金额按面值减余额计算，包含所有适用产品的抵扣。请勿将 AccessKey 文件放入项目目录。

## 额度与设置

右键桌宠或托盘图标，打开「额度来源」。选择会随本机设置保存，不需要安装额外挂件。

- **自动**（默认）优先显示 Codex++ 双号记录。缺少双号记录或所有窗口均已过期、超过 15 分钟未更新时，显示官方版额度。自动模式也会查官方版，按唯一匹配的每周重置时间标记当前账号。
- **Codex 官方版** 只查当前登录的 Codex，支持单独安装官方 Windows 客户端的用户。桌宠在后台通过官方 `codex app-server` 的 `account/rateLimits/read` 获取订阅剩余额度，约 100 秒刷新一次。需要使用 ChatGPT 账号登录且能够联网。
- **Codex++ 双号** 每 10 秒只读查询 `%USERPROFILE%\.codex-session-delete\gateway-quota-history.sqlite3`，只显示本地记录。A、B 表示按匿名标识排序的两个账号，不代表 Codex++ 的列表顺序。灰色表示超过 15 分钟未更新，超过一天或已到重置时间显示横线。手动刷新会重读本地记录，实际更新时间由 Codex++ 决定。

- 本地偏好保存在 `%LOCALAPPDATA%\GPTLongniang\settings.json`。仓库不包含账号、额度记录或个人设置。
- 需要随登录启动时，可把程序快捷方式放进 `shell:startup`。要关闭自启，移除该快捷方式即可。

## 编译与验证

在仓库根目录用 Windows PowerShell 运行以下命令。构建脚本会从图集导出表情、生成图标并调用系统自带的 C# 编译器。重新编译前先退出运行中的同名程序。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\源码\build.ps1
Start-Process -FilePath .\GPT龙娘.exe -ArgumentList '--check' -Wait -PassThru
```

`--check` 需要已登录的官方 Codex 和可用的网络。退出码 0 表示检查通过。编译完成后，运行 `源码\probe.ps1` 会打开测试窗口，验证右键菜单、动作播放和缩略图点播。

角色和表情由用户提供的参考图及生成素材制作。第三方角色、名称和图案的权利归各自权利人所有。本项目为个人桌宠，与 OpenAI 和 DeepSeek 无官方关联。
