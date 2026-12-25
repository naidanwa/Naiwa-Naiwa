# Windows 构建与验收

## 目录

| 路径 | 内容 |
| --- | --- |
| `源码/Naidan.cs` | 启动、窗口、角色切换、事件与本地设置 |
| `源码/PetSettings.cs` | 右键控制面板、衣柜、陪伴与更新入口 |
| `源码/CharacterArt.cs`、`源码/DeskArtwork.cs` | 角色资源与键鼠绘制 |
| `源码/KeyBubble.cs` | 键鼠气泡和音效、动作声音 |
| `源码/FocusSession.cs`、`源码/CompanionProgress.cs` | 专注和本地陪伴记录 |
| `源码/ReleaseFeed.cs`、`源码/UpdateSession.cs`、`源码/UpdateUI.cs` | 发布信息筛选、轮询及提示 |
| `tools/MakeDemo.cjs` | 生成独立的示例素材，不读取原版媒体 |
| `验收/` | 可重复执行的离线逻辑测试 |

## 示例包与完整版本的区别

优先使用 [README 的构建步骤](../README.md#从源码构建示例)。`Build-Demo.ps1` 会在一个全新目录生成角色贴图、衣柜预览、动作数据和单声道合成提示音，然后以 `-ModernPreview` 编译、复制配置与许可。打包时不包括 Node.js、依赖目录或用户存档。运行时不需要 Node.js。

生成器也是资源接口的示例。图片坐标与具体素材匹配，不可任意换成不同尺寸的图片。奶蛙动作以 `288 × 296` 的预乘 BGRA 像素、逐帧原始 DEFLATE 数据及 207 个小端绝对偏移量组织。衣柜预览是 GZip 压缩的预乘 BGRA 表。WAV 使用单声道 44,100 Hz、16 位整数 PCM。示例动作和音色只用于验证格式、播放与控件，不代表完整版本的外观或声音。

完整安装包的入口是 `源码/WindowsSetup.iss`。它使用正式应用的标识和安装目录，**不要用来打包示例**，也不要直接对日常安装目录运行脚本。发行前应：

1. 准备全新的暂存目录，单独审查有权再分发的 `素材`、`角色` 目录及相关作者和许可信息。不向版本库添加会话、设置、录音、证书或个人备份。
2. 用 `源码/Build.ps1 -OutputPath <暂存目录>\奶蛙桌宠.exe` 编译非示例程序并保留相邻的 `.exe.config`。此方式不隔离日常设置，只在专用测试环境运行。若有授权图标，构建时从 `windows/素材/naidan.ico` 读取。
3. 复制根目录的 `LICENSE` 和 `THIRD_PARTY_NOTICES.md`，补齐所用素材许可及 `先看这里.txt`；暂存目录只放要分发的文件。检查安装脚本的递归资源目录，不要误含其他文件。
4. 使用含 `Languages\ChineseSimplified.isl` 的 Inno Setup 编译器和两个独立的绝对路径参数 `/DRuntimePath=...`、`/DReleaseOutput=...` 编译该脚本。在独立 Windows 环境核验安装、升级、卸载和保留设置后，再按[发布规范](UPDATES.md)发布。

## v0.4.2 开发候选

本分支是 Windows 10 / 11 x64 的 v0.4.2 源码；安装包以 GitHub 发布页的验证结果与公开状态为准。保留正式版的更新机制和已有设置路径，旧版安装程序保持不变；Windows 7 / macOS 预览继续使用各自 v0.4.1 的下载包。

- 只用源码构建示例时不提供品牌原始指针资源。陪伴/现代隔离开发预览不能修改全局 Windows 指针；正式版必须有授权的指针素材才能开启该方案。
- 完整安装包的构建门禁要求 `素材/naidan-cursors.zip`（七个独立角色 ANI）及 `素材/点击特效/` 中四个 ANI。仅在确认完整资源的单独再分发授权后将其放入隔离的安装暂存目录，绝不能提交到公开源码。开发版或缺素材的程序不可作为完整安装包发行。
- 液态指针选择是当前 Windows 用户的系统设置，退出桌宠仍保留。卸载前在桌宠「互动」中的键鼠反馈关掉奶蛋液态指针；若找不到原方案备份，在 Windows 鼠标设置恢复需要的方案。
- 新安装包生成后，使用 `tools/release/Test-042-Installer.ps1` 在隔离的 GitHub 托管 Windows x64 runner 针对候选 SHA-256 验收启动、升级、卸载及实际指针开启和恢复。不得在用户日常电脑运行；以前固定版本的安装包测试不代表新版本通过。新版发布时仅上传已通过上述流程的精确候选。

## 离线逻辑测试

在安装 .NET 8 SDK、Bash、Python 3 的环境中，从 `windows` 目录运行：

```bash
bash 验收/Check-Updates.sh
bash 验收/Check-Focus.sh
bash 验收/Check-Journal.sh
bash 验收/Check-Timeline.sh
```

Timeline 仅测试保留的动画数学逻辑，不代表应用启用了换班动画。当前界面直接切换角色。上述测试不等于在 Windows 上完成了 WPF 交互、音频、安装升级测试。

手动检查时请覆盖：冷启动、角色切换、衣柜、双击动作、关闭键鼠、不同缩放和屏幕边界、手动隐私模式、网络离线、更新开关和首次启动。使用虚拟的密码框和测试数据，切勿使用真实密码。

## 可选 Windows CI

`验收/sample-check.yml.example` 是不自动运行的工作流模板。维护者如需启用，请先复核模板及依赖，再将其复制到仓库的 `.github/workflows/sample-check.yml`。模板只读仓库内容，不创建 Release 或上传安装包。
