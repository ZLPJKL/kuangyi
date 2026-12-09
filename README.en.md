# Framed Translation (框译)

**Language / 语言:** [简体中文](README.md) ｜ **English**

Press `F2`, drag a box over any text on screen, and read the translation as soon as you let go.

No window switching, no copy-paste, no account. Recognition and translation run on your own machine; with the offline model pack installed, it keeps working without internet.

---

## What it is for

- **Foreign games and apps you can't read** — box the text, get the meaning.
- **Videos, streams and meetings without subtitles** — box the subtitle area and let it refresh on its own.
- **Screenshots, scans and PDFs** — drop them in, translate in batch, export the result as a table.
- **Long passages in papers and manuals** — box the paragraph and get the gist in seconds.

Five languages, translated in both directions: Chinese, English, Japanese, Korean and Russian.

## Up and running in three steps

1. **Download the app and unzip it anywhere** (for example `D:\KuangYi`).
   Grab `KuangYi-*-win-x64.zip` from the Assets of the [latest release](https://github.com/ZLPJKL/kuangyi/releases/latest).
2. **Double-click `框译.exe`.** The .NET runtime is bundled — there is nothing else to install.
3. **Press `F2`, drag over the text, release the mouse.**

The first launch asks you to accept the disclaimer once. It will not ask again.

> Translating without internet needs the offline model pack (~1.2 GB, see below). Without it the app still opens and runs; only offline translation is unavailable.

## Download

**The app** (~85 MB) — from the Assets of the [latest release](https://github.com/ZLPJKL/kuangyi/releases/latest):

| File | What it is |
| --- | --- |
| `KuangYi-*-win-x64.zip` | The application itself, unzip and run |
| `SHA256SUMS.txt` | Checksums, if you want to verify the download |

**The offline model pack** (~1.2 GB) — from the fixed [models release](https://github.com/ZLPJKL/kuangyi/releases/tag/models):

| File | What it is |
| --- | --- |
| `KuangYi-models.zip` | The offline translation models, unzip into the app's `bin` folder |

The model pack is not re-uploaded when it has not changed, so newer release pages may not list it — take it from the fixed page above. You can also let the app fetch it: Settings → Recognition & models → "Download offline language pack".

**Where it goes**: unzip the model pack into the `bin` folder next to `KuangYi.exe`, ending up with `bin\models\en-zh\...`.

## What you can do

| Goal | How |
| --- | --- |
| Translate a region of the screen | Press `F2`, drag, release |
| Keep subtitles / dialogue translated | Main window → "Live translation", box the area |
| Translate an image on the clipboard | Main window → "Clipboard", or press `Ctrl+V` |
| Translate an image file | Main window → "Image", or drag the file onto the window |
| Translate a PDF or many images | Main window → "Batch / PDF", export the result as CSV |
| Force a specific wording | Settings → Translation → Glossary |
| Change hotkey, theme or languages | Settings → General |
| Browse history and favorites | Main window → "History" |
| Bring the result window back | Press `Alt+Q` (Settings → General; can be a single key like `F4`) |

The result window can copy the translation, edit the source and re-run, stay on top, and adjust font size and opacity.

## Requirements

- Windows 10 (1809 or later) or Windows 11, 64-bit
- The .NET runtime is bundled, nothing to install
- Japanese / Korean / Russian recognition needs the matching Windows language pack: Settings → Recognition & models → "Install recognition language pack" takes you there

## Data and privacy

Settings, history and cache live in `%LOCALAPPDATA%\KuangYi\`:

```text
settings.json          settings
history.db             history
translation-cache.db   translation cache
glossary.txt           user glossary
logs\                  logs
models\                fallback model directory
```

- Local by default: neither recognition nor translation touches the network.
- Online translation is off until you turn it on (DeepL / MyMemory / your own LibreTranslate); failures fall back to the local models automatically.
- API keys are encrypted with Windows DPAPI, never written as plain text.
- No telemetry, and the logs never contain the text you translated.
- Uninstalling means deleting the folder; delete `%LOCALAPPDATA%\KuangYi` as well if you want the settings gone too.

## Something went wrong?

Start with the [FAQ](docs/FAQ.md) (Chinese).

When filing an issue, run Settings → History & startup → "Export diagnostics bundle" first. It zips up the version, system information, OCR and model inventory, and the logs — without source text or API keys — and you can attach it directly.

## Documentation

- [FAQ (Chinese)](docs/FAQ.md)
- [Startup guide (Chinese)](docs/启动说明.txt)
- [Glossary guide (Chinese)](docs/术语表说明.txt)
- [Offline models (Chinese)](docs/离线模型.md)
- [DeepL tutorial (Chinese)](docs/DeepL注册及使用教程.txt)
- [LibreTranslate tutorial (Chinese)](docs/LibreTranslate自建教程.txt)
- [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

## License

The code is [MIT](LICENSE). Models and third-party components follow their own licenses; keep [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) when redistributing.

## Credits

- [Helsinki-NLP / OPUS-MT](https://github.com/Helsinki-NLP)
- [facebook/m2m100](https://github.com/facebookresearch/fairseq/tree/main/examples/m2m100)
- [Xenova](https://huggingface.co/Xenova)
- [ONNX Runtime](https://github.com/microsoft/onnxruntime)
- [SQLite](https://sqlite.org/)
