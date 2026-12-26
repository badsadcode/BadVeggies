# Fills the places that the village leaves for loose things, in its houses and out in the yards, with pieces from BadProps.
# Run it after make-village.ps1. Needs the BadProps repository next to this one, or its path as the argument.
param([string]$BadProps = (Join-Path $PSScriptRoot '../../BadProps'), [int]$Kinds = 3)
$ErrorActionPreference = 'Stop'
$village = Join-Path $PSScriptRoot 'village'
$props = Join-Path $PSScriptRoot 'props'
$made = Join-Path $PSScriptRoot '.godot/badveggies-props'
$cli = Join-Path $BadProps 'src/BadProps.Cli'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$tool = (Get-ChildItem (Join-Path $cli 'bin/Release') -Recurse -Filter badprops.dll | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
if (Test-Path $made) { Remove-Item $made -Recurse }
New-Item $made, $props -ItemType Directory -Force | Out-Null

function Export-Piece($prop, $name) {
    # Chests and cupboards painted with flowers are something BadProps does not know, so the village keeps its own.
    if ($prop.tags -contains 'painted') { return }
    # Light wood, or it gets lost in rooms with such small windows. Blankets in the colours that a village can dye.
    if ($prop.tags -contains 'wood') { $prop.tags += ('pine', 'pine', 'oak')[$prop.seed % 3] }
    if ($prop.type -eq 'bed') { $prop.tags += ('madder', 'woad', 'ochre', 'moss')[$prop.seed % 4] }
    $place = Join-Path $made 'place.json'
    [IO.File]::WriteAllText($place, ($prop | ConvertTo-Json -Depth 9 -Compress))
    $said = dotnet $tool slot $place --name $name --shared --out $made
    # What BadProps cannot make keeps the piece that came with the village.
    if ($LASTEXITCODE) { Write-Host "$name stays: $said" }
}

# In the houses: a piece for every place. They are only seen from near, so one level is enough.
foreach ($file in Get-ChildItem $village -Filter *_inside.glb) {
    $bytes = [IO.File]::ReadAllBytes($file.FullName)
    $gltf = [Text.Encoding]::UTF8.GetString($bytes, 20, [BitConverter]::ToInt32($bytes, 12)) | ConvertFrom-Json
    foreach ($node in $gltf.nodes | Where-Object { $_.extras.prop }) { Export-Piece $node.extras.prop ($file.Name.Replace('_inside.glb', '_') + $node.name) }
}
Get-ChildItem $made | Where-Object { $_.Name -match '_lod\d\.glb$|\.prop\.json$' } | Remove-Item

# Outside: a few different ones of each, with all levels.
foreach ($group in (Get-Content "$village/village.layout.json" -Raw | ConvertFrom-Json).objects | Where-Object { $_.prop }) {
    foreach ($i in 1..[Math]::Min($Kinds, @($group.at).Count)) {
        $group.prop | Add-Member seed $i -Force
        Export-Piece $group.prop "$($group.model)_$i"
    }
}
Get-ChildItem $props -File | Where-Object { $_.Extension -in '.glb', '.json' -and $_.Name -notlike 'fit_*' } | Remove-Item
Copy-Item "$made/*.glb", "$made/*.png", "$made/*.prop.json" $props -Exclude *_collision.glb
Get-ChildItem $props -Filter *.import | Where-Object { -not (Test-Path ($_.FullName -replace '\.import$')) } | Remove-Item
Remove-Item $made -Recurse

# What people dig with.
$tools = Join-Path $PSScriptRoot 'tools'
foreach ($name in 'shovel', 'pickaxe') { dotnet $tool make $name --era medieval --static --levels no --collision no --seed 3 --out $tools; if ($LASTEXITCODE) { exit $LASTEXITCODE } }
Remove-Item (Join-Path $tools '*.prop.json')
