# Regenerates the demo's caves from caves/caves.batch.json, and what stands in the mines. Run it after changing that file, BadCaves or
# BadProps. The ground around a mouth comes from the island: "-- --caves cut:name,x,z,turn" writes it.
# Needs the BadCaves and BadProps repositories next to this one, or their paths as arguments.
param([string]$BadCaves = (Join-Path $PSScriptRoot '../../BadCaves'), [string]$BadProps = (Join-Path $PSScriptRoot '../../BadProps'))
$ErrorActionPreference = 'Stop'
$caves = Join-Path $PSScriptRoot 'caves'
$made = Join-Path $PSScriptRoot '.godot/badveggies-caves'
if (Test-Path $made) { Remove-Item $made -Recurse }
New-Item $made -ItemType Directory -Force | Out-Null
dotnet run --project (Join-Path $BadCaves 'src/BadCaves.Cli') -c Release -- batch (Join-Path $caves 'caves.batch.json') --out $made
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$cli = Join-Path $BadProps 'src/BadProps.Cli'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$tool = (Get-ChildItem (Join-Path $cli 'bin/Release') -Recurse -Filter badprops.dll | Sort-Object LastWriteTime | Select-Object -Last 1).FullName

# Supports and rails come in steps of 10 cm, so that a mine needs only a few different ones.
function Get-Step($v) { [Math]::Round([Math]::Floor([double]$v * 10 + 0.01) / 10, 1) }
$known = @{}
function Get-Piece($prop) {
    $name = 'fit_' + $prop.type + '_' + (($prop.size | ForEach-Object { [int][Math]::Round($_ * 100) }) -join 'x') + $(if ($prop.tags) { '_' + ($prop.tags -join '_') }) + "_$($prop.seed)"
    if ($known.ContainsKey($name)) { return $known[$name] }
    $place = Join-Path $made 'place.json'
    [IO.File]::WriteAllText($place, ($prop | ConvertTo-Json -Depth 9 -Compress))
    $said = dotnet $tool slot $place --name $name --shared --out $made
    if ($LASTEXITCODE) { Write-Host "Nothing for $name : $said"; $known[$name] = $null } else { $known[$name] = $name }
    return $known[$name]
}

# What lies about in a mine, one after the other.
$loose = @(
    @{ type = 'ore_heap'; size = 1.2, 0.6, 1.0; tags = @('copper') }, @{ type = 'timber_stack'; size = 1.6, 0.6, 0.8; tags = @() },
    @{ type = 'tool_set'; size = 0.9, 1.2, 0.5; tags = @('miner') }, @{ type = 'ore_crate'; size = 0.6, 0.5, 0.6; tags = @('tin', 'basket') },
    @{ type = 'barrel'; size = 0.6, 0.85, 0.6; tags = @('water') }, @{ type = 'wheelbarrow'; size = 0.7, 0.7, 1.4; tags = @() },
    @{ type = 'ore_heap'; size = 1.0, 0.5, 0.9; tags = @('iron') }, @{ type = 'rope_coil'; size = 0.5, 0.2, 0.5; tags = @() })

foreach ($file in Get-ChildItem $made -Filter *.cave.json) {
    $cave = Get-Content $file.FullName -Raw | ConvertFrom-Json
    if ($cave.cave.kind -ne 'mine') { continue }
    $fittings = @()
    $n = 0
    for ($i = 0; $i -lt $cave.places.Count; $i++) {
        $p = $cave.places[$i]
        $prop = $null
        # A roof of planks over a low crossing would hang in people's faces.
        if ($p.kind -eq 'junction' -and $p.prop.size[1] -lt 2.1) { continue }
        if ($p.prop) {
            $size = @($p.prop.size | ForEach-Object { [double]$_ })
            if ($p.kind -ne 'rails') { $size[0] = Get-Step $size[0]; $size[1] = Get-Step $size[1] }
            $prop = @{ type = $p.prop.type; size = $size; mount = $p.prop.mount; tags = @($p.prop.tags); seed = $(if ($p.kind -eq 'support') { $p.prop.seed % 2 } else { 1 }) }
        }
        elseif ($p.kind -eq 'lamp') { $prop = @{ type = 'lantern'; size = 0.25, 0.4, 0.3; mount = 'wall'; tags = @(); seed = 1 } }
        elseif ($p.kind -eq 'prop') { $next = $loose[$n++ % $loose.Count]; $prop = @{ type = $next.type; size = $next.size; mount = 'floor'; tags = $next.tags; seed = 1 } }
        if ($prop) { $piece = Get-Piece $prop; if ($piece) { $fittings += @{ place = $i; model = $piece } } }
    }
    [IO.File]::WriteAllText(($file.FullName -replace '\.cave\.json$', '.fittings.json'), (ConvertTo-Json $fittings -Compress))
}
Get-ChildItem $made | Where-Object { $_.Name -match '^fit_.*(_lod\d\.glb|\.prop\.json|_collision\.glb)$|^place\.json$|^badprops_' } | Remove-Item
Get-ChildItem $caves -File | Where-Object { $_.Extension -in '.glb', '.rock', '.png' -or $_.Name -match '\.(cave|fittings)\.json$' } | Remove-Item
Get-ChildItem (Join-Path $PSScriptRoot 'props') -Filter 'fit_*.glb' | Remove-Item
Copy-Item "$made/fit_*" (Join-Path $PSScriptRoot 'props')
Copy-Item "$made/*" $caves -Exclude 'fit_*'
Get-ChildItem $caves, (Join-Path $PSScriptRoot 'props') -Filter *.import | Where-Object { -not (Test-Path ($_.FullName -replace '\.import$')) } | Remove-Item
Remove-Item $made -Recurse
