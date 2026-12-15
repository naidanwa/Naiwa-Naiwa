# 奶蛙桌宠 · Naiwa-Naidan

一只陪你敲键盘、跟着鼠标转头的 Windows 桌宠。右键点击角色打开控制面板，切换奶蛙、奶蛋和小奶蛙。

**[下载 v0.4.1-preview 原版造型 · Windows 10/11 x64](https://github.com/naidanwa/Naiwa-Naiwa/releases/tag/v0.4.1-preview)** · [从源码构建示例](#从源码构建示例) · [版本更新说明](windows/UPDATES.md)

## 想直接使用？

在 Releases 里展开 **Assets**，下载名字以 `-Windows-x64-setup.exe` 结尾的文件。运行安装程序，可以勾选「创建桌面快捷方式」。GitHub 自动生成的 **Source code** 压缩包是源码，不是安装包。

- **v0.4.1-preview** 以原版 v12 为基础，保留原版外观、动作和声音，以及应用内更新提醒。安装包未签名；[发布页](https://github.com/naidanwa/Naiwa-Naiwa/releases/tag/v0.4.1-preview)提供 SHA-256。原版素材仅随安装包分发，不纳入 MIT 源码；[对应源码](https://github.com/naidanwa/Naiwa-Naiwa/tree/v0.4.1-preview)可单独查看。
- [v0.4.0-preview](https://github.com/naidanwa/Naiwa-Naiwa/releases/tag/v0.4.0-preview) 是使用替换素材的上一版，保留为历史下载。
- [已有的 v0.2.0-preview](https://github.com/naidanwa/Naiwa-Naiwa/releases/tag/v0.2.0-preview) 是早期试玩版，没有新版检查功能。已有用户需要**手动安装一次带更新提醒的新版本**。
- 下方介绍的是当前开发分支的功能。主分支提交不等于已发布安装包，请以每个 Release 的附件和说明为准。

| 键盘反馈 | 鼠标跟随 |
| :---: | :---: |
| ![键盘互动示意](typing.gif) | ![鼠标跟随示意](cursor.gif) |

上图为过往试玩版演示，不是源码示例的美术效果。

## 当前开发分支

- **角色与衣柜**：直接切换角色；奶蛋的颜色和服装可独立搭配。双击奶蛙肚子触发大笑，关闭键鼠显示也保留角色动作音效。
- **一起专注**：可选 15、25 或 45 分钟，支持暂停、继续和结束。计时期间暂停键鼠气泡和敲击声。
- **陪伴手账**：按陪伴天数和摸头次数解锁贴纸，记录保存在本机。
- **版本提醒**：右键角色 → 通用 → 版本更新。默认定期查询本项目的 GitHub Releases，可关闭或手动检查。发现匹配的新版本后，点击前往发布页，由你决定是否下载安装。不会静默替换程序。
- **隐私**：键鼠反馈使用本机的输入事件，开启按键气泡时可能显示按键。密码框识别依赖应用提供的系统信息，不能覆盖所有场景。输入敏感内容或共享屏幕前，建议手动打开隐私模式。更新查询不会上传键盘输入、陪伴记录或设置。

## 从源码构建示例

公开源码包含 Windows 客户端和[独立的示例素材生成器](windows/tools/MakeDemo.cjs)。**不需要下载原版资源包。** 示例使用几何图形、简化动作和合成提示音，适合开发调试，不还原完整角色画面、原声、品牌图标或旧版演示 GIF。

在 Windows 10 / 11 x64 上，准备 .NET Framework 4.8 或更高版本（含 64 位 C# 编译器和 WPF）、Windows PowerShell 5.1 和 Node.js x64（建议 22 或 24，含 npm）。在仓库根目录执行：

```powershell
cd .\windows
npm.cmd install --ignore-scripts --no-audit --no-fund --package-lock=false
.\Build-Demo.ps1
.\demo-run\Naiwa-Demo.exe
```

- 第一步安装开发依赖需要联网。生成素材和编译本身不需要网络。脚本不会自动运行桌宠。
- 示例使用独立的 `%LOCALAPPDATA%\NaidanWindowsModernPreview` 目录和进程互斥锁，不读取日常版的设置。首次启动默认关闭键鼠气泡和敲击声。
- 需要可移植的示例目录时，首次构建可改用 `.\Build-Demo.ps1 -Zip`，解压后运行。重复构建前，请先退出示例并移走已有的 `demo-run` 和旧压缩包，脚本不会覆盖它们。
- 这里只提供现代 Windows x64 的构建入口。Windows 7、macOS 不在这套源码的安装目标内。界面渲染、声音和多显示器表现需另做真机测试。

[开发与验收](windows/BUILD.md) · [更新发布规范](windows/UPDATES.md) · [MIT 许可](LICENSE) · [第三方及素材说明](THIRD_PARTY_NOTICES.md)

本仓库自有源码按 MIT 许可发布，允许在保留许可声明的条件下商用。许可不自动扩展到演示 GIF、外部素材、历史安装包内的美术或音频，也不授予品牌使用权。
