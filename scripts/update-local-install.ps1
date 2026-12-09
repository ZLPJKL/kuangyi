<#
.SYNOPSIS
    把本机安装目录升级到刚打包出来的最新构建（保留离线模型，自动重启）。

.DESCRIPTION
    发布流程的最后一步。以后每发一个版本都跑一次，机器上的框译就跟着更新，
    不用再手动解压。

    做的事：
      1. 读打包产物 artifacts/release/staging 里的版本；
      2. 和安装目录里的版本比对，一样就直接退出；
      3. 停掉正在运行的实例；
      4. 旧 bin 改名备份，铺上新 bin；
      5. 把旧备份里的 models 搬回来（1.5 GB，移动而不是复制，不用重下）；
      6. 更新根目录的说明文档与启动器；
      7. 重新启动；最后删掉备份。
    任何一步失败都会把旧 bin 还原回去。

    默认安装目录是仓库的上一级（源码/ 与 bin/ 同级的那层），也可以用 -InstallDir 指定。

.EXAMPLE
    pwsh scripts/update-local-install.ps1

.EXAMPLE
    pwsh scripts/update-local-install.ps1 -Force -NoLaunch
#>
param(
    [string]$InstallDir,
    [string]$Source,
    [switch]$Force,
    [switch]$NoLaunch,
    [switch]$KeepBackup
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
if (-not $InstallDir) {
    $InstallDir = Split-Path $root -Parent
}
if (-not $Source) {
    $Source = Join-Path $root "artifacts\release\staging"
}
if (-not [System.IO.Path]::IsPathRooted($InstallDir)) {
    $InstallDir = Join-Path $root $InstallDir
}
if (-not [System.IO.Path]::IsPathRooted($Source)) {
    $Source = Join-Path $root $Source
}

$sourceBin = Join-Path $Source "bin"
$sourceExe = Join-Path $sourceBin "KuangYi.exe"
if (-not (Test-Path -LiteralPath $sourceExe)) {
    throw "找不到打包产物：$sourceExe。先运行 scripts/package-release.ps1。"
}

$targetVersion = (Get-Item -LiteralPath $sourceExe).VersionInfo.ProductVersion
$installBin = Join-Path $InstallDir "bin"
$installedExe = Join-Path $installBin "KuangYi.exe"
$installedVersion = if (Test-Path -LiteralPath $installedExe) {
    (Get-Item -LiteralPath $installedExe).VersionInfo.ProductVersion
    }
else {
    $null
}

Write-Host "安装目录：$InstallDir"
Write-Host "已安装：$(if ($installedVersion) { $installedVersion } else { '（无）' })    目标：$targetVersion"

if ($installedVersion -eq $targetVersion -and -not $Force) {
    Write-Host "已经是最新版本，不需要更新。"
    return
}

# 1. 停掉正在跑的实例，否则文件被占用
$running = @(Get-Process -Name KuangYi -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Host "停止正在运行的实例：$(($running | ForEach-Object { $_.Id }) -join ', ')"
    $running | Stop-Process -Force
    Start-Sleep -Seconds 2
}

# 2. 备份旧 bin
$backup = $null
try {
    if (Test-Path -LiteralPath $installBin) {
        $suffix = if ($installedVersion) { $installedVersion } else { "old" }
        $backup = Join-Path $InstallDir ("bin.bak-" + $suffix)
        if (Test-Path -LiteralPath $backup) {
            Remove-Item -LiteralPath $backup -Recurse -Force
        }
        Move-Item -LiteralPath $installBin -Destination $backup
        Write-Host "旧版已备份：$(Split-Path $backup -Leaf)"
    }

    # 3. 铺新 bin
    Copy-Item -LiteralPath $sourceBin -Destination $installBin -Recurse
    $fileCount = (Get-ChildItem -LiteralPath $installBin -Recurse -File | Measure-Object).Count
    Write-Host "新程序已就位：$fileCount 个文件"

    # 4. 把模型搬回来（同一分区内是改名，不复制）
    if ($backup) {
        $oldModels = Join-Path $backup "models"
        if (Test-Path -LiteralPath $oldModels) {
            Move-Item -LiteralPath $oldModels -Destination (Join-Path $installBin "models")
            $size = (Get-ChildItem -LiteralPath (Join-Path $installBin "models") -Recurse -File | Measure-Object Length -Sum).Sum / 1GB
            Write-Host ("离线模型已保留：{0:N2} GB" -f $size)
        }
        else {
            Write-Warning "旧版里没有 models 目录；离线翻译需要单独下载语言包。"
        }
    }

    # 5. 根目录文档与启动器
    Get-ChildItem -LiteralPath $Source -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $InstallDir $_.Name) -Force
    }
}
catch {
    Write-Warning "更新失败，正在还原旧版本：$($_.Exception.Message)"
    if ($backup -and (Test-Path -LiteralPath $backup)) {
        if (Test-Path -LiteralPath $installBin) {
            Remove-Item -LiteralPath $installBin -Recurse -Force
        }
        Move-Item -LiteralPath $backup -Destination $installBin
        Write-Warning "已还原到 $installedVersion"
    }
    throw
}

# 6. 重新启动
if (-not $NoLaunch) {
    $launcher = Join-Path $InstallDir "框译.exe"
    if (Test-Path -LiteralPath $launcher) {
        Start-Process -FilePath $launcher | Out-Null
        Write-Host "已重新启动。"
    }
    else {
        Write-Warning "没找到启动器 框译.exe，请手动运行 bin\KuangYi.exe。"
    }
}

# 7. 清理备份
if ($backup -and -not $KeepBackup) {
    try {
        Remove-Item -LiteralPath $backup -Recurse -Force
        Write-Host "已清理备份。"
    }
    catch {
        Write-Warning "备份没删掉（可能仍有文件被占用）：$backup"
    }
}

Write-Host ""
Write-Host "完成：$installedVersion -> $targetVersion"
