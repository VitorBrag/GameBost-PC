param(
    [Parameter(Mandatory=$true)][string]$PublishDirectory,
    [string]$RuntimeRoot
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\hash.ps1"
$repo=Split-Path $PSScriptRoot -Parent
$payload=(Resolve-Path -LiteralPath $PublishDirectory).Path
$out=Join-Path $repo 'dist\GameBoost-PC-3.0.0-beta.7-x64-Portable.zip'
$stage=Join-Path $repo ('artifacts\portable-'+[guid]::NewGuid().ToString('N'))
$temporary=Join-Path $repo ('artifacts\portable-'+[guid]::NewGuid().ToString('N')+'.zip')
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item -LiteralPath (Join-Path $payload 'GameBoost.exe') -Destination $stage
if ($RuntimeRoot) {
    $official=(Resolve-Path -LiteralPath $RuntimeRoot).Path
    $runtime=Join-Path $stage 'runtime'
    New-Item -ItemType Directory -Path $runtime | Out-Null
    foreach ($name in 'dotnet.exe','LICENSE.txt','ThirdPartyNotices.txt') {
        Copy-Item -LiteralPath (Join-Path $official $name) -Destination $runtime
    }
    foreach ($name in 'GameBoost.dll','GameBoost.runtimeconfig.json') {
        Copy-Item -LiteralPath (Join-Path $payload $name) -Destination $stage
    }
    $common=Get-ChildItem -LiteralPath "$official\shared\Microsoft.NETCore.App" -Directory |
        Where-Object Name -Match '^10\.0\.\d+$' | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
    if (!$common) {throw 'Microsoft.NETCore.App 10 ausente.'}
    $version=$common.Name
    foreach ($part in 'host\fxr','shared\Microsoft.NETCore.App','shared\Microsoft.WindowsDesktop.App') {
        $target=Join-Path $runtime $part
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        Copy-Item -LiteralPath "$official\$part\$version" -Destination $target -Recurse
    }
    $available=& "$runtime\dotnet.exe" --list-runtimes
    if ($LASTEXITCODE -or !($available -match '^Microsoft.WindowsDesktop.App 10\.')) {throw 'Runtime privado inválido.'}
    if ($env:GAMEBOOST_TEST_DLL) {
        & "$runtime\dotnet.exe" $env:GAMEBOOST_TEST_DLL --ui
        if ($LASTEXITCODE) {throw 'O runtime privado falhou nos testes.'}
    }
}
Copy-Item -LiteralPath (Join-Path $repo 'README.md') -Destination $stage
Copy-Item -LiteralPath (Join-Path $repo 'CHANGELOG.md') -Destination $stage
$docs=Join-Path $stage 'docs'
New-Item -ItemType Directory -Path $docs | Out-Null
foreach($name in 'ULTIMATE-BETA.md','OTIMIZACOES.md'){
    Copy-Item -LiteralPath (Join-Path $repo "docs\$name") -Destination $docs
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$temporary,[IO.Compression.CompressionLevel]::Optimal,$false)
Move-Item -LiteralPath $temporary -Destination $out -Force
Write-Host "Distribuicao portatil x64 em $out"
Get-GameBoostSha256 $out
