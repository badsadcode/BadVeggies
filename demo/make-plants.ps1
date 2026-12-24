# Regenerates the demo's plants from recipes/. Run it after changing a recipe or the generator.
$ErrorActionPreference = 'Stop'
$cli = Join-Path $PSScriptRoot '../src/BadVeggies.Cli'
dotnet build $cli -c Release -v q --nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
# What can be harvested gets its fruit marked, and a model of one fruit.
$pickable = -split 'apple_tree pear_tree plum_tree sour_cherry raspberry blackberry red_currant gooseberry blueberry elderberry hawthorn dog_rose
    grapevine hops tomato peas strawberry pumpkin corn wheat rye barley carrot onion beetroot sugar_beet cabbage red_cabbage'
foreach ($recipe in Get-ChildItem (Join-Path $PSScriptRoot 'recipes') -Filter *.veggie.json) {
    $picked = if ($pickable -contains $recipe.Name.Split('.')[0]) { 'yes' } else { 'no' }
    dotnet run --project $cli -c Release --no-build -- export --recipe $recipe.FullName --chopped yes --pickable $picked --out (Join-Path $PSScriptRoot 'plants')
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
# The recipes and thumbnails that come with an export are not needed twice.
Remove-Item (Join-Path $PSScriptRoot 'plants/*.veggie.json'), (Join-Path $PSScriptRoot 'plants/*.png')
