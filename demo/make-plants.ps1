# Regenerates the demo's plants from recipes/. Run it after changing a recipe or the generator.
$ErrorActionPreference = 'Stop'
$cli = Join-Path $PSScriptRoot '../src/BadVeggies.Cli'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
foreach ($recipe in Get-ChildItem (Join-Path $PSScriptRoot 'recipes') -Filter *.veggie.json) {
    dotnet run --project $cli -c Release --no-build -- export --recipe $recipe.FullName --chopped yes --out (Join-Path $PSScriptRoot 'plants')
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
# The recipes and thumbnails that come with an export are not needed twice.
Remove-Item (Join-Path $PSScriptRoot 'plants/*.veggie.json'), (Join-Path $PSScriptRoot 'plants/*.png')
