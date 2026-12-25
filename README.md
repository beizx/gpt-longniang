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

26 个表情均有专属动作，每组八张主要动作帧。动作结束时，龙娘会收起道具、眨眼或起身，再回到待机表情。收尾时可以直接点播下一组动作或拖动角色。行走和飞行各有 16 帧循环。面板打开时暂停散步，按 Esc 或点击外部关闭。自动碎碎念使用本地台词，不调用模型。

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

`--check` 需要已登录的官方 Codex 和可用的网络。退出码 0 表示检查通过。`源码\probe.ps1` 会打开测试窗口，验证右键菜单、动作播放和缩略图点播。

角色和表情由用户提供的参考图及生成素材制作。第三方角色、名称和图案的权利归各自权利人所有。本项目为个人桌宠，与 OpenAI 和 DeepSeek 无官方关联。
