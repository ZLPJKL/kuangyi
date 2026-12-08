# Framed Translation (框译)

**Language / 语言:** [简体中文](README.md) ｜ **English**

A lightweight Windows screen-capture translator. Press `F2`, drag a region, and get OCR plus translation instantly — offline capable, no ads, no account, no telemetry.

## Download

From the [latest release](https://github.com/ZLPJKL/kuangyi/releases/latest) **Assets**:

- Application: `KuangYi-*-win-x64.zip` (~85 MB)
- Checksums: `SHA256SUMS.txt`

Offline models live in a fixed [models release](https://github.com/ZLPJKL/kuangyi/releases/tag/models):

- `KuangYi-models.zip` (~1.2 GB, stable filename)

The model pack is not re-uploaded for releases that do not change it, so recent releases may not carry it — take it from the fixed release above. The in-app downloader locates it automatically.

Unzip the application into any folder; unzip `KuangYi-models.zip` into its `bin` folder so the final path is `bin\models\...` next to `bin\KuangYi.exe`. The app starts without the model pack, but offline translation requires it.

## Features

- `F2` region capture with multi-monitor support and live size feedback.
- Windows OCR with per-line merging for mixed Chinese/English, dark-background inversion, contrast enhancement, auto-crop and three quality modes.
- Live region translation with a visible border around the captured area.
- Clipboard image/text, image files, and drag-and-drop input.
- Batch translation for images and PDF pages, with CSV export.
- Original/translation cards, language switching, copy, pin, always-on-top, font size and opacity.
- Translation cache, editable glossary with CSV import/export, history and favorites.
- First-run wizard, offline model downloader, local data cleanup, settings export/import and a one-click diagnostics bundle.

## Data and privacy

Data is stored in `%LOCALAPPDATA%\KuangYi\`:

```text
settings.json          settings
history.db             history
translation-cache.db   translation cache
glossary.txt           user glossary
models\                fallback model directory
logs\                  logs
```

OCR and offline translation run locally. Online translation is disabled by default, logs do not contain source text, and no telemetry is collected.

## Documentation

- [FAQ (Chinese)](docs/FAQ.md)
- [Startup guide (Chinese)](docs/启动说明.txt)
- [Glossary guide (Chinese)](docs/术语表说明.txt)
- [Offline models (Chinese)](docs/离线模型.md)
- [Third-party notices](THIRD-PARTY-NOTICES.md)
- [Changelog](CHANGELOG.md)

## License

MIT for the code. Models and third-party components follow their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
