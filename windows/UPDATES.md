# Windows 10 / 11 x64：版本提醒

此分支是 `0.4.0-preview` 候选源码。**提交代码不是发布安装包**。旧的 0.1.0 ZIP、0.2.0 安装版不会仅因仓库有新提交而得到弹窗。首次从[官方发布页](https://github.com/naidanwa/Naiwa-Naiwa/releases)手动安装带提醒功能的版本，之后才有提醒。生成的演示素材和示例程序不是正式桌宠，也不要用示例程序覆盖正式安装。

## 用户侧

- 右键桌宠 → **通用 → 版本更新**。可手动检查，或随时关闭「自动检查更新」。
- 默认启动约 1 分钟后检查，之后约每 6 小时查询一次。网络失败后约 30 分钟再试；手动检查间隔至少 15 秒。可以离线使用。检查是轮询，不是服务器向电脑发出实时安装指令。
- 发现符合条件的新版后，「通用」有新版本标记，也有一次短暂的角色头顶提醒。专注、隐私、密码框、全屏等状态不弹出头顶提示。打开隐私模式会暂停检查。
- 点「前往新版发布页」才会打开系统浏览器中的官方版本页面；在该页核对文件名和校验值，然后自行下载安装。程序不会自动下载、运行安装程序、退出桌宠或替换文件。需要恢复旧版时请使用事先保留的旧安装包和设置备份；当前没有自动回滚功能。
- 只通过 HTTPS GET 读取 [GitHub 的公开 Releases 列表](https://api.github.com/repos/naidanwa/Naiwa-Naiwa/releases?per_page=30)。网络请求会让 GitHub 看到访问 IP 和应用版本，不发送键鼠数据、密码、角色、手账、设备 ID 或用户设置。仅保留本机更新偏好和上次提醒的版本（与 `position.txt` 同目录的 `position.updates`）。示例版和日常版分开保存。

## 给维护者

1. 先审查代码与每项素材的分发权，避免上传不属于本项目的图像、录音、个人路径、私钥、备份或测试档案。**不得**用脚本生成的示例素材制作正式或预览安装包。发布候选应用应包含经过审核的正确素材。
2. 三处一起调整：`源码/Naidan.cs` 的 `Version`、`WindowsModern.manifest` 数字版本、`WindowsSetup.iss` 的版本和预览后缀。稳定版去掉所有 `-preview`，同步调整构建测试。安装程序保持相同 `AppId`、同一用户安装范围和 `NaidanDesktopPet` 数据目录；先验证 0.2.0 的真实安装信息匹配，不要猜测旧包能无损升级。
3. 在隔离 Windows x64 构建机上用 .NET Framework 4.8 编译；单独创建干净的候选运行目录，预放**仅限已获授权的运行素材** `素材/`、`角色/`，以及 `先看这里.txt`、`LICENSE` 和 `THIRD_PARTY_NOTICES.md`。核对包内第三方许可证。不可混入研发工程和旧版本文件。下例在 `windows/` 目录执行，需安装带简体中文语言文件的 Inno Setup 6.3+：

```powershell
$runtime = (Resolve-Path '.\approved-runtime').Path
if (Test-Path -LiteralPath (Join-Path $runtime 'DEMO.txt')) { throw '请勿打包示例资源' }
$out = (New-Item -ItemType Directory -Path '.\fresh-output').FullName
.\源码\Build.ps1 -OutputPath (Join-Path $runtime '奶蛙桌宠.exe')
& 'ISCC.exe' "/DRuntimePath=$runtime" "/DReleaseOutput=$out" '.\源码\WindowsSetup.iss'
if ($LASTEXITCODE -ne 0) { throw '打包失败' }
Get-FileHash -Algorithm SHA256 (Join-Path $out 'Naidanwa-0.4.0-preview-Windows-x64-setup.exe')
```

4. 在独立 Windows 10/11 机器上测试首次安装和从旧版升级，确认快捷方式、控制面板、角色、原声、衣柜、陪伴进度、卸载和人工恢复。旧 ZIP 用户应退出旧进程后使用新安装包，避免同时启动两份。先备份 `%LOCALAPPDATA%\NaidanDesktopPet`，不要将这些文件打进发布包。若签名，发布前对最终签名后的安装包重新计算 SHA-256。
5. 在 `naidanwa/Naiwa-Naiwa` 创建草稿 Release，上传安装包，写一段精简的纯文本更新说明并列出 SHA-256；核对后再发布。示例：标签 `v0.4.1-preview`、勾选预发布、正式资产名 `Naidanwa-0.4.1-preview-Windows-x64-setup.exe`。正式版示例：标签 `v0.5.0`、不勾预发布、资产名 `Naidanwa-0.5.0-Windows-x64-setup.exe`。不要重用同一个版本号覆盖旧文件。
6. 本客户端在最近 30 条记录（限 1 MiB）中，按数字比较版本。预览版可接收更新的预览版和正式版，同号正式版优先；正式版不接收预览版。忽略草稿、不匹配的预发布标志、非本仓库 URL、非指定 Windows x64 安装包、未完成上传、缺少有效摘要格式的资产。发布后核对 GitHub API 的 `digest` 为 `sha256:` 后跟 64 位十六进制值，且与最终文件一致。若渠道独立更新很多，应确保适用记录仍在前 30 条。访问失败或被限流时手动打开官方页复核。
7. 保留上个已验证的安装包。撤下有问题的版本，并以新版本号发布修复。此功能只验证 GitHub 元数据格式和官方发布页地址，不会拿到用户下载的文件进行验签；**摘要不是发布者签名**。未来若增加一键更新，先将离线签名清单、内置验证公钥、安装包独立哈希和发布者证书验证、用户确认、失败回滚及签名轮换全部接好；不应直接执行 API 返回的任意下载 URL。

## 开发验证

- `bash 验收/Check-Updates.sh`：需 .NET 8 SDK 与 Python 3，离线验证选择规则、版本比较、暂停/去重、配置隔离和面板标识。不是 Windows 实机验证。
- Windows CI 使用生成的演示素材，调用 `验收/Check-Updates.ps1` 编译离线用例、构造窗口并离屏检查控件，不访问在线更新接口，不安装或上传程序，不使用正式存档。测试不替代跨版本升级或安装包验证。

