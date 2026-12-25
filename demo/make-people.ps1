# Regenerates the island's people from people/recipe/people.json. Run it after changing the recipe or AvatarLab.
# Needs the AvatarLab repository next to this one with its packages installed, or its path as the argument, and node.
param([string]$AvatarLab = (Join-Path $PSScriptRoot '../../AvatarLab'))
$ErrorActionPreference = 'Stop'
$people = Join-Path $PSScriptRoot 'people'
Get-ChildItem $people -File | Where-Object Extension -in '.glb', '.png', '.json' | Remove-Item
node (Join-Path $people 'recipe/drive.mjs') $AvatarLab $people
if ($LASTEXITCODE) { Get-Content (Join-Path $people 'log.txt') -Tail 5; exit $LASTEXITCODE }
Remove-Item (Join-Path $people 'log.txt')
