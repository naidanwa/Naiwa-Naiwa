<div align="center">

# 奶蛙桌宠 · Naiwa-Naidan

把奶蛙、奶蛋和小奶蛙放在桌面上，陪你工作、学习和摸鱼。

<a href="https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naidanwa-0.4.1-preview-Windows-x64-setup.exe"><img src="https://img.shields.io/badge/下载奶蛙桌宠-Windows_10%2F11-f0c45a?style=for-the-badge&amp;logo=windows" alt="下载奶蛙桌宠，适用 Windows 10 和 11 64 位"></a>

**[直接下载（Windows 10 / 11，64 位）](https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naidanwa-0.4.1-preview-Windows-x64-setup.exe)** · [看演示](#桌宠演示) · [安装说明](#下载与安装) · [所有版本](https://github.com/naidanwa/Naiwa-Naiwa/releases)

</div>

## 桌宠演示

### 奶蛙大笑接马步

双击奶蛙的肚子，它会抱肚大笑，最后扎个马步。

![动作预览：奶蛙抱肚起身、仰头大笑和马步出掌](https://raw.githubusercontent.com/naidanwa/Naiwa-Naiwa/a5ec8927942bf9c64752624ca780c1378dd3e075/docs/previews/frog-laugh-stance.webp)

### 奶蛋换装

颜色和衣服可以分开选。图里这套是樱花粉配云朵天使。

![奶蛋换装：樱花粉搭配云朵天使](https://raw.githubusercontent.com/naidanwa/Naiwa-Naiwa/a5ec8927942bf9c64752624ca780c1378dd3e075/docs/previews/mac-wardrobe.webp)

### 一起专注与陪伴手账

选一个专注时长，让奶蛙陪你计时。平时陪伴、摸头，还能慢慢解锁手账贴纸。

<img src="https://raw.githubusercontent.com/naidanwa/Naiwa-Naiwa/a5ec8927942bf9c64752624ca780c1378dd3e075/docs/previews/mac-focus-journal.webp" width="460" alt="专注倒计时和陪伴手账的六枚贴纸">

换装和陪伴图展示的是 Mac 预览版界面。

### 键盘与鼠标联动

以下键鼠联动为 Windows 版演示。

| 敲键盘 | 移动鼠标 |
| :---: | :---: |
| ![奶蛙桌宠的打字演示](typing.gif) | ![奶蛙桌宠的鼠标跟随演示](cursor.gif) |

## 奶蛙能做什么

- **陪你打字（Windows）**：桌宠跟着键盘和鼠标动。右键点角色打开控制面板，可以切换角色、调节大小、开关声音。
- **大笑和马步**：双击奶蛙的肚子，它会捧腹大笑，最后扎个马步。
- **给奶蛋换装**：颜色和衣服可以分开选。
- **一起专注**：选 15、25 或 45 分钟，让桌宠陪你计时。
- **收集贴纸**：陪伴天数和摸头次数达到一定数量，就能在手账里解锁贴纸。

## Windows 开发进度

下一版 Windows 10 / 11（64 位）正在准备：

- 新增奶蛋液态指针及独立的点击特效开关，位置在控制面板的「互动 → 键鼠反馈」。
- 更新面板底部标识及帮助联系方式，修复手动检查更新后可能重复出现同一版本提醒的问题。

以上是 [v0.4.2-preview 源码候选](https://github.com/naidanwa/Naiwa-Naiwa/tree/release/v0.4.2-preview)，**现有下载包暂未包含这些改动**。开发预览隔离系统指针设置。Windows 实机动画、指针恢复、安装升级还需要验证；请以发布页的安装包和更新说明为准。

## 下载与安装

**目前可下载安装的版本：v0.4.1 预览。** 选你电脑对应的包：

| 你的电脑 | 下载 |
| --- | --- |
| Windows 10 / 11（64 位） | [下载安装包](https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naidanwa-0.4.1-preview-Windows-x64-setup.exe) |
| Windows 7 SP1（64 位） | [下载免安装预览包](https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naidanwa-0.4.1-preview-Windows7-SP1-x64-portable.zip) |
| Mac（苹果芯片，macOS 13 及以上） | [下载 Apple 芯片预览包](https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naiwa-Mac-0.4.1-preview-arm64.zip) |
| Mac（Intel 芯片，macOS 13 及以上） | [下载 Intel 预览包](https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.4.1-preview/Naiwa-Mac-0.4.1-preview-x64.zip) |

**Win10 / 11：**

1. 点页面上方的「直接下载」，打开下载好的安装文件。
2. 想从桌面打开，就在安装时勾选「创建桌面快捷方式」（Create a desktop shortcut）。没勾选也可以在开始菜单搜索「奶蛋蛙桌宠」。
3. 打开后，**右键点桌宠**，就能看到控制面板。Windows 10 / 11 版需要 .NET Framework 4.8 或更新版本，安装包未签名。

**Win7：** 完整解压后运行 `Start-Naiwa-Win7.cmd`。需要 .NET Framework 4.8 和 `D3DCompiler_47.dll`（Windows 组件）。

**Mac：** 把 ZIP 原样传到 Mac 再解压。目前只支持直接点击、拖动桌宠，不会跟随其他软件里的键鼠操作。预览版未做 Apple 公证；如果系统拦截，请不要关闭安全保护。

安装包请从本仓库下载；`Source code` 是源码，不是安装包。

### 测试状态

- **Win10 / 11 安装包**：已在 GitHub 的 Windows 虚拟机验证安装、快捷方式启动、升级保留设置和卸载。未在 Win10 / 11 实机全面验证。
- **Win7 预览包**：已验证免登录下载、解压和文件完整性。启动条件检查、专注计时和手账保存通过云端测试，尚未在 Win7 上启动桌宠。
- **Mac 预览包（苹果芯片和 Intel）**：两份均已验证免登录下载、解压和文件完整性。图片和音频文件可正常读取，角色动作和更新检查通过模拟测试，尚未在 Mac 上启动桌宠。

Win7 和 Mac 的窗口显示、拖动和实际播放声音仍待实测。

## 更新与反馈

**Win10 / 11：** 右键点桌宠，打开 **通用 → 版本更新**。有新版时会提醒你，不会自动安装。旧版没有这个入口的话，先手动装一次新版。

**Win7 / Mac：** 请到 [发布页](https://github.com/naidanwa/Naiwa-Naiwa/releases) 下载对应系统的新包，不要装 Win10 / 11 的安装包。

共享屏幕或输入敏感内容前，可以打开隐私模式，避免按键出现在桌面气泡里。检查更新不会上传按键、设置或手账记录。

如需帮助联系抖音:奶蛋哇

也可以到 [问题反馈](https://github.com/naidanwa/Naiwa-Naiwa/issues) 留言，附上系统版本、桌宠版本和遇到的问题。Mac 用户也请注明是苹果芯片还是 Intel。

## 源码与致谢

[v0.4.2-preview Windows 源码候选](https://github.com/naidanwa/Naiwa-Naiwa/tree/release/v0.4.2-preview)（仅源码，非安装包） · [v0.4.1 已发布源码](https://github.com/naidanwa/Naiwa-Naiwa/tree/v0.4.1-preview) · [开发说明](windows/BUILD.md) · [MIT 许可证](LICENSE) · [素材说明](THIRD_PARTY_NOTICES.md)

自有代码按 MIT 许可开放，可以按许可证使用、修改和再分发（包括商业用途）。品牌标识、角色原画、动画、声音及页面演示图不随源码一起授权，使用这些内容请另行确认授权。感谢 [KuroCat](https://github.com/qianyiai/KuroCat) 为键鼠反馈和更新方式提供参考。
