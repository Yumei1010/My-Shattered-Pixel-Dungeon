[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$assetRoot = Join-Path $repositoryRoot 'assets/upstream/shattered_pixel_dungeon'
$manifestPath = Join-Path $assetRoot 'manifest.json'
$expectedCommit = '0fbf411d7e785c4cd99e2459d5361e2c534d65f6'

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.schema_version -ne 1) {
    throw "Unsupported upstream asset manifest schema version: $($manifest.schema_version)"
}
if ($manifest.source_commit -cne $expectedCommit) {
    throw "Unexpected upstream source commit: $($manifest.source_commit)"
}

$manifestByPath = @{}
foreach ($entry in $manifest.files) {
    $manifestByPath[$entry.path] = $entry
}

function Get-PngDimensions {
    param([Parameter(Mandatory)][string]$FilePath)

    $bytes = [IO.File]::ReadAllBytes($FilePath)
    if ($bytes.Length -lt 24) {
        throw "PNG file is too short to contain an IHDR chunk: $FilePath"
    }
    $pngSignature = [byte[]](0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)
    for ($i = 0; $i -lt 8; $i++) {
        if ($bytes[$i] -ne $pngSignature[$i]) {
            throw "Invalid PNG signature: $FilePath"
        }
    }
    $width = ([int]$bytes[16] -shl 24) -bor ([int]$bytes[17] -shl 16) -bor ([int]$bytes[18] -shl 8) -bor [int]$bytes[19]
    $height = ([int]$bytes[20] -shl 24) -bor ([int]$bytes[21] -shl 16) -bor ([int]$bytes[22] -shl 8) -bor [int]$bytes[23]
    return [ordered]@{
        width  = $width
        height = $height
    }
}

function ConvertTo-CanonicalJson {
    param(
        [Parameter(Mandatory)]$Value,
        [int]$Indent = 0
    )

    $pad = ' ' * ($Indent * 2)
    $childPad = ' ' * (($Indent + 1) * 2)

    if ($null -eq $Value) {
        return 'null'
    }
    if ($Value -is [bool]) {
        if ($Value) { return 'true' } else { return 'false' }
    }
    if ($Value -is [int] -or $Value -is [long] -or $Value -is [double] -or $Value -is [decimal]) {
        return [Convert]::ToString($Value, [Globalization.CultureInfo]::InvariantCulture)
    }
    if ($Value -is [string]) {
        $escaped = $Value.Replace('\', '\\').Replace('"', '\"').Replace("`r", '\r').Replace("`n", '\n').Replace("`t", '\t')
        return '"' + $escaped + '"'
    }
    if ($Value -is [Collections.IDictionary]) {
        if ($Value.Count -eq 0) {
            return '{}'
        }
        $lines = [Collections.Generic.List[string]]::new()
        foreach ($key in $Value.Keys) {
            $rendered = ConvertTo-CanonicalJson -Value $Value[$key] -Indent ($Indent + 1)
            $lines.Add("${childPad}$(ConvertTo-CanonicalJson -Value ([string]$key)): $rendered")
        }
        return "{`n" + ($lines -join ",`n") + "`n${pad}}"
    }
    if ($Value -is [Collections.IEnumerable]) {
        $items = @($Value)
        if ($items.Count -eq 0) {
            return '[]'
        }
        $allPrimitives = $true
        foreach ($item in $items) {
            if (-not ($item -is [int] -or $item -is [long] -or $item -is [bool])) {
                $allPrimitives = $false
                break
            }
        }
        if ($allPrimitives) {
            $renderedItems = @($items | ForEach-Object { ConvertTo-CanonicalJson -Value $_ })
            return '[' + ($renderedItems -join ', ') + ']'
        }
        $lines = [Collections.Generic.List[string]]::new()
        foreach ($item in $items) {
            $rendered = ConvertTo-CanonicalJson -Value $item -Indent ($Indent + 1)
            $lines.Add("${childPad}${rendered}")
        }
        return "[`n" + ($lines -join ",`n") + "`n${pad}]"
    }

    throw "Unsupported JSON value type: $($Value.GetType().FullName)"
}

function Write-Utf8LfFile {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string]$Content
    )

    $dir = Split-Path -Path $FilePath -Parent
    if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
        [void](New-Item -Path $dir -ItemType Directory -Force)
    }
    $normalized = $Content.Replace("`r`n", "`n").TrimEnd("`n") + "`n"
    [IO.File]::WriteAllText($FilePath, $normalized, [Text.UTF8Encoding]::new($false))
}

function Format-SpriteFramesTres {
    param(
        [Parameter(Mandatory)][string]$TextureResourcePath,
        [Parameter(Mandatory)][int]$TextureWidth,
        [Parameter(Mandatory)][int]$TextureHeight,
        [Parameter(Mandatory)][int]$FrameWidth,
        [Parameter(Mandatory)][int]$FrameHeight,
        [Parameter(Mandatory)][int]$RowOffsetY,
        [Parameter(Mandatory)][object[]]$Animations
    )

    $usedIndices = [Collections.Generic.SortedSet[int]]::new()
    foreach ($anim in $Animations) {
        foreach ($idx in $anim.frames) {
            [void]$usedIndices.Add([int]$idx)
        }
    }

    $extId = '1_atlas'
    $loadSteps = 1 + $usedIndices.Count + 1
    $lines = [Collections.Generic.List[string]]::new()
    $lines.Add("[gd_resource type=`"SpriteFrames`" load_steps=$loadSteps format=3]")
    $lines.Add('')
    $lines.Add("[ext_resource type=`"Texture2D`" path=`"$TextureResourcePath`" id=`"$extId`"]")
    $lines.Add('')

    foreach ($idx in $usedIndices) {
        $x = $FrameWidth * $idx
        $y = $RowOffsetY
        if ($x -lt 0 -or $y -lt 0 -or ($x + $FrameWidth) -gt $TextureWidth -or ($y + $FrameHeight) -gt $TextureHeight) {
            throw "Frame $idx rect ($x, $y, $FrameWidth, $FrameHeight) exceeds texture bounds (${TextureWidth}x${TextureHeight})."
        }
        $subId = ('AtlasTexture_f{0:D2}' -f $idx)
        $lines.Add("[sub_resource type=`"AtlasTexture`" id=`"$subId`"]")
        $lines.Add("atlas = ExtResource(`"$extId`")")
        $lines.Add("region = Rect2($x, $y, $FrameWidth, $FrameHeight)")
        $lines.Add('')
    }

    $lines.Add('[resource]')
    $animBlocks = [Collections.Generic.List[string]]::new()
    foreach ($anim in $Animations) {
        # 必须保留原版重复帧槽位，不可合并或去重。
        $frameBlocks = [Collections.Generic.List[string]]::new()
        foreach ($idx in $anim.frames) {
            $subId = ('AtlasTexture_f{0:D2}' -f [int]$idx)
            $frameBlocks.Add("{`n`"duration`": 1.0,`n`"texture`": SubResource(`"$subId`")`n}")
        }
        $loopText = if ($anim.loop) { 'true' } else { 'false' }
        $speedText = ('{0:F1}' -f [double]$anim.fps).Replace(',', '.')
        $animBlock = "{`n`"frames`": [" + ($frameBlocks -join ', ') + "],`n`"loop`": $loopText,`n`"name`": `&`"$($anim.name)`",`n`"speed`": $speedText`n}"
        $animBlocks.Add($animBlock)
    }

    $lines.Add('animations = [' + ($animBlocks -join ', ') + ']')
    return ($lines -join "`n")
}

# 18 个首批原始素材条目（仅登记整图/音频，不包含语义映射或游戏接线）
$rawSpecs = @(
    [ordered]@{ id = 'texture.hero.warrior';       kind = 'texture'; rel = 'sprites/warrior.png';          symbol = 'Assets.Sprites.WARRIOR' },
    [ordered]@{ id = 'texture.mob.rat';            kind = 'texture'; rel = 'sprites/rat.png';              symbol = 'Assets.Sprites.RAT' },
    [ordered]@{ id = 'texture.environment.sewers'; kind = 'texture'; rel = 'environment/tiles_sewers.png'; symbol = 'Assets.Environment.TILES_SEWERS' },
    [ordered]@{ id = 'texture.environment.water0'; kind = 'texture'; rel = 'environment/water0.png';       symbol = 'Assets.Environment.WATER_SEWERS' },
    [ordered]@{ id = 'texture.items';              kind = 'texture'; rel = 'sprites/items.png';            symbol = 'Assets.Sprites.ITEMS' },
    [ordered]@{ id = 'texture.ui.status_pane';     kind = 'texture'; rel = 'interfaces/status_pane.png';   symbol = 'Assets.Interfaces.STATUS' },
    [ordered]@{ id = 'texture.ui.toolbar';         kind = 'texture'; rel = 'interfaces/toolbar.png';       symbol = 'Assets.Interfaces.TOOLBAR' },
    [ordered]@{ id = 'texture.ui.chrome';          kind = 'texture'; rel = 'interfaces/chrome.png';        symbol = 'Assets.Interfaces.CHROME' },
    [ordered]@{ id = 'texture.ui.hero_icons';      kind = 'texture'; rel = 'interfaces/hero_icons.png';    symbol = 'Assets.Interfaces.HERO_ICONS' },
    [ordered]@{ id = 'texture.ui.buffs';           kind = 'texture'; rel = 'interfaces/buffs.png';         symbol = 'Assets.Interfaces.BUFFS_SMALL' },
    [ordered]@{ id = 'audio.music.theme_1';        kind = 'audio';   rel = 'music/theme_1.ogg';            symbol = 'Assets.Music.THEME_1' },
    [ordered]@{ id = 'audio.music.sewers_1';       kind = 'audio';   rel = 'music/sewers_1.ogg';           symbol = 'Assets.Music.SEWERS_1' },
    [ordered]@{ id = 'audio.sfx.click';            kind = 'audio';   rel = 'sounds/click.mp3';             symbol = 'Assets.Sounds.CLICK' },
    [ordered]@{ id = 'audio.sfx.step';             kind = 'audio';   rel = 'sounds/step.mp3';              symbol = 'Assets.Sounds.STEP' },
    [ordered]@{ id = 'audio.sfx.hit';              kind = 'audio';   rel = 'sounds/hit.mp3';               symbol = 'Assets.Sounds.HIT' },
    [ordered]@{ id = 'audio.sfx.miss';             kind = 'audio';   rel = 'sounds/miss.mp3';              symbol = 'Assets.Sounds.MISS' },
    [ordered]@{ id = 'audio.sfx.item';             kind = 'audio';   rel = 'sounds/item.mp3';              symbol = 'Assets.Sounds.ITEM' },
    [ordered]@{ id = 'audio.sfx.door_open';        kind = 'audio';   rel = 'sounds/door_open.mp3';         symbol = 'Assets.Sounds.OPEN' }
)

$heroAnimations = @(
    [ordered]@{ name = 'idle';    fps = 1;  loop = $true;  frames = @(0, 0, 0, 1, 0, 0, 1, 1) },
    [ordered]@{ name = 'run';     fps = 20; loop = $true;  frames = @(2, 3, 4, 5, 6, 7) },
    [ordered]@{ name = 'die';     fps = 20; loop = $false; frames = @(8, 9, 10, 11, 12, 11) },
    [ordered]@{ name = 'attack';  fps = 15; loop = $false; frames = @(13, 14, 15, 0) },
    [ordered]@{ name = 'zap';     fps = 15; loop = $false; frames = @(13, 14, 15, 0) },
    [ordered]@{ name = 'operate'; fps = 8;  loop = $false; frames = @(16, 17, 16, 17) },
    [ordered]@{ name = 'fly';     fps = 1;  loop = $true;  frames = @(18) },
    [ordered]@{ name = 'read';    fps = 20; loop = $false; frames = @(19, 20, 20, 20, 20, 20, 20, 20, 20, 19) }
)

$ratAnimations = @(
    [ordered]@{ name = 'idle';   fps = 2;  loop = $true;  frames = @(0, 0, 0, 1) },
    [ordered]@{ name = 'run';    fps = 10; loop = $true;  frames = @(6, 7, 8, 9, 10) },
    [ordered]@{ name = 'attack'; fps = 15; loop = $false; frames = @(2, 3, 4, 5, 0) },
    [ordered]@{ name = 'die';    fps = 10; loop = $false; frames = @(11, 12, 13, 14) }
)

$animationSpecs = @(
    [ordered]@{
        id                = 'animation.hero.warrior.tier_0'
        resource_rel      = 'resource/animation/actors/warrior_tier_0.tres'
        source_texture_id = 'texture.hero.warrior'
        source_rel        = 'sprites/warrior.png'
        source_symbol     = 'HeroSprite.updateArmor'
        has_tier          = $true
        tier              = 0
        frame_width       = 12
        frame_height      = 15
        row_offset_y      = 0
        animations        = $heroAnimations
    },
    [ordered]@{
        id                = 'animation.hero.warrior.tier_1'
        resource_rel      = 'resource/animation/actors/warrior_tier_1.tres'
        source_texture_id = 'texture.hero.warrior'
        source_rel        = 'sprites/warrior.png'
        source_symbol     = 'HeroSprite.updateArmor'
        has_tier          = $true
        tier              = 1
        frame_width       = 12
        frame_height      = 15
        row_offset_y      = 15
        animations        = $heroAnimations
    },
    [ordered]@{
        id                = 'animation.mob.rat'
        resource_rel      = 'resource/animation/actors/rat.tres'
        source_texture_id = 'texture.mob.rat'
        source_rel        = 'sprites/rat.png'
        source_symbol     = 'RatSprite'
        has_tier          = $false
        frame_width       = 16
        frame_height      = 15
        row_offset_y      = 0
        animations        = $ratAnimations
    }
)

$catalogEntries = [Collections.Generic.List[object]]::new()
$textureDimsByRel = @{}

foreach ($spec in $rawSpecs) {
    $manifestEntry = $manifestByPath[$spec.rel]
    if ($null -eq $manifestEntry) {
        throw "Raw asset not found in upstream manifest: $($spec.rel)"
    }
    $fullPath = Join-Path $assetRoot $spec.rel
    if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
        throw "Raw asset file missing on disk: $($spec.rel)"
    }

    $entry = [ordered]@{
        id            = $spec.id
        kind          = $spec.kind
        resource_path = 'res://assets/upstream/shattered_pixel_dungeon/' + $spec.rel
        source_path   = $manifestEntry.source_path
        source_sha256 = $manifestEntry.sha256
        source_symbol = $spec.symbol
        status        = 'registered'
    }
    if ($spec.kind -ceq 'texture') {
        $dims = Get-PngDimensions -FilePath $fullPath
        $textureDimsByRel[$spec.rel] = $dims
        $entry['pixel_size'] = $dims
    }
    $catalogEntries.Add($entry)
}

foreach ($animSpec in $animationSpecs) {
    $manifestEntry = $manifestByPath[$animSpec.source_rel]
    if ($null -eq $manifestEntry) {
        throw "Source texture not found in upstream manifest: $($animSpec.source_rel)"
    }
    $dims = $textureDimsByRel[$animSpec.source_rel]
    if ($null -eq $dims) {
        throw "Source texture dimensions missing: $($animSpec.source_rel)"
    }

    $sourceTextureRes = 'res://assets/upstream/shattered_pixel_dungeon/' + $animSpec.source_rel
    $tresContent = Format-SpriteFramesTres `
        -TextureResourcePath $sourceTextureRes `
        -TextureWidth $dims.width `
        -TextureHeight $dims.height `
        -FrameWidth $animSpec.frame_width `
        -FrameHeight $animSpec.frame_height `
        -RowOffsetY $animSpec.row_offset_y `
        -Animations $animSpec.animations

    $tresPath = Join-Path $repositoryRoot $animSpec.resource_rel
    Write-Utf8LfFile -FilePath $tresPath -Content $tresContent

    # 派生资源的 source_sha256 指向底层原图，不能用派生 .tres 的 hash 冒充原始素材 hash。
    $entry = [ordered]@{
        id                = $animSpec.id
        kind              = 'sprite_frames'
        resource_path     = 'res://' + $animSpec.resource_rel
        source_texture_id = $animSpec.source_texture_id
        source_texture    = $sourceTextureRes
        source_path       = $manifestEntry.source_path
        source_sha256     = $manifestEntry.sha256
        source_symbol     = $animSpec.source_symbol
    }
    if ($animSpec.has_tier) {
        $entry['tier'] = $animSpec.tier
    }
    $entry['frame_size'] = [ordered]@{
        width  = $animSpec.frame_width
        height = $animSpec.frame_height
    }
    $entry['status'] = 'mapped'
    $catalogEntries.Add($entry)
}

$catalog = [ordered]@{
    schema_version = 1
    source_commit  = $manifest.source_commit
    entries        = $catalogEntries
}

$catalogPath = Join-Path $repositoryRoot 'resource/catalog/upstream_slice.json'
Write-Utf8LfFile -FilePath $catalogPath -Content (ConvertTo-CanonicalJson -Value $catalog)

[pscustomobject]@{
    Result        = 'GENERATED'
    SchemaVersion = $catalog.schema_version
    SourceCommit  = $catalog.source_commit
    TotalEntries  = $catalogEntries.Count
    CatalogPath   = 'resource/catalog/upstream_slice.json'
    SpriteFrames  = @($animationSpecs | ForEach-Object { $_.resource_rel })
}
