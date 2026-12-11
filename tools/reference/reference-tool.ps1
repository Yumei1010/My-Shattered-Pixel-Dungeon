#Requires -Version 7.0
<#
.SYNOPSIS
    R-001 upstream reference fixture generator / verifier.

.DESCRIPTION
    Copies the verbatim, blob-verified upstream Shattered Pixel Dungeon sources into a fresh
    workspace-local build directory, compiles them with the configured JDK, runs the reference
    runner, and either (generate) writes fixtures under tests/fixtures/shattered/<version>/ or
    (verify) byte-compares freshly generated output against the committed fixtures.

    The upstream repository is never modified; only the reference runner/diagnostic adapters and
    the fixture output are written. Build artefacts, logs and machine metadata stay under artifacts/.

.PARAMETER Action
    generate  - run the upstream code and (re)write the fixture files plus manifest.sha256.
    verify    - run the upstream code in a throwaway directory and refuse any difference.
    hash      - print the recorded fixture hashes without compiling or running anything.

.PARAMETER SourceRoot
    Read-only upstream checkout. Must be at -ExpectedCommit.

.PARAMETER JdkPath
    JDK 21+ installation used for javac/java.

.PARAMETER Group
    all, rng, path or fov. Each group runs in its own JVM so upstream static state cannot leak.

.PARAMETER ExpectedCommit
    Optional explicit statement of the fixed R-001 baseline commit. The value is not a re-pin
    switch: anything other than the hard-coded baseline is rejected before any source is read.

.EXAMPLE
    pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify
#>
[CmdletBinding()]
param(
    [ValidateSet('generate', 'verify', 'hash')]
    [string]$Action = 'verify',

    [string]$SourceRoot = 'E:/project/GitHub/shattered-pixel-dungeon',

    [string]$JdkPath = 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot',

    [ValidateSet('all', 'rng', 'path', 'fov')]
    [string]$Group = 'all',

    [string]$ExpectedCommit = '',

    [string]$FixtureRoot = '',

    [string]$BuildRoot = '',

    [string]$LogRoot = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

# REF-01 / R1-01: the reference source commit is a property of this task, not a run parameter.
# Every action validates HEAD and the imported blobs against this constant. A caller-supplied
# -ExpectedCommit is accepted only when it states exactly this value, so the reference data can
# never be regenerated from a different upstream commit.
$baselineCommit = '0fbf411d7e785c4cd99e2459d5361e2c534d65f6'

$manifestName = 'manifest.sha256'
$runnerMainClass = 'com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner'
$referenceJavaRoot = Join-Path $PSScriptRoot 'java'
if (-not $FixtureRoot) { $FixtureRoot = Join-Path $repoRoot 'tests/fixtures/shattered/4.0.3' }
if (-not $BuildRoot) { $BuildRoot = Join-Path $repoRoot 'artifacts/reference-build' }
if (-not $LogRoot) { $LogRoot = Join-Path $repoRoot 'artifacts/reference-logs' }

# Verbatim upstream sources used by the reference runner. Blobs are pinned to the fixed
# baseline commit and cross-checked against docs/research/source-inventory.json before anything
# is compiled.
$upstreamSources = @(
    [pscustomobject]@{
        Path  = 'SPD-classes/src/main/java/com/watabou/utils/Random.java'
        Blob  = '38c1fe541f00b77376cf5492a84972a80b11338a'
    },
    [pscustomobject]@{
        Path  = 'SPD-classes/src/main/java/com/watabou/utils/PathFinder.java'
        Blob  = '20a2045ad2f93206da709e2e72f08e902783440c'
    },
    [pscustomobject]@{
        Path  = 'SPD-classes/src/main/java/com/watabou/utils/BArray.java'
        Blob  = '3ca2d4b70d7da354176884e305218836f871c268'
    },
    [pscustomobject]@{
        Path  = 'core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java'
        Blob  = 'ad82a88169f8e3da337cf505ab737e51baa6bad5'
    }
)

$allGroups = @('rng', 'path', 'fov')
$groups = if ($Group -eq 'all') { $allGroups } else { @($Group) }

function Write-Step([string]$Message) {
    Write-Host "[reference] $Message"
}

function Stop-Tool([string]$Message, [int]$Code = 2) {
    [Console]::Error.WriteLine("[reference] ERROR: $Message")
    exit $Code
}

function Get-Sha256Hex([string]$Path) {
    $item = Get-Item -LiteralPath $Path -ErrorAction Stop
    if ($item.PSIsContainer) {
        Stop-Tool "expected a file but found a directory: $Path"
    }
    return (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-RelativePath([string]$BasePath, [string]$FullPath) {
    $base = [System.IO.Path]::GetFullPath($BasePath)
    $full = [System.IO.Path]::GetFullPath($FullPath)
    if (-not $base.EndsWith([System.IO.Path]::DirectorySeparatorChar)) {
        $base = $base + [System.IO.Path]::DirectorySeparatorChar
    }
    if (-not $full.StartsWith($base, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Tool "path '$full' is not inside '$base'"
    }
    return $full.Substring($base.Length).Replace('\', '/')
}

function Write-Utf8Lf([string]$Path, [string]$Content) {
    $normalized = $Content.Replace("`r`n", "`n").Replace("`r", "`n")
    if (-not $normalized.EndsWith("`n")) { $normalized = $normalized + "`n" }
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $normalized, $encoding)
}

function Invoke-Native([string]$FilePath, [string[]]$Arguments, [string]$LogPath) {
    $output = & $FilePath @Arguments 2>&1
    $exit = $LASTEXITCODE
    if ($LogPath) {
        $text = if ($null -eq $output) { '' } else { ($output | ForEach-Object { "$_" }) -join "`n" }
        Write-Utf8Lf $LogPath $text
    }
    return [pscustomobject]@{ ExitCode = $exit; Output = $output }
}

function Invoke-Git([string[]]$GitArguments) {
    $output = & git -C $SourceRoot @GitArguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        Stop-Tool "git $($GitArguments -join ' ') failed: $($output -join ' ')"
    }
    return (($output | ForEach-Object { "$_" }) -join "`n").Trim()
}

function Assert-Preflight {
    if (-not (Test-Path -LiteralPath $SourceRoot)) {
        Stop-Tool "source root not found: $SourceRoot"
    }    $jdkJava = Join-Path $JdkPath 'bin/java.exe'
    $jdkJavac = Join-Path $JdkPath 'bin/javac.exe'
    if (-not (Test-Path -LiteralPath $jdkJava)) { Stop-Tool "java not found under JdkPath: $jdkJava" }
    if (-not (Test-Path -LiteralPath $jdkJavac)) { Stop-Tool "javac not found under JdkPath: $jdkJavac" }

    $head = Invoke-Git @('rev-parse', 'HEAD')
    if ($head -ne $ExpectedCommit) {
        Stop-Tool "source root HEAD is '$head' but the fixed R-001 reference baseline is '$ExpectedCommit' (REF-01: refusing to generate reference data from a moving checkout)"
    }
    Write-Step "source root commit verified: $head (fixed R-001 baseline)"

    $inventoryPath = Join-Path $repoRoot 'docs/research/source-inventory.json'
    if (-not (Test-Path -LiteralPath $inventoryPath)) { Stop-Tool 'missing docs/research/source-inventory.json' }
    $inventory = Get-Content -LiteralPath $inventoryPath -Raw | ConvertFrom-Json

    foreach ($source in $upstreamSources) {
        $commitBlob = Invoke-Git @('rev-parse', "$($ExpectedCommit):$($source.Path)")
        if ($commitBlob -ne $source.Blob) {
            Stop-Tool "REF-01: $($source.Path) at $ExpectedCommit is blob $commitBlob but the tool pins $($source.Blob)"
        }
        $treeType = Invoke-Git @('cat-file', '-t', "$($ExpectedCommit):$($source.Path)")
        if ($treeType -ne 'blob') {
            Stop-Tool "REF-01: $($source.Path) at $ExpectedCommit is a $treeType, not a blob"
        }
        $inventoryEntry = $inventory.files | Where-Object { $_.path -eq $source.Path }
        if (-not $inventoryEntry) {
            Stop-Tool "REF-01: $($source.Path) is not listed in docs/research/source-inventory.json"
        }
        if ($inventoryEntry.gitBlob -ne $source.Blob) {
            Stop-Tool "REF-01: docs/research/source-inventory.json records blob $($inventoryEntry.gitBlob) for $($source.Path) but the pinned blob is $($source.Blob)"
        }
        Write-Step "source blob verified at $ExpectedCommit : $($source.Path) = $($source.Blob)"
    }
}

function New-BuildWorkspace {
    $stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
    $suffix = Get-Random -Minimum 100000 -Maximum 999999
    $name = "$stamp-$suffix"
    $buildDir = Join-Path $BuildRoot $name
    $workspace = [pscustomobject]@{
        Name    = $name
        Root    = $buildDir
        Src     = Join-Path $buildDir 'src'
        Classes = Join-Path $buildDir 'classes'
        Out     = Join-Path $buildDir 'out'
        Log     = Join-Path $LogRoot $name
    }
    foreach ($dir in @($workspace.Src, $workspace.Classes, $workspace.Out, $workspace.Log)) {
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
    }
    return $workspace
}

# Exports a Git object byte-for-byte through the object database instead of reading the
# working tree, so checkout line-ending conversion or local edits cannot change fixture bytes.
function Export-GitBlob([string]$ObjectSpec, [string]$Destination) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Destination) | Out-Null
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $arguments = @('-C', $SourceRoot, 'cat-file', 'blob', $ObjectSpec)
    foreach ($argument in $arguments) { $psi.ArgumentList.Add($argument) }

    $process = [System.Diagnostics.Process]::Start($psi)
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $stream = [System.IO.File]::Create($Destination)
    try {
        $process.StandardOutput.BaseStream.CopyTo($stream)
    } finally {
        $stream.Dispose()
    }
    $process.WaitForExit()
    $stderr = $stderrTask.Result
    if ($process.ExitCode -ne 0) {
        Stop-Tool "git cat-file blob $ObjectSpec failed with exit code $($process.ExitCode): $stderr"
    }
}

function Copy-VerbatimSources($Workspace) {
    foreach ($source in $upstreamSources) {
        $to = Join-Path $Workspace.Src $source.Path
        Export-GitBlob "$($ExpectedCommit):$($source.Path)" $to
        $exportedBlob = Invoke-Git @('hash-object', '--no-filters', '--', $to)
        if ($exportedBlob -ne $source.Blob) {
            Stop-Tool "REF-01: the exported copy of $($source.Path) is blob $exportedBlob, expected $($source.Blob)"
        }
    }
    Write-Step "exported and byte-verified $($upstreamSources.Count) verbatim upstream source blobs"
}

function Copy-RunnerSources($Workspace) {
    $runnerDest = Join-Path $Workspace.Src 'com/myshatteredpixeldungeon/reference'
    New-Item -ItemType Directory -Force -Path $runnerDest | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $referenceJavaRoot 'runner') -File -Filter '*.java' |
        ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $runnerDest -Force }

    $stubRoot = Join-Path $referenceJavaRoot 'stubs'
    Get-ChildItem -LiteralPath $stubRoot -Recurse -File -Filter '*.java' | ForEach-Object {
        $relative = Get-RelativePath $stubRoot $_.FullName
        $dest = Join-Path $Workspace.Src $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dest) | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $dest -Force
    }
    Write-Step 'copied reference runner and diagnostic adapters'
}

function Invoke-BuildAndRun($Workspace) {
    $javac = Join-Path $JdkPath 'bin/javac.exe'
    $java = Join-Path $JdkPath 'bin/java.exe'

    $javaFiles = Get-ChildItem -LiteralPath $Workspace.Src -Recurse -File -Filter '*.java' |
        ForEach-Object { $_.FullName }
    $compile = Invoke-Native $javac (@('-encoding', 'UTF-8', '-d', $Workspace.Classes) + $javaFiles) (Join-Path $Workspace.Log 'javac.log')
    if ($compile.ExitCode -ne 0) {
        Stop-Tool "javac failed with exit code $($compile.ExitCode); see $(Join-Path $Workspace.Log 'javac.log')"
    }
    Write-Step "javac OK ($($javaFiles.Count) source files)"

    foreach ($currentGroup in $groups) {
        $groupOut = Join-Path $Workspace.Out $currentGroup
        $runLog = Join-Path $Workspace.Log "java-$currentGroup.log"
        $run = Invoke-Native $java @(
            '-Dfile.encoding=UTF-8',
            '-cp', $Workspace.Classes,
            $runnerMainClass,
            '--group', $currentGroup,
            '--output-dir', $Workspace.Out
        ) $runLog
        if ($run.ExitCode -ne 0) {
            Stop-Tool "reference runner failed for group '$currentGroup' with exit code $($run.ExitCode); see $runLog"
        }
        foreach ($name in @('cases.json', 'raw.txt')) {
            if (-not (Test-Path -LiteralPath (Join-Path $groupOut $name))) {
                Stop-Tool "reference runner produced no $name for group '$currentGroup'"
            }
        }
        Write-Step "reference runner OK for group '$currentGroup'"
    }
}

function Read-GeneratedGroup([string]$GroupName, [string]$CasesFile) {
    $doc = Get-Content -LiteralPath $CasesFile -Raw | ConvertFrom-Json
    if ($doc.group -ne $GroupName) {
        Stop-Tool "generated document for '$GroupName' declares group '$($doc.group)'"
    }
    if (-not $doc.cases -or $doc.cases.Count -eq 0) { Stop-Tool "generated document for '$GroupName' has no cases" }
    if ($doc.caseCount -ne $doc.cases.Count) {
        Stop-Tool "generated document for '$GroupName' declares caseCount $($doc.caseCount) but has $($doc.cases.Count) cases"
    }
    foreach ($case in $doc.cases) {
        if ($case.sourceKind -notin @('jvm-executed', 'source-derived', 'project-contract')) {
            Stop-Tool "case $($case.caseId) has unsupported sourceKind '$($case.sourceKind)'"
        }
        if (-not $case.caseId -or -not $case.expected -or -not $case.input -or -not $case.comparisonRule) {
            Stop-Tool "case $($case.caseId) is missing one of caseId/input/expected/comparisonRule"
        }
    }
    return $doc
}

function Copy-GeneratedToFixtures($Workspace) {
    foreach ($currentGroup in $groups) {
        $sourceDir = Join-Path $Workspace.Out $currentGroup
        $doc = Read-GeneratedGroup $currentGroup (Join-Path $sourceDir 'cases.json')
        $targetDir = Join-Path $FixtureRoot $currentGroup
        New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
        foreach ($name in @('cases.json', 'raw.txt')) {
            Copy-Item -LiteralPath (Join-Path $sourceDir $name) -Destination (Join-Path $targetDir $name) -Force
        }
        Write-Step "wrote fixtures for group '$currentGroup' ($($doc.cases.Count) cases)"
    }
}

function Get-FixtureFiles {
    if (-not (Test-Path -LiteralPath $FixtureRoot)) { Stop-Tool "fixture root not found: $FixtureRoot" }
    $list = New-Object System.Collections.Generic.List[object]
    Get-ChildItem -LiteralPath $FixtureRoot -Recurse -File |
        Where-Object { $_.Name -ne $manifestName } |
        ForEach-Object {
            $list.Add([pscustomobject]@{
                    Relative = Get-RelativePath $FixtureRoot $_.FullName
                    Full     = $_.FullName
                })
        }
    $comparison = [System.Comparison[object]] { param($a, $b) [string]::CompareOrdinal($a.Relative, $b.Relative) }
    $list.Sort($comparison)
    return $list
}

function Write-FixtureManifest {
    $files = Get-FixtureFiles
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $lines.Add("$((Get-Sha256Hex $file.Full))  $($file.Relative)")
    }
    $manifestPath = Join-Path $FixtureRoot $manifestName
    Write-Utf8Lf $manifestPath ($lines -join "`n")
    Write-Step "wrote $manifestName with $($files.Count) entries"
    return $manifestPath
}

function Get-FirstDifference([string]$GeneratedPath, [string]$FixturePath) {
    $generated = [System.IO.File]::ReadAllLines($GeneratedPath)
    $fixture = [System.IO.File]::ReadAllLines($FixturePath)
    $max = [Math]::Max($generated.Length, $fixture.Length)
    for ($i = 0; $i -lt $max; $i++) {
        $a = if ($i -lt $generated.Length) { $generated[$i] } else { '<end of file>' }
        $b = if ($i -lt $fixture.Length) { $fixture[$i] } else { '<end of file>' }
        if ($a -cne $b) {
            $trimA = if ($a.Length -gt 160) { $a.Substring(0, 160) + '...' } else { $a }
            $trimB = if ($b.Length -gt 160) { $b.Substring(0, 160) + '...' } else { $b }
            return "first difference at line $($i + 1); generated: $trimA | fixture: $trimB"
        }
    }
    return 'no textual difference found (line ending or encoding difference)'
}

function Add-ManifestProblems($Problems) {
    $manifestPath = Join-Path $FixtureRoot $manifestName
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        $Problems.Add("fixture manifest is missing: $manifestPath")
        return
    }
    $listed = @{}
    foreach ($line in [System.IO.File]::ReadAllLines($manifestPath)) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        if ($line -notmatch '^([0-9a-f]{64})  (.+)$') {
            $Problems.Add("manifest line is not '<sha256>  <relative path>': $line")
            continue
        }
        $expectedHash = $Matches[1]
        $relative = $Matches[2]
        $listed[$relative] = $expectedHash
        $full = Join-Path $FixtureRoot $relative
        if (-not (Test-Path -LiteralPath $full)) {
            $Problems.Add("manifest lists a missing file: $relative")
            continue
        }
        $actual = Get-Sha256Hex $full
        if ($actual -ne $expectedHash) {
            $Problems.Add("fixture file does not match manifest: $relative (manifest $expectedHash, actual $actual)")
        }
    }
    foreach ($file in Get-FixtureFiles) {
        if (-not $listed.ContainsKey($file.Relative)) {
            $Problems.Add("fixture file is not listed in the manifest: $($file.Relative)")
        }
    }
}

function Add-GeneratedProblems($Workspace, $Problems) {
    foreach ($currentGroup in $groups) {
        foreach ($name in @('cases.json', 'raw.txt')) {
            $generatedPath = Join-Path (Join-Path $Workspace.Out $currentGroup) $name
            $fixturePath = Join-Path (Join-Path $FixtureRoot $currentGroup) $name
            $relative = "$currentGroup/$name"
            if (-not (Test-Path -LiteralPath $fixturePath)) {
                $Problems.Add("missing fixture file: $relative")
                continue
            }
            $generatedHash = Get-Sha256Hex $generatedPath
            $fixtureHash = Get-Sha256Hex $fixturePath
            if ($generatedHash -ne $fixtureHash) {
                $Problems.Add("content mismatch for ${relative}: regenerated $generatedHash, fixture $fixtureHash; $(Get-FirstDifference $generatedPath $fixturePath)")
            }
        }
    }
}

function Write-EnvironmentLog($Workspace, [string]$ActionName) {
    $java = Join-Path $JdkPath 'bin/java.exe'
    $javac = Join-Path $JdkPath 'bin/javac.exe'
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("action=$ActionName")
    $lines.Add("group=$Group")
    $lines.Add("timestampUtc=$((Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ'))")
    $lines.Add("repoRoot=$repoRoot")
    $lines.Add("baselineCommit=$baselineCommit")
    $lines.Add("sourceRoot=$SourceRoot")
    $lines.Add("expectedCommit=$ExpectedCommit")
    $lines.Add("jdkPath=$JdkPath")
    $lines.Add("buildDir=$($Workspace.Root)")
    $lines.Add("fixtureRoot=$FixtureRoot")
    $lines.Add("powershell=$($PSVersionTable.PSVersion)")
    $lines.Add("os=$([System.Environment]::OSVersion.VersionString)")
    foreach ($line in (& $java '-version' 2>&1)) { $lines.Add("java=$line") }
    foreach ($line in (& $javac '-version' 2>&1)) { $lines.Add("javac=$line") }
    $logPath = Join-Path $Workspace.Log 'environment.txt'
    Write-Utf8Lf $logPath ($lines -join "`n")
    return $logPath
}

# ---------------------------------------------------------------------------- dispatch

if ($ExpectedCommit -and $ExpectedCommit -ne $baselineCommit) {
    Stop-Tool "R1-01: the R-001 reference baseline is fixed at $baselineCommit and cannot be re-pinned; rejected -ExpectedCommit '$ExpectedCommit' before reading any source"
}
$ExpectedCommit = $baselineCommit

if ($Action -eq 'hash') {
    $files = Get-FixtureFiles
    $lines = foreach ($file in $files) { "$((Get-Sha256Hex $file.Full))  $($file.Relative)" }
    $text = ($lines -join "`n")
    Write-Output $text
    $manifestPath = Join-Path $FixtureRoot $manifestName
    if (Test-Path -LiteralPath $manifestPath) {
        $recorded = ([System.IO.File]::ReadAllText($manifestPath)).Replace("`r`n", "`n").TrimEnd("`n")
        if ($recorded -cne $text) {
            [Console]::Error.WriteLine('[reference] ERROR: recomputed fixture hashes differ from manifest.sha256')
            exit 1
        }
        Write-Output "manifest-ok $((Get-Sha256Hex $manifestPath))"
    }
    exit 0
}

Assert-Preflight
$workspace = New-BuildWorkspace
Write-Step "build workspace: $($workspace.Root)"
$environmentLog = Write-EnvironmentLog $workspace $Action
Copy-VerbatimSources $workspace
Copy-RunnerSources $workspace
Invoke-BuildAndRun $workspace

if ($Action -eq 'generate') {
    Copy-GeneratedToFixtures $workspace
    $manifestPath = Write-FixtureManifest
    Write-Output "GENERATE OK action=generate group=$Group commit=$baselineCommit manifest=$((Get-Sha256Hex $manifestPath))"
    Write-Output "manifest path: $manifestPath"
    Write-Output "environment log: $environmentLog"
    exit 0
}

$problems = New-Object System.Collections.Generic.List[string]
Add-GeneratedProblems $workspace $problems
Add-ManifestProblems $problems
if ($problems.Count -gt 0) {
    foreach ($problem in $problems) {
        [Console]::Error.WriteLine("[reference] MISMATCH: $problem")
    }
    [Console]::Error.WriteLine("[reference] verify failed with $($problems.Count) problem(s); fixture files were not modified")
    exit 1
}

$manifest = Join-Path $FixtureRoot $manifestName
Write-Output "VERIFY OK action=verify group=$Group commit=$baselineCommit manifest=$((Get-Sha256Hex $manifest))"
exit 0
