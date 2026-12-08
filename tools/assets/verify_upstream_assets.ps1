[CmdletBinding()]
param([string]$SourceRoot)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$assetRoot = Join-Path $repositoryRoot 'assets/upstream/shattered_pixel_dungeon'
$manifest = Get-Content -LiteralPath (Join-Path $assetRoot 'manifest.json') -Raw | ConvertFrom-Json

if ($manifest.schema_version -ne 1) { throw 'Unsupported asset manifest schema.' }
if ($manifest.source_commit -ne '0fbf411d7e785c4cd99e2459d5361e2c534d65f6') {
    throw 'Unexpected source baseline.'
}

$entries = @($manifest.files)
$assets = @($entries | Where-Object role -ne 'license')
if ($assets.Count -ne $manifest.asset_files -or $assets.Count -ne 589 -or $entries.Count -ne 590) {
    throw 'Asset manifest entry count mismatch.'
}

$prefix = [IO.Path]::GetFullPath($assetRoot) + [IO.Path]::DirectorySeparatorChar
$paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$sourcePaths = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($entry in $entries) {
    $expectedRole = 'platform_reference'
    $expectedPath = 'platform/' + $entry.source_path
    if ($entry.source_path -eq 'LICENSE.txt') {
        $expectedRole = 'license'
        $expectedPath = 'LICENSE.txt'
    } elseif ($entry.source_path.StartsWith('core/src/main/assets/', [StringComparison]::Ordinal)) {
        $expectedRole = 'runtime'
        $expectedPath = $entry.source_path.Substring('core/src/main/assets/'.Length)
    }
    if ($entry.path -cne $expectedPath -or $entry.role -cne $expectedRole) {
        throw "Asset source mapping mismatch: $($entry.path)"
    }
    if (-not $paths.Add($entry.path) -or -not $sourcePaths.Add($entry.source_path)) {
        throw "Duplicate asset mapping: $($entry.path)"
    }
    $path = [IO.Path]::GetFullPath((Join-Path $assetRoot $entry.path))
    if (-not $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Asset path is outside the source bank: $($entry.path)"
    }
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing asset: $($entry.path)" }
    if ((Get-Item -LiteralPath $path).Length -ne $entry.bytes) { throw "Asset size mismatch: $($entry.path)" }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.sha256) {
        throw "Asset SHA256 mismatch: $($entry.path)"
    }
}

foreach ($role in @('runtime', 'platform_reference', 'license')) {
    $group = @($entries | Where-Object role -eq $role)
    if ($group.Count -ne $manifest.summary.$role.files -or
        ($group | Measure-Object bytes -Sum).Sum -ne $manifest.summary.$role.bytes) {
        throw "Asset summary mismatch: $role"
    }
}
if (-not (Test-Path -LiteralPath (Join-Path $assetRoot 'platform/.gdignore'))) {
    throw 'Platform reference import exclusion is missing.'
}

$ownedFiles = @('README.md', 'NOTICE.md', 'manifest.json', 'platform/.gdignore')
foreach ($file in Get-ChildItem -LiteralPath $assetRoot -Recurse -File -Force) {
    $relative = [IO.Path]::GetRelativePath($assetRoot, $file.FullName).Replace('\', '/')
    if (-not $paths.Contains($relative) -and $relative -notin $ownedFiles) {
        if (-not $relative.EndsWith('.import', [StringComparison]::Ordinal) -or
            -not $paths.Contains($relative.Substring(0, $relative.Length - '.import'.Length))) {
            throw "Unrecorded asset file: $relative"
        }
    }
}

if ($SourceRoot) {
    $resolvedSource = (Resolve-Path -LiteralPath $SourceRoot).Path
    $tree = @(git -C $resolvedSource ls-tree -r $manifest.source_commit)
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the fixed source commit.' }
    $blobs = @{}
    $expectedSources = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($line in $tree) {
        if ($line -match '^100644 blob ([0-9a-f]{40})\t(.+)$') {
            $sourcePath = $Matches[2]
            $blobs[$sourcePath] = $Matches[1]
            if ($sourcePath -like 'core/src/main/assets/*' -or
                $sourcePath -like 'desktop/src/main/assets/*' -or
                $sourcePath -like 'ios/assets/*' -or
                $sourcePath -like 'metadata/en-US/images/*' -or
                $sourcePath -match '^android/src/(main|debug)/res/mipmap[^/]+/' -or
                $sourcePath -eq 'LICENSE.txt') {
                [void]$expectedSources.Add($sourcePath)
            }
        }
    }
    if (-not $expectedSources.SetEquals($sourcePaths)) { throw 'Source asset coverage mismatch.' }
    foreach ($entry in $entries) {
        if ($blobs[$entry.source_path] -ne $entry.git_blob) {
            throw "Source Git blob mismatch: $($entry.source_path)"
        }
    }
}

[pscustomobject]@{
    Result = 'PASS'
    AssetFiles = $assets.Count
    AssetBytes = ($assets | Measure-Object bytes -Sum).Sum
    RuntimeFiles = $manifest.summary.runtime.files
    PlatformReferenceFiles = $manifest.summary.platform_reference.files
    LicenseFiles = $manifest.summary.license.files
    SourceCommit = $manifest.source_commit
    SourceCoverageChecked = [bool]$SourceRoot
}
