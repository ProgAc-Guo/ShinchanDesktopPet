$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src/ShinchanDesktopPet.csproj'
$output = Join-Path $PSScriptRoot 'dist'
dotnet publish $project -c Release -r win-x64 --self-contained false -o $output
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
