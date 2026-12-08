[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$assetRoot = Join-Path $repositoryRoot 'assets/upstream/shattered_pixel_dungeon'
$manifestPath = Join-Path $assetRoot 'manifest.json'
$catalogPath = Join-Path $repositoryRoot 'resource/catalog/upstream_slice.json'
$expectedCommit = '0fbf411d7e785c4cd99e2459d5361e2c534d65f6'

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.schema_version -ne 1 -or $manifest.source_commit -cne $expectedCommit) {
    throw 'Upstream asset manifest baseline mismatch.'
}

$manifestBySourcePath = @{}
foreach ($item in $manifest.files) {
    $manifestBySourcePath[$item.source_path] = $item
}

$catalogRaw = Get-Content -LiteralPath $catalogPath -Raw
# 禁止包含 Windows 盘符路径、UNC 路径或常见类 Unix 绝对路径（放行 res://）。
if ($catalogRaw -match '(?<![A-Za-z0-9_])[A-Za-z]:[/\\]' -or
    $catalogRaw -match '\\\\[A-Za-z0-9_.-]+' -or
    $catalogRaw -match '"/(?:Users|home|tmp|var|opt|etc)/') {
    throw 'Catalog JSON must not contain local absolute paths.'
}

$catalog = $catalogRaw | ConvertFrom-Json
if ($catalog.schema_version -ne 1) {
    throw "Unexpected catalog schema_version: $($catalog.schema_version)"
}
if ($catalog.source_commit -cne $expectedCommit) {
    throw "Unexpected catalog source_commit: $($catalog.source_commit)"
}

$entries = @($catalog.entries)
if ($entries.Count -ne 21) {
    throw "Expected 21 catalog entries, got $($entries.Count)."
}

$expectedEntries = [ordered]@{
    'texture.hero.warrior'           = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png';          src = 'core/src/main/assets/sprites/warrior.png';          symbol = 'Assets.Sprites.WARRIOR';          w = 256; h = 128 }
    'texture.mob.rat'                = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sprites/rat.png';              src = 'core/src/main/assets/sprites/rat.png';              symbol = 'Assets.Sprites.RAT';              w = 256; h = 64 }
    'texture.environment.sewers'     = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/environment/tiles_sewers.png'; src = 'core/src/main/assets/environment/tiles_sewers.png'; symbol = 'Assets.Environment.TILES_SEWERS'; w = 256; h = 256 }
    'texture.environment.water0'     = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/environment/water0.png';       src = 'core/src/main/assets/environment/water0.png';       symbol = 'Assets.Environment.WATER_SEWERS'; w = 32;  h = 32 }
    'texture.items'                  = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sprites/items.png';            src = 'core/src/main/assets/sprites/items.png';            symbol = 'Assets.Sprites.ITEMS';            w = 256; h = 512 }
    'texture.ui.status_pane'         = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/interfaces/status_pane.png';   src = 'core/src/main/assets/interfaces/status_pane.png';   symbol = 'Assets.Interfaces.STATUS';        w = 128; h = 128 }
    'texture.ui.toolbar'             = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/interfaces/toolbar.png';       src = 'core/src/main/assets/interfaces/toolbar.png';       symbol = 'Assets.Interfaces.TOOLBAR';       w = 256; h = 32 }
    'texture.ui.chrome'              = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/interfaces/chrome.png';        src = 'core/src/main/assets/interfaces/chrome.png';        symbol = 'Assets.Interfaces.CHROME';        w = 128; h = 64 }
    'texture.ui.hero_icons'          = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/interfaces/hero_icons.png';    src = 'core/src/main/assets/interfaces/hero_icons.png';    symbol = 'Assets.Interfaces.HERO_ICONS';    w = 128; h = 256 }
    'texture.ui.buffs'               = @{ kind = 'texture';       status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/interfaces/buffs.png';         src = 'core/src/main/assets/interfaces/buffs.png';         symbol = 'Assets.Interfaces.BUFFS_SMALL';   w = 128; h = 64 }
    'audio.music.theme_1'            = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/music/theme_1.ogg';            src = 'core/src/main/assets/music/theme_1.ogg';            symbol = 'Assets.Music.THEME_1' }
    'audio.music.sewers_1'           = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/music/sewers_1.ogg';           src = 'core/src/main/assets/music/sewers_1.ogg';           symbol = 'Assets.Music.SEWERS_1' }
    'audio.sfx.click'                = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/click.mp3';             src = 'core/src/main/assets/sounds/click.mp3';             symbol = 'Assets.Sounds.CLICK' }
    'audio.sfx.step'                 = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/step.mp3';              src = 'core/src/main/assets/sounds/step.mp3';              symbol = 'Assets.Sounds.STEP' }
    'audio.sfx.hit'                  = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/hit.mp3';               src = 'core/src/main/assets/sounds/hit.mp3';               symbol = 'Assets.Sounds.HIT' }
    'audio.sfx.miss'                 = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/miss.mp3';              src = 'core/src/main/assets/sounds/miss.mp3';              symbol = 'Assets.Sounds.MISS' }
    'audio.sfx.item'                 = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/item.mp3';              src = 'core/src/main/assets/sounds/item.mp3';              symbol = 'Assets.Sounds.ITEM' }
    'audio.sfx.door_open'            = @{ kind = 'audio';         status = 'registered'; res = 'res://assets/upstream/shattered_pixel_dungeon/sounds/door_open.mp3';         src = 'core/src/main/assets/sounds/door_open.mp3';         symbol = 'Assets.Sounds.OPEN' }
    'animation.hero.warrior.tier_0'  = @{ kind = 'sprite_frames'; status = 'mapped';     res = 'res://resource/animation/actors/warrior_tier_0.tres';                         src = 'core/src/main/assets/sprites/warrior.png';          symbol = 'HeroSprite.updateArmor';          tex_id = 'texture.hero.warrior'; tex = 'res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png'; has_tier = $true;  tier = 0; fw = 12; fh = 15 }
    'animation.hero.warrior.tier_1'  = @{ kind = 'sprite_frames'; status = 'mapped';     res = 'res://resource/animation/actors/warrior_tier_1.tres';                         src = 'core/src/main/assets/sprites/warrior.png';          symbol = 'HeroSprite.updateArmor';          tex_id = 'texture.hero.warrior'; tex = 'res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png'; has_tier = $true;  tier = 1; fw = 12; fh = 15 }
    'animation.mob.rat'              = @{ kind = 'sprite_frames'; status = 'mapped';     res = 'res://resource/animation/actors/rat.tres';                                    src = 'core/src/main/assets/sprites/rat.png';              symbol = 'RatSprite';                       tex_id = 'texture.mob.rat';      tex = 'res://assets/upstream/shattered_pixel_dungeon/sprites/rat.png';     has_tier = $false;          fw = 16; fh = 15 }
}

function Get-PngDimensions {
    param([Parameter(Mandatory)][string]$FilePath)

    $bytes = [IO.File]::ReadAllBytes($FilePath)
    if ($bytes.Length -lt 24) { throw "Invalid PNG length: $FilePath" }
    $width = ([int]$bytes[16] -shl 24) -bor ([int]$bytes[17] -shl 16) -bor ([int]$bytes[18] -shl 8) -bor [int]$bytes[19]
    $height = ([int]$bytes[20] -shl 24) -bor ([int]$bytes[21] -shl 16) -bor ([int]$bytes[22] -shl 8) -bor [int]$bytes[23]
    return @{ width = $width; height = $height }
}

$seenIds = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($entry in $entries) {
    if (-not $seenIds.Add($entry.id)) {
        throw "Duplicate catalog entry id: $($entry.id)"
    }
    if (-not $expectedEntries.Contains($entry.id)) {
        throw "Unexpected catalog entry id: $($entry.id)"
    }

    $spec = $expectedEntries[$entry.id]
    if ($entry.kind -cne $spec.kind) { throw "Kind mismatch for $($entry.id): $($entry.kind)" }
    if ($entry.status -cne $spec.status) { throw "Status mismatch for $($entry.id): $($entry.status)" }
    if ($entry.resource_path -cne $spec.res) { throw "Resource path mismatch for $($entry.id): $($entry.resource_path)" }
    if ($entry.source_path -cne $spec.src) { throw "Source path mismatch for $($entry.id): $($entry.source_path)" }
    if ($entry.source_symbol -cne $spec.symbol) { throw "Source symbol mismatch for $($entry.id): $($entry.source_symbol)" }

    $manifestEntry = $manifestBySourcePath[$entry.source_path]
    if ($null -eq $manifestEntry) {
        throw "Source path not present in upstream manifest: $($entry.source_path)"
    }
    if ($entry.source_sha256 -cne $manifestEntry.sha256) {
        throw "SHA256 mismatch against upstream manifest for $($entry.id)."
    }

    if (-not $entry.resource_path.StartsWith('res://', [StringComparison]::Ordinal)) {
        throw "Resource path must use res:// prefix: $($entry.resource_path)"
    }
    $relFile = $entry.resource_path.Substring('res://'.Length)
    $diskPath = Join-Path $repositoryRoot $relFile
    if (-not (Test-Path -LiteralPath $diskPath -PathType Leaf)) {
        throw "Resource file does not exist on disk: $relFile"
    }

    if ($entry.kind -ceq 'texture') {
        $dims = Get-PngDimensions -FilePath $diskPath
        if ($dims.width -ne $spec.w -or $dims.height -ne $spec.h) {
            throw "PNG dimensions mismatch for $($entry.id): got $($dims.width)x$($dims.height), expected $($spec.w)x$($spec.h)."
        }
        if ($entry.pixel_size.width -ne $spec.w -or $entry.pixel_size.height -ne $spec.h) {
            throw "Catalog pixel_size mismatch for $($entry.id)."
        }
    }

    if ($entry.kind -ceq 'sprite_frames') {
        $tresHash = (Get-FileHash -LiteralPath $diskPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($entry.source_sha256 -ceq $tresHash) {
            throw "Derived SpriteFrames entry $($entry.id) must record source texture sha256, not derived .tres sha256."
        }
        if ($entry.source_texture_id -cne $spec.tex_id -or $entry.source_texture -cne $spec.tex) {
            throw "Source texture reference mismatch for $($entry.id)."
        }
        $hasTierProp = $null -ne $entry.PSObject.Properties['tier']
        if ($spec.has_tier) {
            if (-not $hasTierProp -or [int]$entry.tier -ne $spec.tier) {
                throw "Tier mismatch for $($entry.id)."
            }
        } elseif ($hasTierProp) {
            throw "Entry $($entry.id) must not define tier."
        }
        if ($entry.frame_size.width -ne $spec.fw -or $entry.frame_size.height -ne $spec.fh) {
            throw "Frame size mismatch for $($entry.id)."
        }
    }
}

if ($seenIds.Count -ne $expectedEntries.Count) {
    throw "Missing expected catalog entries: expected $($expectedEntries.Count), got $($seenIds.Count)."
}

# 禁止在 resource/ 目录内另存重绘/裁切图片或转码音频。
$resourceDir = Join-Path $repositoryRoot 'resource'
$forbiddenDerivedMedia = @(Get-ChildItem -LiteralPath $resourceDir -Recurse -File | Where-Object {
    $_.Extension -in @('.png', '.jpg', '.jpeg', '.webp', '.ogg', '.mp3', '.wav')
})
if ($forbiddenDerivedMedia.Count -gt 0) {
    throw "Derived media files are forbidden under resource/: $($forbiddenDerivedMedia.Name -join ', ')"
}

[pscustomobject]@{
    Result         = 'PASS'
    CatalogEntries = $entries.Count
    RawEntries     = @($entries | Where-Object { $_.status -ceq 'registered' }).Count
    MappedEntries  = @($entries | Where-Object { $_.status -ceq 'mapped' }).Count
    SourceCommit   = $catalog.source_commit
}
