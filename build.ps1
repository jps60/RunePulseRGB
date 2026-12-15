param([string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & $Dotnet build RunePulseRGB.csproj -c Release
    if ($LASTEXITCODE) { throw 'Build failed' }
    & $Dotnet run --project tests/Checks.csproj -c Release
    if ($LASTEXITCODE) { throw 'Checks failed' }
    $dll = 'bin/Release/netstandard2.1/RunePulseRGB.dll'
    $version = (Get-Content manifest.json -Raw | ConvertFrom-Json).version_number
    if ([Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString(3) -ne $version) {
        throw 'Manifest and assembly versions differ'
    }
    New-Item -ItemType Directory -Force dist | Out-Null
    $zip = "dist/RunePulseRGB-$version.zip"
    Compress-Archive -LiteralPath $dll,'manifest.json','README.md','icon.png' -DestinationPath $zip -Force
    $temp = Join-Path 'obj' ([guid]::NewGuid().ToString())
    Expand-Archive -LiteralPath $zip -DestinationPath $temp
    if ((Get-FileHash "$temp/RunePulseRGB.dll").Hash -ne (Get-FileHash $dll).Hash) { throw 'Archive mismatch' }
    Get-FileHash $zip
} finally { Pop-Location }
