# GPT龙娘

一只会在 Windows 桌面散步、飞行、发表情的龙娘。脚下显示当前 ChatGPT 账户的 Codex 订阅剩余额度，点击可查看重置时间。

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

第一排六个表情有专属全身动作。行走和飞行各有 16 帧循环。面板打开时暂停散步，按 Esc 或点击外部关闭。自动碎碎念使用本地台词，不调用模型。

## 额度与设置

额度显示依赖同一 Windows 用户下安装的 GPT 娘额度插件、Node.js 和已登录的 Codex。插件的桌面挂件可以关闭。仅安装本程序时，桌宠和表情仍可使用，额度区域会提示缺少插件。

- 程序从 `%LOCALAPPDATA%\GPTNiangUsage\state\status.json` 读取额度。需要刷新时调用插件安装目录下的 `runtime\control.mjs query`。路径见 [Quota.cs](源码/Quota.cs)。
- 本地偏好保存在 `%LOCALAPPDATA%\GPTLongniang\settings.json`。仓库不包含账号、额度记录或个人设置。
- 需要随登录启动时，可把程序快捷方式放进 `shell:startup`。要关闭自启，移除该快捷方式即可。

## 编译与验证

在仓库根目录用 Windows PowerShell 运行以下命令。构建脚本会从图集导出表情、生成图标并调用系统自带的 C# 编译器。重新编译前先退出运行中的同名程序。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\源码\build.ps1
Start-Process -FilePath .\GPT龙娘.exe -ArgumentList '--check' -Wait -PassThru
```

`--check` 需要可用的本地额度插件。退出码 0 表示检查通过。`源码\probe.ps1` 会打开测试窗口，验证右键菜单、动作播放和缩略图点播。

角色和表情由用户提供的参考图及生成素材制作。第三方角色、名称和图案的权利归各自权利人所有。本项目为个人桌宠，与 OpenAI 和 DeepSeek 无官方关联。
