param(
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$TargetRoot
)

$ErrorActionPreference = 'Stop'
$catalog = Get-Content -LiteralPath (Join-Path $SourceRoot 'Assets/Data/Bestiary.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $catalog.families -or -not $catalog.critters) { throw 'Missing bestiary body catalog' }
$counts = @{ fm_beekeeper = 1 }
foreach ($family in $catalog.families) {
    if (-not $family.body -or $family.body -eq 'none') { continue }
    $counts[$family.id] = switch ($family.body) {
        'segmented' { 5 }
        'stack' { 3 }
        default { 1 }
    }
}
foreach ($critter in $catalog.critters) { $counts[$critter.id] = 1 }
$source = Join-Path $SourceRoot 'Assets/Bestiary/Bodies'
$target = Join-Path $TargetRoot 'Assets/Bestiary/Bodies'
# Preflight the whole source so a missing piece cannot produce a partial installation.
foreach ($id in $counts.Keys) {
    $dir = Join-Path $source $id
    if (@(Get-ChildItem -LiteralPath $dir -Filter 'part_*.brcm' -File).Count -ne $counts[$id]) {
        throw "Incorrect body part count: $id"
    }
    for ($i = 0; $i -lt $counts[$id]; $i++) {
        $part = Join-Path $dir ('part_{0:D2}.brcm' -f $i)
        if (-not (Test-Path -LiteralPath $part -PathType Leaf)) { throw "Missing body part: $part" }
    }
}
$verified = 0
foreach ($id in $counts.Keys) {
    $dir = Join-Path $target $id
    [void][IO.Directory]::CreateDirectory($dir)
    for ($i = 0; $i -lt $counts[$id]; $i++) {
        $name = 'part_{0:D2}.brcm' -f $i
        $from = Join-Path (Join-Path $source $id) $name
        $to = Join-Path $dir $name
        Copy-Item -LiteralPath $from -Destination $to -Force
        if ((Get-FileHash -LiteralPath $from -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $to -Algorithm SHA256).Hash) {
            throw "Bestiary body hash mismatch: $to"
        }
        $verified++
    }
    if (@(Get-ChildItem -LiteralPath $dir -Filter 'part_*.brcm' -File).Count -ne $counts[$id]) {
        throw "Unexpected installed body part: $dir"
    }
}
Write-Output "Verified $verified bestiary body parts ($($counts.Count) models)."
