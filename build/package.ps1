param([Parameter(Mandatory=$true)][string]$PublishDirectory)
$ErrorActionPreference='Stop'
$repo = Split-Path $PSScriptRoot -Parent
$payload = (Resolve-Path -LiteralPath $PublishDirectory).Path
if (!(Test-Path -LiteralPath (Join-Path $payload 'GameBoost.exe'))) { throw 'GameBoost.exe ausente.' }
$artifacts = Join-Path $repo 'artifacts'
$dist = Join-Path $repo 'dist'
New-Item -ItemType Directory -Force $dist,$artifacts | Out-Null
$archivePath = Join-Path $artifacts ('pacote-' + [guid]::NewGuid().ToString('N') + '.zip')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open($archivePath,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($f in Get-ChildItem -LiteralPath $payload -File) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$f.FullName,$f.Name,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    if ((Get-ChildItem -LiteralPath $payload -Directory).Count -gt 0) {throw 'A pasta de publicação deve conter somente arquivos da distribuição.'}
} finally { $archive.Dispose() }
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setup=Join-Path $dist 'GameBoost-PC-Setup.exe'
$digestPath=$archivePath+'.sha256'
Set-Content -Encoding ascii -LiteralPath $digestPath -Value ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash)
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$setup" "/win32icon:$PSScriptRoot\GameBoost.ico" "/win32manifest:$repo\src\GameBoost\app.manifest" "/resource:$archivePath,GameBoost.zip" "/resource:$digestPath,GameBoost.sha256" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll "$PSScriptRoot\Installer.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o instalador.' }
$check=Start-Process -FilePath $setup -ArgumentList '--verify' -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode) {throw 'Falha ao validar o pacote incorporado.'}
Write-Host "Instalador verificado em $setup"
Get-FileHash -Algorithm SHA256 -LiteralPath $setup | Select-Object -ExpandProperty Hash
