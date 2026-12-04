#Requires -Version 5.1
<#
.SYNOPSIS
    Publishes Full Offline and/or Lite CryoNet builds and packages Inno installers & portable zips.
#>
[CmdletBinding()]
param(
    [ValidateSet('All', 'Full', 'Lite')]
    [string]$Variant = 'All',
    [string]$SignCertThumbprint = $env:CRYONET_SIGN_THUMBPRINT,
    [string]$TimestampServer = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = $PSScriptRoot
$versionFile = Join-Path $repoRoot 'VERSION'
$projectFile = Join-Path $repoRoot 'CryoNet.csproj'
$issPath = Join-Path $repoRoot 'Installer\CryoNet.iss'

Write-Host 'CryoNet release build' -ForegroundColor Cyan

if (-not (Test-Path -LiteralPath $versionFile -PathType Leaf)) { throw "VERSION not found: $versionFile" }
$Version = (Get-Content -LiteralPath $versionFile -Raw).Trim()
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid VERSION: $Version" }

foreach ($req in @($projectFile, $issPath, (Join-Path $repoRoot 'LICENSE'), (Join-Path $repoRoot 'NOTICE'))) {
    if (-not (Test-Path -LiteralPath $req -PathType Leaf)) { throw "Required file missing: $req" }
}

function Find-Iscc {
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates += Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates += Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'
    }
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath $c -PathType Leaf) { return $c }
    }
    $cmd = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function Invoke-CodeSign([string]$TargetFile) {
    if ([string]::IsNullOrWhiteSpace($SignCertThumbprint) -or -not (Test-Path -LiteralPath $TargetFile -PathType Leaf)) { return }
    $signtool = Get-Command 'signtool.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
    if (-not $signtool) {
        $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
        if (Test-Path $kits) {
            $signtool = Get-ChildItem -Path $kits -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match 'x64' } | Sort-Object FullName -Descending |
                Select-Object -ExpandProperty FullName -First 1
        }
    }
    if (-not $signtool) { Write-Warning "signtool.exe not found; skipping code signing for $TargetFile"; return }
    Write-Host "Signing $TargetFile..." -ForegroundColor Cyan
    & $signtool sign /sha1 $SignCertThumbprint /fd SHA256 /tr $TimestampServer /td SHA256 $TargetFile
    if ($LASTEXITCODE -ne 0) { throw "signtool failed for $TargetFile" }
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host 'Inno Setup 6 not found. Installing via winget...' -ForegroundColor Yellow
    $winget = Get-Command 'winget.exe' -ErrorAction SilentlyContinue
    if (-not $winget) { throw 'Inno Setup 6 missing and winget unavailable.' }
    & $winget.Source install -e --id JRSoftware.InnoSetup --accept-package-agreements --accept-source-agreements
    function Invoke-CodeSign([string]$TargetFile) {
    if ([string]::IsNullOrWhiteSpace($SignCertThumbprint) -or -not (Test-Path -LiteralPath $TargetFile -PathType Leaf)) { return }
    $signtool = Get-Command 'signtool.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
    if (-not $signtool) {
        $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
        if (Test-Path $kits) {
            $signtool = Get-ChildItem -Path $kits -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match 'x64' } | Sort-Object FullName -Descending |
                Select-Object -ExpandProperty FullName -First 1
        }
    }
    if (-not $signtool) { Write-Warning "signtool.exe not found; skipping code signing for $TargetFile"; return }
    Write-Host "Signing $TargetFile..." -ForegroundColor Cyan
    & $signtool sign /sha1 $SignCertThumbprint /fd SHA256 /tr $TimestampServer /td SHA256 $TargetFile
    if ($LASTEXITCODE -ne 0) { throw "signtool failed for $TargetFile" }
}

$iscc = Find-Iscc
    if (-not $iscc) { throw 'Inno Setup 6 installed but ISCC.exe not located.' }
}

$releaseDir = Join-Path $repoRoot 'release'
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

$variantsToBuild = switch ($Variant) {
    'Full' { @('Full') }
    'Lite' { @('Lite') }
    default { @('Full', 'Lite') }
}

foreach ($currentVariant in $variantsToBuild) {
    $isLite = $currentVariant -eq 'Lite'
    $selfContainedArg = if ($isLite) { 'false' } else { 'true' }
    $publishDir = if ($isLite) { Join-Path $repoRoot 'publish\win-x64-lite' } else { Join-Path $repoRoot 'publish\win-x64' }
    $setupName = if ($isLite) { "CryoNet-Setup-Lite-$Version.exe" } else { "CryoNet-Setup-$Version.exe" }
    $zipName = if ($isLite) { "CryoNet-Lite-$Version-win-x64.zip" } else { "CryoNet-$Version-win-x64.zip" }
    $outputExe = Join-Path $repoRoot "Installer\Output\$setupName"
    $portableZip = Join-Path $releaseDir $zipName

    if (Test-Path -LiteralPath $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }

    Write-Host "Publishing $currentVariant win-x64 (self-contained=$selfContainedArg)..." -ForegroundColor Cyan
    & dotnet publish $projectFile -c Release -r win-x64 --self-contained $selfContainedArg -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false "-p:Version=$Version" -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish ($currentVariant) failed." }
    Invoke-CodeSign (Join-Path $publishDir 'CryoNet.exe')

    Write-Host "Compiling $currentVariant Inno Setup installer..."
    & $iscc "/DAppVersion=$Version" "/DVariant=$currentVariant" $issPath
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $outputExe)) { throw "ISCC failed for $currentVariant." }

    Copy-Item $outputExe $releaseDir -Force
    $releasedSetup = Join-Path $releaseDir $setupName
    Invoke-CodeSign $releasedSetup
    $setupHash = (Get-FileHash -LiteralPath $releasedSetup -Algorithm SHA256).Hash.ToLowerInvariant()
    "$setupHash  $setupName" | Set-Content -LiteralPath (Join-Path $releaseDir "$setupName.sha256") -Encoding ascii

    Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $portableZip -Force
    $zipHash = (Get-FileHash -LiteralPath $portableZip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$zipHash  $zipName" | Set-Content -LiteralPath "$portableZip.sha256" -Encoding ascii
    Write-Host "Built $setupName + $zipName cleanly." -ForegroundColor Green
}
