# Regenerates the demo's rocks from rocks/rocks.batch.json. Run it after changing that file or BadRocks.
# Needs the BadRocks repository next to this one, or its path as the argument.
param([string]$BadRocks = (Join-Path $PSScriptRoot '../../BadRocks'))
$ErrorActionPreference = 'Stop'
$rocks = Join-Path $PSScriptRoot 'rocks'
Get-ChildItem $rocks -Include *.glb, *.rock.json -Recurse | Remove-Item
dotnet run --project (Join-Path $BadRocks 'src/BadRocks.Cli') -c Release -- batch (Join-Path $rocks 'rocks.batch.json') --out $rocks
if ($LASTEXITCODE) { exit $LASTEXITCODE }
