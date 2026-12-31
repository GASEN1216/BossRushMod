# 鸭皇图鉴立绘 AssetBundle 一键构建。
#
# 做三件事：把 Mod 侧生成的立绘拷进兄弟 Unity 工程 -> 调 Unity 跑构建器 -> 把产物拷回 Mod 的 Assets/ui。
#
# 注意（都踩过）：
#   - 2026-11-27 起反过来了：个人版授权下图形界面模式的编辑器在第一次脚本域加载后就退出（退出码 0、
#     什么都没打），必须加 -batchmode（-force-d3d11 与 tools/optimize_unity_resources.py 一致）。
#     所以下面还要核对导出文件确实比开跑前新，不能只看退出码。
#   - Unity 会独占工程锁，跑之前必须先关掉已打开的同一工程。
#   - 构建器本身会回读校验 asset 命名与数量，命名不符会以非零码退出，别只看有没有生成文件。

$ErrorActionPreference = 'Stop'

$ModRoot     = Split-Path -Parent $PSScriptRoot
# 作者工程位置：环境变量优先，其次仓库同级目录，最后历史位置（与 tools/unity_project_path.py 同口径）。
$UnityProj   = $env:BOSSRUSH_UNITY_PROJECT
if (-not $UnityProj) {
    $sibling = Join-Path (Split-Path -Parent $ModRoot) 'duckov_modding-main\UnityFiles\BossRush'
    if (Test-Path (Join-Path $sibling 'Assets')) { $UnityProj = $sibling }
    else { $UnityProj = 'D:\code\ykf\duckov_modding-main\UnityFiles\BossRush' }
}
# Editor 版本必须与 ProjectVersion.txt 一致；换版本会触发整工程重新导入。
$UnityExe    = $env:BOSSRUSH_UNITY_EDITOR
if (-not $UnityExe -or -not (Test-Path $UnityExe)) {
    $UnityExe = 'E:\Unity\2022.3.62f3\Editor\Unity.exe'
}
if (-not (Test-Path $UnityExe)) {
    $UnityExe = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe'
}
$SrcDir      = Join-Path $ModRoot 'Assets\ui\Codex'
$DstDir      = Join-Path $UnityProj 'Assets\UI\Codex'
$ExportPath  = Join-Path $UnityProj 'CodexExport\codex_portraits'
$FinalPath   = Join-Path $ModRoot 'Assets\ui\codex_portraits'
$LogPath     = Join-Path $ModRoot 'output\unity_codex_build.log'

if (-not (Test-Path $UnityExe)) { throw "找不到 Unity: $UnityExe" }
if (-not (Test-Path $SrcDir))   { throw "找不到立绘源目录: $SrcDir（先跑 tools/gen_codex_art.py）" }

# 同一个包装两种立绘：Boss 的 codex_portrait_*，百兽志的 bestiary_portrait_*（2026-12-01 起，百兽志计划 13.1）。
$Patterns    = @('codex_portrait_*.png', 'bestiary_portrait_*.png')
# GetPortrait 对这三组调用 ModSprites.Get，由图标包提供，不能重复收入立绘包。
$FromIconBundle = '^codex_portrait_bossrush_(myriad_|moonwatch_|stormenvoy_|stormlord\.png$)'
$pngs = @($Patterns | ForEach-Object { Get-ChildItem -Path $SrcDir -Filter $_ -File } |
    Where-Object { $_.Name -notmatch $FromIconBundle })
if ($pngs.Count -eq 0) { throw "源目录里没有 codex_portrait_*.png / bestiary_portrait_*.png" }
Write-Host "[1/4] 源立绘 $($pngs.Count) 张"

New-Item -ItemType Directory -Force -Path $DstDir | Out-Null
# Unity 递归扫描目录，遗留文件也会被打包。构建前报出多余路径，由作者处理。
$extra = @(Get-ChildItem -LiteralPath $DstDir -File -Recurse -Filter '*.png' |
    Where-Object { $_.Name -match '^(codex|bestiary)_portrait_' -and
        ($_.DirectoryName -ne (Get-Item -LiteralPath $DstDir).FullName -or $_.Name -notin $pngs.Name) })
if ($extra.Count) { throw "作者工程有不在本次清单内的立绘: $($extra.FullName -join ', ')" }
foreach ($png in $pngs) { Copy-Item -LiteralPath $png.FullName -Destination $DstDir -Force }
Write-Host "[2/4] 已拷入 Unity 工程: $DstDir"

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $LogPath) | Out-Null
Write-Host "[3/4] 调 Unity 构建（首次导入 36 张贴图可能要几分钟）..."
# 必须用 Start-Process -Wait：Unity.exe 是 GUI 程序，直接用 & 调不会等它结束，
# $LASTEXITCODE 会是空的，而且外层任务一结束还会把正在启动的 Unity 子进程带走
# （表现为日志停在 "Begin MonoManager ReloadAssembly"、没有任何产物）。
$before = if (Test-Path $ExportPath) { (Get-Item $ExportPath).LastWriteTime } else { [datetime]::MinValue }
$proc = Start-Process -FilePath $UnityExe -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11',
    '-projectPath', $UnityProj,
    '-executeMethod', 'CodexPortraitBundleBuilder.BuildOnlyAndExit',
    '-logFile', $LogPath
)
$code = $proc.ExitCode
if ($code -ne 0) {
    Write-Host "Unity 退出码 $code，日志尾部："
    if (Test-Path $LogPath) { Get-Content $LogPath -Tail 40 }
    throw "AssetBundle 构建失败"
}

# batchmode 可能提前脱离，等占着工程的编辑器真正退出再验产物。
while (Get-Process -Name Unity -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 5 }
if (-not (Test-Path $ExportPath)) { throw "构建器没有产出 bundle: $ExportPath" }
if ((Get-Item $ExportPath).LastWriteTime -le $before) { throw "导出文件没有更新，Unity 没真正构建: $ExportPath（看 $LogPath）" }
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $FinalPath) | Out-Null
Copy-Item -Path $ExportPath -Destination $FinalPath -Force
$size = (Get-Item $FinalPath).Length
Write-Host "[4/4] 已落位: $FinalPath（$size bytes）"
Write-Host "接下来跑 compile_official.bat，部署步骤会把它复制进游戏目录。"
