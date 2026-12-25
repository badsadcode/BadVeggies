# Regenerates the demo's boats from boats/recipes/. Run it after changing a recipe or BadShipyard.
# Needs the BadShipyard repository next to this one, or its path as the argument.
param([string]$BadShipyard = (Join-Path $PSScriptRoot '../../BadShipyard'))
$ErrorActionPreference = 'Stop'
$cli = Join-Path $BadShipyard 'src/BadShipyard.Cli'
$boats = Join-Path $PSScriptRoot 'boats'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$tool = (Get-ChildItem (Join-Path $cli 'bin/Release') -Recurse -Filter badshipyard.dll | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
foreach ($recipe in Get-ChildItem (Join-Path $boats 'recipes') -Filter *.json) {
    dotnet $tool export $recipe.FullName --shared-texture --out $boats
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
