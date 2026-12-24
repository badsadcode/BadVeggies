# Regenerates the demo's village from village/village.village.json and the island's ground in village/land.r32.
# Needs the BadVillages repository next to this one, or its path as the argument.
param([string]$BadVillages = (Join-Path $PSScriptRoot '../../BadVillages'))
$ErrorActionPreference = 'Stop'
$village = Join-Path $PSScriptRoot 'village'
$made = Join-Path ([IO.Path]::GetTempPath()) 'badveggies-village'
if (Test-Path $made) { Remove-Item $made -Recurse }
dotnet run --project (Join-Path $BadVillages 'src/BadVillages.Cli') -c Release -- export --recipe (Join-Path $village 'village.village.json') --land (Join-Path $village 'land.r32') --name village --models all --interiors yes --ground no --out $made
if ($LASTEXITCODE) { exit $LASTEXITCODE }
# Only the models that stand somewhere. Trees come from BadVeggies.
$models = (Get-Content "$made/village.layout.json" -Raw | ConvertFrom-Json).objects.model | Where-Object { $_ -notmatch '^(Tree|Bush)' }
Get-ChildItem $village -Filter *.glb | Where-Object { ($_.Name -replace '_(LOD\d|inside)\.glb$') -notin $models } | ForEach-Object { Remove-Item $_.FullName, "$($_.FullName).import" -ErrorAction SilentlyContinue }
foreach ($model in $models) { Copy-Item "$made/models/${model}_LOD?.glb", "$made/models/${model}_inside.glb" $village -ErrorAction SilentlyContinue }
Copy-Item "$made/models/*_atlas*.png", "$made/village_ground.png", "$made/village_clearing.png", "$made/village.heights.r32", "$made/village.layout.json" $village
Remove-Item $made -Recurse
