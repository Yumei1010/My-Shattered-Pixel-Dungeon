[CmdletBinding()]
param(
    [string]$Only = '',
    [switch]$All,
    [switch]$SkipBuild,
    [string]$Godot='C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
)
# Run serially. Each smoke copies the fixture to a per-family disposable slot.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$stamp=Get-Date -Format yyyyMMdd-HHmmss-fff
$out=(New-Item -ItemType Directory -Force -Path "$root/artifacts/p5/P5-03/p3-$stamp").FullName
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
Push-Location $root
try {
    $env:TEMP=$env:TMP=(New-Item -ItemType Directory -Path "$out/tmp").FullName
    $lab='tests/sewer_lab/bin/Debug/net10.0/SewerLab.dll'
    if (!$SkipBuild) {
        dotnet build tests/sewer_lab --no-restore > "$out/build.log" 2>&1
        if ($LASTEXITCODE -ne 0) { throw "Build failed, see $out/build.log" }
    }
    if (!(Test-Path -LiteralPath $lab) -or !(Test-Path -LiteralPath $Godot)) { throw "Missing SewerLab or Godot" }
    $plans=[ordered]@{
        scroll='scroll_upgrade scroll_of_enchantment scroll_of_metamorphosis scroll_of_sirens_song'
        staff='wand_frost wand_fireblast wand_of_regrowth wand_disintegration'
        wand='wand_of_warding wand_of_regrowth wand_of_living_earth'
        seed='seed_starflower'
        potion='potion_of_mastery potion_of_divine_inspiration potion_of_dragons_breath'
        runestone='stone_of_augmentation stone_of_enchantment stone_of_detect_magic stone_of_flock stone_of_intuition'
        utility='stylus ankh torch bomb arcane_bomb honeypot'
        artifact='chalice_of_blood horn_of_plenty timekeepers_hourglass holy_tome dried_rose talisman_of_foresight'
        trinket='shard_of_oblivion resin resin_discard'
        quest='tengus_mask kings_crown seal_shard guidebook amulet'
    }
    Write-Host "Output $out"
    $results=foreach ($family in $plans.Keys) {
        $keys=$plans[$family].Split(' ')
        foreach ($key in $keys) {
            $name="$family-$key"
            if ($Only) { if ($name -notmatch $Only) {continue} }
            elseif (!$All -and $key -ne $keys[0]) { continue }
            $plan=@{ seed=301004; depth=1; id=$key; action='none' }
            $options=@()
            $script=$family+'_actions_smoke'
            switch ($family) {
                {$_ -in 'seed','scroll','runestone','potion','utility'} {
                    $plan.terrain='Empty'
                    if ($family -ne 'utility') { $plan.quantity=3 }
                }
                staff { $plan.holder='mage'; $plan.level=2; $plan.identified=$true }
                wand {
                    $script='wand_summons_smoke'
                    $plan.terrain='Empty'
                    $plan.identified=$true
                    if ($key -ne 'wand_of_living_earth') { $plan.level=5; $plan.action='zap' }
                }
                artifact { if ($key -eq 'talisman_of_foresight') { $plan.charges=100 } }
                trinket {
                    if ($key -like 'resin*') { $plan.id='shard_of_oblivion'; $options+='--resin' }
                    if ($key -eq 'resin_discard') { $options+='--discard' }
                }
                quest {
                    if ($key -in 'guidebook','amulet') { $plan.action='move'; $plan.placement='ground' }
                    if ($key -eq 'guidebook') { $options+='--journal' }
                }
            }
            $base=Join-Path $out $name
            $plan | ConvertTo-Json | Set-Content -Encoding ascii "$base.json"
            $log="$base.log"
            $code=-1
            try {
                dotnet $lab "$base.json" > "$base.lab.log" 2>&1
                if ($LASTEXITCODE -ne 0) { throw "Lab failed, see $base.lab.log" }
                $dir=Get-Content "$base.lab.log" -Tail 1
                $slot="$base-save.json"
                Copy-Item -LiteralPath (Join-Path $dir 'sewer.json') -Destination $slot
                & $Godot --headless --path . --quit-after 2500 --script "res://tests/godot/$script.gd" -- $slot @options > $log 2>&1
                $code=$LASTEXITCODE
                $pass=Select-String -Path $log -Pattern 'SMOKE PASS' | Select-Object -First 1
                $problem=Select-String -Path $log -Pattern '^(SCRIPT )?ERROR:|Unhandled [Ee]xception' | Select-Object -First 1
                if ($problem) { throw $problem.Line }
                if ($code -ne 0 -or !$pass) { throw "Exit $code or missing success marker" }
                $ok=$true; $detail=$pass.Line
            } catch {
                $ok=$false; $detail=$_.Exception.Message
            }
            Write-Host "$name exit=$code $detail"
            [pscustomobject]@{case=$name;script=$script;exit=$code;pass=$ok;detail=$detail}
        }
    }
    if (!$results) { throw "No matching test" }
    $results | Export-Csv "$out/results.csv" -NoTypeInformation -Encoding utf8
    $failures=@($results | Where-Object { !$_.pass }).Count
    Write-Host "$failures failures in $(@($results).Count) tests. See $out/results.csv"
    if ($failures) { exit 1 }
} finally {
    Pop-Location
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
}
