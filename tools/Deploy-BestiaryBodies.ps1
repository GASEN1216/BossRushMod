param(
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$TargetRoot,
    [switch]$PreflightOnly
)

$ErrorActionPreference = 'Stop'
# The build may launch Windows PowerShell from PowerShell 7 with a different module path.
function Get-BodySha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)) }
    finally { $sha.Dispose(); $stream.Dispose() }
}
$catalog = Get-Content -LiteralPath (Join-Path $SourceRoot 'Assets/Data/Bestiary.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $catalog.families -or -not $catalog.critters) { throw 'Missing bestiary body catalog' }
# Deployables placed by BestiaryConsumables (tools/bestiary_deployable_mesh.py) and storm crystal clusters (tools/storm_cluster_mesh.py).
$counts = @{ fm_beekeeper = 1; deploy_beeswax_candle = 1; deploy_spike_trap = 1; deploy_storm_cluster = 1; zheyue = 1 }
foreach ($family in $catalog.families) {
    if (-not $family.body -or $family.body -eq 'none') { continue }
    $counts[$family.id] = switch ($family.body) {
        'segmented' { 5 }
        'stack' { 3 }
        default { 1 }
    }
}
foreach ($critter in $catalog.critters) { $counts[$critter.id] = 1 }
# Family signature props (tools/bestiary_prop_mesh.py): one part each, shared by every family that wears them.
# Only Tripo props (no src, or src = tripo) live here; body / collectible / item / gear props borrow models
# deployed elsewhere (critter bodies above, collectible showcase models, official items, bestiary gear bundle).
foreach ($family in $catalog.families) {
    foreach ($prop in @($family.props)) {
        if (-not $prop -or -not $prop.model) { continue }
        if ($prop.src -and $prop.src -ne 'tripo') { continue }
        $counts['prop_' + $prop.model] = 1
    }
}
$source = Join-Path $SourceRoot 'Assets/Bestiary/Bodies'
$target = Join-Path $TargetRoot 'Assets/Bestiary/Bodies'
# Preflight the whole source so a missing piece cannot produce a partial installation.
foreach ($id in $counts.Keys) {
    if ($id -notmatch '^[A-Za-z0-9_-]+$') { throw "Invalid bestiary body directory: $id" }
    $dir = Join-Path $source $id
    if (@(Get-ChildItem -LiteralPath $dir -Filter 'part_*.brcm' -File).Count -ne $counts[$id]) {
        throw "Incorrect body part count: $id"
    }
    for ($i = 0; $i -lt $counts[$id]; $i++) {
        $part = Join-Path $dir ('part_{0:D2}.brcm' -f $i)
        if (-not (Test-Path -LiteralPath $part -PathType Leaf)) { throw "Missing body part: $part" }
    }
}
# The storm dragon and the three storm envoys are assembled in code from named pieces (Integration/BossSignature/Storm); without all of them they never spawn.
$named = [ordered]@{
    stormlord = @('head.brcm', 'body.brcm', 'tail.brcm', 'wing.brcm', 'claw.brcm', 'limb.brcm', 'ribbon.png', 'stormlord_fx', 'stormlord_shadow')
    tg_envoy_anchor = @('hull.brcm', 'boom_hook.brcm', 'hook.brcm', 'boom_chain.brcm', 'chain.brcm', 'anchor.brcm')
    ls_envoy_derail = @('engine.brcm', 'tender.brcm', 'car.brcm')
    si_envoy_longsail = @('body.brcm', 'head.brcm', 'wing_right.brcm', 'wing_left.brcm', 'leg_right.brcm', 'leg_left.brcm')
}
foreach ($id in $named.Keys) {
    foreach ($name in $named[$id]) {
        if (-not (Test-Path -LiteralPath (Join-Path $source "$id/$name") -PathType Leaf)) { throw "Missing storm boss piece: $id/$name" }
    }
}
if ($PreflightOnly) { return }
$verified = 0
foreach ($id in $counts.Keys) {
    $dir = Join-Path $target $id
    [void][IO.Directory]::CreateDirectory($dir)
    for ($i = 0; $i -lt $counts[$id]; $i++) {
        $name = 'part_{0:D2}.brcm' -f $i
        $from = Join-Path (Join-Path $source $id) $name
        $to = Join-Path $dir $name
        Copy-Item -LiteralPath $from -Destination $to -Force
        if ((Get-BodySha256 $from) -ne (Get-BodySha256 $to)) {
            throw "Bestiary body hash mismatch: $to"
        }
        $verified++
    }
    if (@(Get-ChildItem -LiteralPath $dir -Filter 'part_*.brcm' -File).Count -ne $counts[$id]) {
        throw "Unexpected installed body part: $dir"
    }
}
foreach ($id in $named.Keys) {
    [void][IO.Directory]::CreateDirectory((Join-Path $target $id))
    foreach ($name in $named[$id]) {
        $from = Join-Path $source "$id/$name"
        $to = Join-Path $target "$id/$name"
        Copy-Item -LiteralPath $from -Destination $to -Force
        if ((Get-BodySha256 $from) -ne (Get-BodySha256 $to)) { throw "Bestiary body hash mismatch: $to" }
        $verified++
    }
}
Write-Output "Verified $verified bestiary body parts ($($counts.Count) models)."
