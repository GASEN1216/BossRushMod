[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Template,
    [Parameter(Mandatory = $true)][string]$Installed,
    [Parameter(Mandatory = $true)][string]$Output
)

$ErrorActionPreference = 'Stop'
$encoding = [System.Text.UTF8Encoding]::new($false, $true)
$namePattern = '(?im)^[ \t]*name[ \t]*=[ \t]*(?<value>[^\r\n]*)'
$versionPattern = '(?im)^(?<prefix>[ \t]*version[ \t]*=[ \t]*)(?<value>[^\r\n]*?)(?<suffix>[ \t]*)\r?$'
$publishedPattern = '(?im)^[ \t]*publishedFileId[ \t]*=[ \t]*(?<value>[^\r\n]*)'

function Read-CoopMetadata([string]$Path) {
    $fullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    $text = [System.IO.File]::ReadAllText($fullPath, $encoding)
    $names = [regex]::Matches($text, $namePattern)
    $versions = [regex]::Matches($text, $versionPattern)
    $ids = [regex]::Matches($text, $publishedPattern)
    if ($names.Count -ne 1 -or $names[0].Groups['value'].Value.Trim() -cne 'BossRushCoop' -or
        $versions.Count -ne 1 -or $versions[0].Groups['value'].Value -notmatch '^\d+\.\d+\.\d+$' -or
        $ids.Count -gt 1) {
        throw "Invalid BossRushCoop metadata: $Path"
    }
    $item = if ($ids.Count) { $ids[0].Groups['value'].Value.Trim() } else { '0' }
    if ($item -notmatch '^0+$' -and $item -cne '3822961339') {
        throw "Wrong Workshop item ID for BossRushCoop: $Path"
    }
    return [pscustomobject]@{ Text = $text; Version = $versions[0].Groups['value']; Item = $item }
}

$release = Read-CoopMetadata $Template
if ($release.Item -notmatch '^0+$') {
    throw 'The local build metadata template must be unregistered.'
}

$metadata = $release.Text
if (Test-Path -LiteralPath $Installed) {
    $current = Read-CoopMetadata $Installed
    if ($current.Item -eq '3822961339') {
        $version = $current.Version
        $metadata = $current.Text.Remove($version.Index, $version.Length).Insert($version.Index, $release.Version.Value)
    }
}

$outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
[System.IO.File]::WriteAllText($outputPath, $metadata, $encoding)
