# Stage the existing batch copy list outside Mods. Only the two same-volume
# renames below publish a release. Never write through links in an existing mod.
param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [Parameter(Mandatory=$true)][string]$GameRoot
)
$ErrorActionPreference = 'Stop'
$source = [IO.Path]::GetFullPath($SourceRoot).TrimEnd('\')
$data = [IO.Path]::GetFullPath((Join-Path $GameRoot 'Duckov_Data'))
$mods = Join-Path $data 'Mods'
$live = Join-Path $mods 'BossRush'
$id = [Guid]::NewGuid().ToString('N')
$work = Join-Path $data ('.br-' + $id)
$stage = Join-Path $work 'Duckov_Data\Mods\BossRush'
$previous = Join-Path $work 'previous'
$backup = Join-Path $source "Build\resource-release-backups\$id"
$created = $false
$published = $false
$lock = $null
$oldStage = $env:BOSSRUSH_STAGE_ROOT

function Assert-ReleaseDirectory([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        $entry = Get-Item -Force -LiteralPath $Path
        if (-not $entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Expected a plain release directory: $Path"
        }
    }
}
function Get-ReleaseDigest([string]$Path) {
    $file = [IO.File]::OpenRead($Path)
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($algorithm.ComputeHash($file)) }
    finally { $algorithm.Dispose(); $file.Dispose() }
}
function Get-PreviousFiles([string]$Root) {
    $queue = New-Object 'System.Collections.Generic.Stack[string]'
    $queue.Push($Root)
    while ($queue.Count) {
        foreach ($entry in Get-ChildItem -LiteralPath $queue.Pop() -Force) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $($entry.FullName)" }
            if ($entry.PSIsContainer) { $queue.Push($entry.FullName) }
            $entry
        }
    }
}

function Get-ReleaseStamp($Entry) {
    if ($Entry.PSIsContainer) { return 'directory' }
    return "$($Entry.Length)/$($Entry.LastWriteTimeUtc.Ticks)"
}

function Restore-InterruptedInstall {
    if ([IO.Directory]::Exists($live)) { return }
    $candidate = $null
    foreach ($folder in Get-ChildItem -LiteralPath $data -Directory -Filter '.br-*' -Force) {
        if ($folder.Name -notmatch '^\.br-([0-9a-f]{32})$') { continue }
        $token = $Matches[1]
        Assert-ReleaseDirectory $folder.FullName
        $old = Join-Path $folder.FullName 'previous'
        if (-not (Test-Path -LiteralPath $old)) { continue }
        Assert-ReleaseDirectory $old
        $marker = Get-Item -LiteralPath (Join-Path $folder.FullName '.bossrush-stage') -Force
        if (($marker.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            [IO.File]::ReadAllText($marker.FullName) -ne $token -or $null -ne $candidate) {
            throw "Ambiguous or unverified previous installation in $data"
        }
        $candidate = $old
    }
    if ($null -ne $candidate) {
        Get-PreviousFiles $candidate | Out-Null
        [void][IO.Directory]::CreateDirectory($mods)
        [IO.Directory]::Move($candidate, $live)
        Write-Host 'Recovered previous installation after an interrupted switch.'
    }
}

function Assert-ModMetadata([string]$Path) {
    # Duckov.Modding.ModManager.TryProcessModFolder requires a case-sensitive name key.
    $name = $null
    foreach ($line in [IO.File]::ReadLines($Path)) {
        if ($line.Trim() -cmatch '^name\s*=\s*(.+)$') { $name = $Matches[1].Trim() }
    }
    if ($name -cne 'BossRush') { throw "Invalid BossRush name in $Path" }
}

try {
    if (-not [IO.File]::Exists((Join-Path $data 'Managed\Assembly-CSharp.dll'))) { throw 'Invalid game root.' }
    if (($source + '\').StartsWith($live + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The build workspace must be outside the installed mod.'
    }
    foreach ($path in @($data, $mods, $live)) { Assert-ReleaseDirectory $path }
    # Exclude concurrent releases from other workspaces targeting this game.
    $lockPath = Join-Path $data '.bossrush-release.lock'
    if (Test-Path -LiteralPath $lockPath) {
        if ((Get-Item -LiteralPath $lockPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'Invalid release lock.'
        }
        # A stale lock after power loss is safe to reuse. Never delete an existing file.
        $lock = [IO.File]::Open($lockPath, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    } else {
        $lock = [IO.FileStream]::new($lockPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite,
            [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
    }
    Restore-InterruptedInstall
    $metadata = Join-Path $source 'info.ini'
    if (-not [IO.File]::Exists($metadata)) { $metadata = Join-Path $live 'info.ini' }
    if (-not [IO.File]::Exists($metadata)) { throw 'Missing required mod info.ini.' }
    Assert-ModMetadata $metadata
    foreach ($name in @('Build\BossRush.dll','Assets\Moonwatch\moonwatch_greens.bytes')) {
        $item = Get-Item -LiteralPath (Join-Path $source $name)
        if ($item.PSIsContainer -or $item.Length -eq 0) { throw "Missing or empty release file: $name" }
    }
    $bundleTool = Join-Path $PSScriptRoot 'Deploy-ResourceBundles.ps1'
    & $bundleTool -SourceRoot $source -TargetRoot $live -PreflightOnly
    if ($LASTEXITCODE -ne 0) { throw 'AssetBundle preflight failed.' }
    & (Join-Path $PSScriptRoot 'Deploy-BestiaryBodies.ps1') -SourceRoot $source -TargetRoot $live -PreflightOnly

    $stationParts = @('DispatchPedestal','WingedDispatchBox','DispatchWingLeft','DispatchWingRight','Counter','GiantReceiptStamp')
    foreach ($part in $stationParts) {
        $asset = Join-Path $source "Assets\FieldAdventures\$part.brcm"
        if (-not [IO.File]::Exists($asset) -or (Get-Item -LiteralPath $asset).Length -eq 0) {
            throw "Missing station part $part"
        }
    }
    $hadInstall = [IO.Directory]::Exists($live)
    if (Test-Path -LiteralPath $work) { throw 'Release scratch path is already occupied.' }
    [void][IO.Directory]::CreateDirectory($stage)
    $created = $true
    [IO.File]::WriteAllText((Join-Path $work '.bossrush-stage'), $id)
    $env:BOSSRUSH_STAGE_ROOT = $work
    & (Join-Path $source 'compile_official.bat') --stage-release
    if (-not $? -or $LASTEXITCODE -ne 0) { throw 'Staged installation failed.' }
    # Validate first installs too. Windows PowerShell may lose the batch exit code
    # after a nested script. Do not publish a partial stage in that case.
    foreach ($part in $stationParts) {
        $rel = "Assets\FieldAdventures\$part.brcm"
        $dest = Join-Path $stage $rel
        if (-not [IO.File]::Exists($dest) -or (Get-ReleaseDigest $dest) -ne (Get-ReleaseDigest (Join-Path $source $rel))) {
            throw "Staged station part missing or corrupt: $part"
        }
    }
    if (-not $hadInstall) {
        & $bundleTool -SourceRoot $source -TargetRoot $stage -VerifyOnly
        if ($LASTEXITCODE -ne 0) { throw 'First installation verification failed.' }
    }

    # Never seed a stage with hardlinks. Preserve configuration and custom files
    # that the release does not supply. Keep changed originals in the build backup.
    if ($hadInstall) {
        $stamps = @{}
        foreach ($entry in Get-PreviousFiles $live) {
            $rel = $entry.FullName.Substring($live.Length + 1)
            $stamps[$rel] = Get-ReleaseStamp $entry
            $to = Join-Path $stage $rel
            if ($entry.PSIsContainer) {
                [void][IO.Directory]::CreateDirectory($to)
                continue
            }
            $digest = Get-ReleaseDigest $entry.FullName
            if ([IO.File]::Exists($to)) {
                if ($digest -eq (Get-ReleaseDigest $to)) { continue }
                $to = Join-Path $backup $rel
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
            }
            [IO.File]::Copy($entry.FullName, $to, $false)
            if ($digest -ne (Get-ReleaseDigest $to)) { throw "Previous file changed during staging: $rel" }
        }
        # Check the merged tree, including pre-existing body parts and custom files.
        & (Join-Path $PSScriptRoot 'Deploy-BestiaryBodies.ps1') -SourceRoot $source -TargetRoot $stage
        & $bundleTool -SourceRoot $source -TargetRoot $stage -VerifyOnly
        if ($LASTEXITCODE -ne 0) { throw 'Merged release verification failed.' }
    }

    Assert-ModMetadata (Join-Path $stage 'info.ini')
    [void][IO.Directory]::CreateDirectory($mods)
    if ($hadInstall) { [IO.Directory]::Move($live, $previous) }
    try {
        if ($hadInstall) {
            # The game can update local settings while the new bundles are verified.
            foreach ($entry in Get-PreviousFiles $previous) {
                $rel = $entry.FullName.Substring($previous.Length + 1)
                if ($stamps[$rel] -ne (Get-ReleaseStamp $entry)) { throw "Installation changed during staging: $rel" }
                $stamps.Remove($rel)
            }
            if ($stamps.Count) { throw 'Installed files removed during staging.' }
        }
        [IO.Directory]::Move($stage, $live)
        $published = $true
    } catch {
        if ($hadInstall) {
            [IO.Directory]::Move($previous, $live)
            Write-Host 'Previous installation restored.'
        }
        throw
    }
    Write-Host "Published BossRush to $live"
    if ([IO.Directory]::Exists($backup)) { Write-Host "Changed files backed up in $backup" }
} finally {
    $env:BOSSRUSH_STAGE_ROOT = $oldStage
    if ($null -ne $lock) { $lock.Dispose() }
    # A failed rollback must leave the original installation recoverable.
    if ($created -and -not $published -and [IO.Directory]::Exists($previous)) {
        Write-Warning "Restore the previous installation from $previous"
    } elseif ($created) {
        try {
            $actual = (Resolve-Path -LiteralPath $work).ProviderPath
            Assert-ReleaseDirectory $actual
            if ($actual -ne (Join-Path $data ('.br-' + $id)) -or
                [IO.File]::ReadAllText((Join-Path $actual '.bossrush-stage')) -ne $id) {
                throw "Unexpected release scratch path: $actual"
            }
            Remove-Item -LiteralPath $actual -Force -Recurse
        } catch { Write-Warning "Could not remove release scratch directory $work. $_" }
    }
}
