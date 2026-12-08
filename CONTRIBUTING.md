# 参与贡献

感谢你愿意改进框译。

## 提交 Issue

- 先搜索是否已有相同问题。
- Bug 请附上框译版本、Windows 版本、复现步骤和日志：
  `%LOCALAPPDATA%\KuangYi\logs\app.log`
- **不要粘贴 API Key、截图中的敏感文字或个人信息。**

## 提交代码

1. Fork 并创建分支。
2. 保持现有代码风格，不提交 `bin/`、`obj/`、`models/`、`*.zip` 或个人设置。
3. 修改核心逻辑时请同步补充 `tests/KuangYi.Tests`。
4. 提交前运行：

```pwsh
dotnet build KuangYi.sln -c Release
dotnet run --project tests/KuangYi.Tests -c Release
```

5. 在 Pull Request 中说明改动、验证方式和已知限制。

## 分支与 CI

`main` 已启用分支保护：

- 合并前需要 GitHub Actions 的 `build` 检查通过
- 禁止 force push 和删除 `main`
- 建议在 Fork 或功能分支提交 Pull Request，不要直接推送 `main`

CI 会执行：

```text
restore → build → KuangYi.Tests
```

## 文档

用户文档统一放在 `docs/`：

- `免责声明.txt`、`DeepL注册及使用教程.txt`、`LibreTranslate自建教程.txt`
  由 `KuangYi.App.csproj` 通过 `Content` 链接复制到输出目录，程序运行时从程序目录读取。
  **不要在 `src/` 下再放一份副本**，否则两边会走样。
- 其余文档（`FAQ.md`、`启动说明.txt`、`术语表说明.txt`、`离线模型.md`）只供仓库阅读与发布包使用。
- 版本发布说明写在 `docs/release-notes-vX.Y.Z.md`，发布时作为 GitHub Release 正文。

## 启动器

`tools/KuangYi.Launcher` 生成发布包根目录的「框译.exe」，只负责转交给 `bin\KuangYi.exe`。
它**故意锁定 .NET Framework 4.0 与 C# 7.3**：这是 Win10/11 自带的运行时，不需要用户另装。
不要把它「升级」到 net10.0——那样启动器会变成唯一的前置依赖，自包含发布也就失去意义了。

## 模型与许可证

模型和第三方组件遵循各自许可证，见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
