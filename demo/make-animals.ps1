# Regenerates the demo's animals from animals/recipes/. Run it after changing a recipe or BadWildlife.
# Needs the BadWildlife repository next to this one, or its path as the argument.
param([string]$BadWildlife = (Join-Path $PSScriptRoot '../../BadWildlife'))
$ErrorActionPreference = 'Stop'
$cli = Join-Path $BadWildlife 'src/BadWildlife.Cli'
$animals = Join-Path $PSScriptRoot 'animals'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$tool = (Get-ChildItem (Join-Path $cli 'bin/Release') -Recurse -Filter badwildlife.dll | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
foreach ($recipe in Get-ChildItem (Join-Path $animals 'recipes') -Filter *.wildlife.json) {
    dotnet $tool export --recipe $recipe.FullName --lods together --name $recipe.Name.Split('.')[0] --out $animals
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
# The recipes and thumbnails that come with an export are not needed twice.
Remove-Item (Join-Path $animals '*.wildlife.json'), (Join-Path $animals '*.png')
