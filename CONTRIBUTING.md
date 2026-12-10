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

## 发版

1. 改 `src/KuangYi.Core/Properties/BuildVersion.cs` 的版本号，补 `CHANGELOG.md` 与
   `docs/release-notes-vX.Y.Z.md`（发布说明就是 Release 正文）。
2. 打包（模型没换时用 `-ModelsSha` 填已发布的哈希，本地不需要留 1.16 GB 的压缩包）：

   ```pwsh
   pwsh scripts/package-release.ps1 -ModelsSha 308938D1D3B95C30621FC45457942518376CE95DD5A0EB1B41576ED4E86BD7B2
   ```

3. 推 `main` 与 tag，建 Release，挂 `KuangYi-vX.Y.Z-win-x64.zip` 和 `SHA256SUMS.txt`。

**本机安装目录跟着一起更新**：打包时加 `-InstallLocal`，脚本会在出包后自动把本机那份
框译升级到新版本——停掉旧实例、备份旧 `bin`、换新程序、把 `models` 搬回来（不重下）、
更新说明文档、重新启动、清理备份。版本已经相同就跳过，任何一步失败都会自动还原。

```pwsh
pwsh scripts/package-release.ps1 -ModelsSha 308938D1D3B95C30621FC45457942518376CE95DD5A0EB1B41576ED4E86BD7B2 -InstallLocal
```

单独跑也可以：`pwsh scripts/update-local-install.ps1`（加 `-Force` 强制重装，
`-NoLaunch` 不重启）。默认安装目录是仓库的上一级。

**离线语言包只在模型真的变了才更新。** 不要把 1.16 GB 的模型包往每个版本重复上传：
它固定在 tag 为 `models` 的那个 Release 里（程序的「下载离线语言包」会先查最新版、
再扫最近 10 个 Release、最后回落到这个固定地址）。只有 SHA256 变化时才替换那一个文件，
并同步更新该 Release 的 `SHA256SUMS.txt`。

普通版本的 `SHA256SUMS.txt` 里仍然列出模型包的哈希，这样用户从固定 Release 取模型后，
也能和版本内的校验文件对上。模型没换时用 `-ModelsSha <已发布哈希>` 直接写进去；
只有模型真的更新了，才用 `-ModelsZip <本地压缩包>` 重新算一次（那时也要重新上传那一个文件）。

## 自检清单

改完别急着说“好了”，先自己过一遍：

- [ ] `dotnet build KuangYi.sln -c Release --no-incremental`：0 错误；警告数不超过改动前，
      有新增就说明原因或者先修掉
- [ ] `dotnet run --project tests/KuangYi.Tests -c Release --no-build`：全部通过
- [ ] **PowerShell 先小范围验证再批量跑**：数组切片、管道、`-Include` 这类容易写错的地方，
      先用一行数据或单个文件试一次，确认输出对了再对全仓执行。
      命令报错就修到跑通再往下走，别把半成品结果当结论
- [ ] 动过界面：实际打开点一遍——有没有重复入口、点不动的按钮、错位的排版
- [ ] 动过文档或链接：相对链接逐个确认目标文件存在
- [ ] 发版之后：Release 资产 digest 与 `SHA256SUMS.txt` 对得上、CI 绿、
      本机已由 `update-local-install.ps1` 升到同一版本

## 模型与许可证

模型和第三方组件遵循各自许可证，见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
