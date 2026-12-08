$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src/ShinchanDesktopPet.csproj'
$output = Join-Path $PSScriptRoot 'dist'
dotnet build $project -c Release -o $output
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
