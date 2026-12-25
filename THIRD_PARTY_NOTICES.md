# 第三方及素材说明

本仓库自有应用源码、示例生成脚本和随附开发文档使用 [MIT 许可](LICENSE)。以下内容应单独区分。

- **KuroCat**：键鼠反馈实现参考了 [KuroCat v5.1.3](https://github.com/qianyiai/KuroCat/tree/v5.1.3) 的键位布局和声像处理，见 `windows/源码/KeyBubble.cs`。其许可声明保留在下方和 [LICENSES/KuroCat-MIT.txt](LICENSES/KuroCat-MIT.txt)。如另行使用该项目的文件，请一并检查各文件来源与许可。
- **示例生成器**：使用 [@napi-rs/canvas](https://www.npmjs.com/package/@napi-rs/canvas) 绘制测试图，使用 JavaScript 生成合成音。开发依赖由 npm 单独安装，不内置于示例运行目录。再分发依赖时须保留相应的许可声明。
- **图片、原声与品牌**：仓库内已有的演示 GIF 仅用于预览。自有代码的 MIT 许可不自动覆盖这些 GIF、品牌标识、历史发行包内的原画、服饰、声音、外部视频或其他媒体。本次源码不包含此类原始资源包。完整版本的素材应逐项确认授权，与代码许可分开说明。

- **奶蛋指针与点击特效**：Windows 候选的指针/点击逻辑是源码的一部分；`素材/naidan-cursors.zip` 内的 7 个 ANI、`素材/点击特效/` 内的 4 个 ANI 是独立媒体，不随 MIT 源码授权或提交到公开源码仓库。完整安装包需要另行确认其再分发授权，不包含第三方猫指针素材。

## KuroCat MIT

```text
MIT License

Copyright (c) 2026 KuroCat Contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

```
