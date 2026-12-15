param([string]$Dotnet = 'dotnet', [string]$Bun = 'bun')
$ErrorActionPreference = 'Stop'
$originalPath = $env:PATH
Push-Location $PSScriptRoot
try {
    $bunPath = (Get-Command $Bun -CommandType Application -ErrorAction Stop).Source
    $env:PATH = (Split-Path -Parent $bunPath) + [IO.Path]::PathSeparator + $env:PATH
    & $bunPath install --frozen-lockfile
    if ($LASTEXITCODE) { throw 'Dependency installation failed' }
    & $bunPath run typecheck
    if ($LASTEXITCODE) { throw 'Tooling type check failed' }
    & $bunPath test tests/
    if ($LASTEXITCODE) { throw 'Tooling checks failed' }
    & $Dotnet run --project tests/Checks.csproj -c Release
    if ($LASTEXITCODE) { throw 'Plugin checks failed' }
    & $Dotnet build src/RunePulseRGB/RunePulseRGB.csproj -c Release -t:Package
    if ($LASTEXITCODE) { throw 'Package build failed' }
    $version = (Get-Content package/manifest.json -Raw | ConvertFrom-Json).version_number
    $archive = "RunePulseRGB-$version.zip"
    # Keep existing local install scripts working.
    New-Item -ItemType Directory -Force dist | Out-Null
    Copy-Item -LiteralPath "artifacts/$archive" -Destination "dist/$archive" -Force
    Get-FileHash "artifacts/$archive"
} finally {
    $env:PATH = $originalPath
    Pop-Location
}
