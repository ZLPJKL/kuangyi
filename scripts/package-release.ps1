<#
.SYNOPSIS
    打包一个可直接发布的框译 zip，并生成 SHA256SUMS.txt。

.DESCRIPTION
    以前发布包是手工拼的，仓库 docs/ 和发行目录各维护一份文档，很容易走样
    （v1.3.0 之前 docs/启动说明.txt 一直停在 v1.0）。这个脚本把打包收敛成一条命令：

      1. 从 src/KuangYi.Core/Properties/BuildVersion.cs 读版本号；
      2. 自包含发布程序到 staging/bin；
      3. 从 docs/ 取全部说明文档，按发布名复制到 staging 根目录；
      4. 复制启动器 框译.exe；
      5. 打包成 KuangYi-v<版本>-win-x64.zip，算出 SHA256SUMS.txt。

    文档只有 docs/ 一个来源；脚本会校验 bin\KuangYi.exe 与三份说明的头部版本，
    对不上只警告不中断（方便临时打调试包）。

    离线语言包不在这里上传：它固定在 tag 为 models 的 Release 里，只有模型 SHA 变了才替换。
    -ModelsZip 传本地压缩包时顺带算哈希；本地不保留那个 1.16 GB 包时，用 -ModelsSha 直接
    写已发布的哈希，SHA256SUMS.txt 一样能和线上对得上。

.EXAMPLE
    pwsh scripts/package-release.ps1

.EXAMPLE
    pwsh scripts/package-release.ps1 -ModelsZip "..\发行包\KuangYi-models.zip"
#>
param(
    [string]$Version,
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Output = "artifacts/release",
    [string]$Launcher,
    [string]$ModelsZip,
    [string]$ModelsSha,
    [switch]$SkipPublish,
    [switch]$InstallLocal
)

$ErrorActionPreference = "Stop"

function Resolve-Dotnet {
    $candidates = @()
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        $candidates += $command.Source
    }
    $candidates += (Join-Path $env:LOCALAPPDATA "dotnet-sdk10\dotnet.exe")
    $candidates += (Join-Path $env:LOCALAPPDATA "dotnet-sdk8\dotnet.exe")
    $candidates += "C:\Program Files\dotnet\dotnet.exe"

    foreach ($candidate in ($candidates | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $candidate)) {
            continue
        }
        $sdks = & $candidate --list-sdks 2>$null
        if ($LASTEXITCODE -eq 0 -and $sdks) {
            return $candidate
        }
    }
    return $null
}

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    if (-not $Version) {
        $versionFile = Join-Path $root "src\KuangYi.Core\Properties\BuildVersion.cs"
        if (-not (Test-Path -LiteralPath $versionFile)) {
            throw "找不到版本文件：$versionFile"
        }
        $match = Select-String -LiteralPath $versionFile -Pattern 'Number\s*=\s*"([^"]+)"' | Select-Object -First 1
        if (-not $match) {
            throw "无法从 BuildVersion.cs 解析版本号"
        }
        $Version = $match.Matches[0].Groups[1].Value
    }

    Write-Host "版本：$Version"

    # 统一用绝对路径：.NET 的文件 API 走进程工作目录，不认 PowerShell 的当前位置
    if (-not [System.IO.Path]::IsPathRooted($Output)) {
        $Output = Join-Path $root $Output
    }
    if ($ModelsZip -and -not [System.IO.Path]::IsPathRooted($ModelsZip)) {
        $ModelsZip = Join-Path $root $ModelsZip
    }

    $staging = Join-Path $Output "staging"
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $staging | Out-Null

    # 1. 程序本体（自包含，和已发布版本保持一致）
    $binDir = Join-Path $staging "bin"
    if ($SkipPublish -and (Test-Path -LiteralPath $binDir)) {
        Write-Host "跳过发布，复用现有 bin"
    }
    else {
        & (Join-Path $PSScriptRoot "publish.ps1") `
            -Configuration $Configuration `
            -Runtime $Runtime `
            -SelfContained `
            -SkipModels `
            -Output (Join-Path $Output "staging/bin")
    }

    $exePath = Join-Path $binDir "KuangYi.exe"
    if (-not (Test-Path -LiteralPath $exePath)) {
        throw "发布目录里没有 KuangYi.exe：$binDir"
    }

    # 2. 说明文档：唯一来源是 docs/
    $documents = @(
        @{ Source = "docs\启动说明.txt";               Target = "启动说明.txt" },
        @{ Source = "docs\安装说明.txt";               Target = "安装说明.txt" },
        @{ Source = "docs\目录说明.txt";               Target = "目录说明.txt" },
        @{ Source = "docs\术语表说明.txt";             Target = "术语表说明.txt" },
        @{ Source = "docs\免责声明.txt";               Target = "免责声明.txt" },
        @{ Source = "docs\DeepL注册及使用教程.txt";     Target = "DeepL注册及使用教程.txt" },
        @{ Source = "docs\LibreTranslate自建教程.txt";  Target = "LibreTranslate自建教程.txt" },
        @{ Source = "docs\离线模型.md";                Target = "离线模型说明.md" },
        @{ Source = "THIRD-PARTY-NOTICES.md";         Target = "第三方组件与模型许可.md" },
        @{ Source = "LICENSE";                        Target = "LICENSE.txt" },
        @{ Source = "CHANGELOG.md";                   Target = "CHANGELOG.md" }
    )

    foreach ($document in $documents) {
        $source = Join-Path $root $document.Source
        if (-not (Test-Path -LiteralPath $source)) {
            throw "缺少文档：$($document.Source)"
        }
        $destination = Join-Path $staging $document.Target
        Copy-Item -LiteralPath $source -Destination $destination -Force

        # 三份说明的头部带版本号，打包时统一盖成当前版本，免得每次发版手改漏改
        if ($document.Target -in @("启动说明.txt", "安装说明.txt", "目录说明.txt")) {
            $raw = [System.IO.File]::ReadAllText($destination)
            $stamped = $raw -replace '框译 v[0-9]+(\.[0-9]+)* ·', "框译 v$Version ·"
            [System.IO.File]::WriteAllText($destination, $stamped, (New-Object System.Text.UTF8Encoding($false)))
        }
    }

    # 3. 启动器：从 tools/KuangYi.Launcher 现场编译，不再依赖某个压缩包里的旧 exe
    $launcherProject = Join-Path $root "tools\KuangYi.Launcher\KuangYi.Launcher.csproj"
    $builtLauncher = Join-Path $root "tools\KuangYi.Launcher\bin\$Configuration\net40\框译.exe"

    if (-not $Launcher -and (Test-Path -LiteralPath $launcherProject)) {
        $dotnet = Resolve-Dotnet
        if ($dotnet) {
            & $dotnet build $launcherProject -c $Configuration -v quiet --nologo | Out-Null
            if ($LASTEXITCODE -ne 0) {
                throw "启动器编译失败：$launcherProject"
            }
        }
        elseif (-not (Test-Path -LiteralPath $builtLauncher)) {
            throw "找不到 .NET SDK，且启动器尚未编译过，无法打包。"
        }
    }

    if (-not $Launcher) {
        $candidates = @()
        if ($env:KUANGYI_LAUNCHER) {
            $candidates += $env:KUANGYI_LAUNCHER
        }
        $candidates += $builtLauncher
        $candidates += (Join-Path $root "tools\launcher\框译.exe")
        $candidates += (Join-Path (Split-Path $root -Parent) "框译.exe")
        foreach ($candidate in $candidates) {
            if (Test-Path -LiteralPath $candidate) {
                $Launcher = $candidate
                break
            }
        }
    }

    if (-not $Launcher -or -not (Test-Path -LiteralPath $Launcher)) {
        throw "找不到启动器 框译.exe。用 -Launcher <路径> 指定，或确认 tools/KuangYi.Launcher 能编译。"
    }
    Copy-Item -LiteralPath $Launcher -Destination (Join-Path $staging "框译.exe") -Force

    # 4. 版本一致性检查（只警告）
    $exeVersion = (Get-Item -LiteralPath $exePath).VersionInfo.ProductVersion
    if ($exeVersion -ne $Version) {
        Write-Warning "bin\KuangYi.exe 的版本是 $exeVersion，与目标 $Version 不一致"
    }

    foreach ($name in @("启动说明.txt", "安装说明.txt", "目录说明.txt")) {
        $first = Get-Content -LiteralPath (Join-Path $staging $name) -TotalCount 1
        if ($first -notmatch [regex]::Escape("v$Version")) {
            Write-Warning "$name 头部没能盖上 v$Version：「$first」"
        }
    }

    # 5. 打包
    $zipName = "KuangYi-v$Version-win-x64.zip"
    $zipPath = Join-Path $Output $zipName
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $staging,
        $zipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)

    # 6. 校验和
    $lines = @("框译 v$Version 发布包校验", ("=" * 26), "")
    $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    $lines += "$zipHash  $zipName"

    # 模型包只在模型变化时才存在本地；没变的时候用 -ModelsSha 直接写已发布的那个哈希，
    # 这样既不用留 1.16 GB 的压缩包，校验文件也还对得上线上那份。
    $modelsHash = $null
    if ($ModelsZip) {
        if (-not (Test-Path -LiteralPath $ModelsZip)) {
            throw "模型包不存在：$ModelsZip"
        }
        $modelsHash = (Get-FileHash -LiteralPath $ModelsZip -Algorithm SHA256).Hash
    }
    elseif ($ModelsSha) {
        $modelsHash = $ModelsSha.Trim().ToUpperInvariant()
        if ($modelsHash -notmatch '^[0-9A-F]{64}$') {
            throw "-ModelsSha 需要 64 位十六进制：$ModelsSha"
        }
    }

    if ($modelsHash) {
        $lines += "$modelsHash  KuangYi-models.zip"
        $lines += ""
        $lines += "离线模型为固定文件名，不随程序版本变化。"
    }

    $sumsPath = Join-Path $Output "SHA256SUMS.txt"
    $text = ($lines -join [Environment]::NewLine) + [Environment]::NewLine
    [System.IO.File]::WriteAllText($sumsPath, $text, (New-Object System.Text.UTF8Encoding($false)))

    $zipSize = [math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 1)
    $fileCount = (Get-ChildItem -LiteralPath $staging -Recurse -File).Count

    Write-Host ""
    Write-Host "包：$zipPath"
    Write-Host ("大小：{0} MB，文件 {1} 个" -f $zipSize, $fileCount)
    Write-Host "校验：$sumsPath"
    Write-Host "SHA256：$zipHash"

    # 打完之后顺手把本机安装目录也升上去，省得手动解压
    if ($InstallLocal) {
        Write-Host ""
        & (Join-Path $PSScriptRoot "update-local-install.ps1") -Source $staging
    }
}
finally {
    Pop-Location
}
