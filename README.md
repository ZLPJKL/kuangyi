# 框译 Framed Translation

**语言 / Language：** **简体中文** ｜ [English](README.en.md)

按下 `F2`，在屏幕上框住一段文字，松手就能看到译文。

不用切窗口、不用复制粘贴、不用注册账号。识别和翻译都在你自己的电脑上完成；装上离线语言包后，断网也能用。

---

## 它解决什么问题

- **外文游戏、软件界面看不懂** —— 框一下，直接出中文。
- **视频、直播、会议没有字幕** —— 框住字幕区域，让它自己跟着刷新。
- **截图、扫描件、PDF 里的文字要翻译** —— 拖进来批量处理，结果能导出表格。
- **论文、说明书里大段外文想先看个大概** —— 框选整段，几秒出结果。

支持中文、英语、日语、韩语、俄语，五种语言互译。

## 三步用起来

1. **下载程序本体，解压到任意文件夹**（例如 `D:\框译`）。
   去 [最新版本](https://github.com/ZLPJKL/kuangyi/releases/latest) 的 Assets 里下 `KuangYi-*-win-x64.zip`。
2. **双击「框译.exe」。** 程序自带 .NET 运行时，不需要另外装任何环境。
3. **按 `F2`，框住要翻译的地方，松手。**

第一次启动会让你点一下「我已知悉」，之后不再提示。

> 想断网也能翻译，需要再补一个离线语言包（约 1.2 GB，见下节）。没有它程序也能正常打开，只是离线翻译不可用。

## 下载

**程序本体**（约 85 MB）—— 在 [最新 Release](https://github.com/ZLPJKL/kuangyi/releases/latest) 的 Assets 里：

| 文件 | 说明 |
| --- | --- |
| `KuangYi-*-win-x64.zip` | 程序本体，解压即用 |
| `SHA256SUMS.txt` | 校验值，想确认下载完整可以核对 |

**离线语言包**（约 1.2 GB）—— 固定在 [离线语言包 Release](https://github.com/ZLPJKL/kuangyi/releases/tag/models)：

| 文件 | 说明 |
| --- | --- |
| `KuangYi-models.zip` | 离线翻译模型，解压到程序目录的 `bin` 里 |

模型没变化时不会跟着版本重复上传，所以较新的版本页里可能看不到它，去上面那个固定页面取就对了。也可以让程序自己下：设置 → 识别与模型 →「下载离线语言包」。

**放对位置**：把语言包解压到程序目录的 `bin` 内，最终应该是 `bin\models\en-zh\...`，和 `bin\KuangYi.exe` 同级。

## 怎么用

| 想做什么 | 怎么做 |
| --- | --- |
| 翻译屏幕上的一块区域 | 按 `F2`，框选，松手 |
| 让字幕 / 对话持续翻译 | 主窗口 →「实时翻译」，框住那块区域 |
| 翻译剪贴板里的图 | 主窗口 →「剪贴板识别」，或按 `Ctrl+V` |
| 翻译一张图片 | 主窗口 →「图片识别」，或把图片拖进窗口 |
| 翻译 PDF 或多张图 | 主窗口 →「批量 / PDF」，结果可导出 CSV |
| 加一个自定义译法 | 设置 → 翻译 → 术语表 |
| 改快捷键、主题、语言 | 设置 → 通用 |
| 查看历史记录和收藏 | 主窗口 →「历史」 |
| 结果窗关掉后想再看 | 按 `Alt+Q`（设置 → 通用，可改成 `F4` 这类单键） |

结果窗可以复制译文、改完原文重译、置顶，也能调字号和透明度。

## 系统要求

- Windows 10（1809 及以上）或 Windows 11，64 位
- 程序自带 .NET 运行时，不用另装
- 日文 / 韩文 / 俄文的识别需要系统里装了对应的 Windows 语言包：设置 → 识别与模型 →「安装识别语言包」会带你过去

## 数据与隐私

配置、历史、缓存都在 `%LOCALAPPDATA%\KuangYi\`：

```text
settings.json          设置
history.db             历史记录
translation-cache.db   翻译缓存
glossary.txt           术语表
logs\                  日志
models\                模型回退目录
```

- 默认只在本机工作：识别和翻译都不联网。
- 在线翻译默认关闭，要你自己打开（DeepL / MyMemory / 自建 LibreTranslate）；在线失败会自动回退本地模型。
- API Key 用 Windows DPAPI 加密保存，不以明文写入配置文件。
- 没有遥测，日志里也不记录你翻译的原文。
- 卸载就是删掉文件夹；设置若也要清掉，一并删除 `%LOCALAPPDATA%\KuangYi`。

## 遇到问题

先看 [常见问题](docs/FAQ.md)。

要反馈的话，建议先用「设置 → 历史与启动 → 导出诊断包」：它会把版本、系统信息、识别与模型清单、日志打成一个 zip，里面不含原文和 API Key，直接附在 Issue 里即可。

## 文档

- [常见问题](docs/FAQ.md)
- [启动说明](docs/启动说明.txt)
- [术语表说明](docs/术语表说明.txt)
- [离线模型说明](docs/离线模型.md)
- [DeepL 教程](docs/DeepL注册及使用教程.txt)
- [LibreTranslate 教程](docs/LibreTranslate自建教程.txt)
- [更新日志](CHANGELOG.md)
- [第三方组件与模型许可](THIRD-PARTY-NOTICES.md)

## 许可证

代码采用 [MIT](LICENSE)。模型和第三方组件各自遵循自己的许可证，再分发时请保留 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## 致谢

- [Helsinki-NLP / OPUS-MT](https://github.com/Helsinki-NLP)
- [facebook/m2m100](https://github.com/facebookresearch/fairseq/tree/main/examples/m2m100)
- [Xenova](https://huggingface.co/Xenova)
- [ONNX Runtime](https://github.com/microsoft/onnxruntime)
- [SQLite](https://sqlite.org/)
