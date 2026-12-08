# 翻译对照素材

同一段话的四个语言版本，用来对比离线翻译质量。文字内容一致，只有语言不同：

| 文件 | 语言 | 标题 |
| --- | --- | --- |
| `japanese.png` | 日语 | 未来に向けた協力 |
| `russian.png` | 俄语 | Сотрудничество, обращённое в будущее |
| `english.png` | 英语 | Cooperation Toward the Future |
| `korean.png` | 韩语 | 미래를 향한 협력 |

## 用法

先用 `KuangYi.Probe` 跑 OCR 与离线翻译（`--models` 指向离线模型目录）：

```pwsh
dotnet run --project tools/KuangYi.Probe -c Release -- `
  tests/fixtures/text-samples/japanese.png --models ..\bin\models
```

输出里的 `tag=` 是 OCR 选中的语言，`translation:` 后面跟着实际走的离线路径：

- `离线模型 ja→zh`：直连模型
- `离线模型 ja→zh（多语）`：走多语言模型
- `离线模型 ja→zh（经英语）`：两段枢轴

改离线模型或翻译链路后，用这四张图各跑一遍，对比路径与译文，就能看出质量有没有变化。

## 注意

这四张图的文字相同，所以也能用来检查语言识别：`tag=` 应当是日 / 俄 / 英 / 韩，判错说明 OCR 语言选择有问题。
