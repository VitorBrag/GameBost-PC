# Builds the framework-dependent package against an existing x64 .NET 10 desktop runtime.
param(
    [Parameter(Mandatory=$true)][string]$RuntimeRoot,
    [Parameter(Mandatory=$true)][string]$HostFxr,
    [switch]$Preview,
    [switch]$Portable,
    [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$RuntimeRoot=(Resolve-Path -LiteralPath $RuntimeRoot).Path
$HostFxr=(Resolve-Path -LiteralPath $HostFxr).Path
$base=Join-Path $repo ('artifacts\offline-'+[guid]::NewGuid().ToString('N'))
$payload=Join-Path $base 'app'
$test=Join-Path $base 'tests'
New-Item -ItemType Directory -Force $payload,$test | Out-Null
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$references=@{}
$assemblies=@(
    'mscorlib','Microsoft.Win32.Registry','System.Collections','System.Collections.NonGeneric','System.ComponentModel','System.ComponentModel.Annotations',
    'System.ComponentModel.Primitives','System.ComponentModel.TypeConverter','System.Console','System.Diagnostics.FileVersionInfo',
    'System.Diagnostics.Process','System.IO.FileSystem.DriveInfo','System.Linq','System.ObjectModel','System.Private.CoreLib',
    'System.Net.NetworkInformation','System.Net.Ping','System.Net.Primitives','System.Net.Sockets','System.Net.NameResolution','System.Net.Http','System.Drawing.Common','System.Drawing.Primitives','System.Windows.Forms','System.Windows.Forms.Primitives',
    'System.Private.DataContractSerialization','System.Private.Xml','System.Private.Uri','System.Runtime','System.Runtime.InteropServices',
    'System.Runtime.Serialization.Xml','System.Security.Cryptography','System.Threading','System.Xml.ReaderWriter','System.Text.RegularExpressions',
    'PresentationCore','PresentationFramework','System.Xaml','WindowsBase','System.Private.Windows.Core','System.Private.Windows.GdiPlus'
)
foreach ($fw in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
    $version=Get-ChildItem -LiteralPath (Join-Path $RuntimeRoot "shared\$fw") -Directory | Where-Object Name -Match '^10\.0\.\d+$' | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
    if (!$version) { throw "Runtime $fw 10 x64 ausente." }
    foreach ($f in Get-ChildItem -LiteralPath $version.FullName -Filter '*.dll') {
        if ($assemblies -contains $f.BaseName) {$references[$f.Name]=$f.FullName}
    }
}
$common=@('/nostdlib+','/utf8output','/codepage:65001','/platform:x64','/optimize+')+@($references.Values | Sort-Object | ForEach-Object {'/r:"'+$_+'"'})
function Compile([string]$name,[string[]]$options) {
    $response=Join-Path $base "$name.rsp"
    $options | Set-Content -Encoding UTF8 -LiteralPath $response
    & $csc /nologo /noconfig "@$response"
    if ($LASTEXITCODE) {throw "Falha ao compilar $name"}
}
$sources=@(Get-ChildItem -LiteralPath "$repo\src\GameBoost" -Filter '*.cs' -Recurse | Where-Object FullName -NotMatch '\\(obj|bin)\\' | ForEach-Object {'"'+$_.FullName+'"'})
$versionInfo=Join-Path $base 'VersionInfo.cs'
Set-Content -LiteralPath $versionInfo -Encoding ascii -Value '[assembly:System.Reflection.AssemblyVersion("3.0.0.0")]', '[assembly:System.Reflection.AssemblyInformationalVersion("3.0.0-beta.7")]'
Compile 'app' ($common+@('/target:winexe',('/out:"'+$payload+'\GameBoost.dll"'),('"'+$versionInfo+'"'))+$sources)
$config='{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}}}'
Set-Content -Encoding ascii -LiteralPath "$payload\GameBoost.runtimeconfig.json" $config
Copy-Item "$payload\GameBoost.dll" $test
Set-Content -Encoding ascii -LiteralPath "$test\Tests.runtimeconfig.json" $config
Compile 'tests' ($common+@('/target:exe',('/out:"'+$test+'\Tests.dll"'),('/r:"'+$test+'\GameBoost.dll"'),('"'+$repo+'\tests\Tests.cs"')))
& $csc /nologo /target:exe /platform:x64 /codepage:65001 "/out:$base\RuntimeHost.exe" "$PSScriptRoot\RuntimeHost.cs"
if ($LASTEXITCODE) {throw 'Falha ao compilar o host de testes.'}
$testArgs=@('--ui')
if ($Preview) {$testArgs+='--preview'}
Push-Location $repo
try {
    & "$base\RuntimeHost.exe" $HostFxr $RuntimeRoot "$test\Tests.dll" @testArgs
    if ($LASTEXITCODE) {throw 'Falha nos testes com runtime .NET 10.'}
} finally {Pop-Location}
if($ValidateOnly){return}
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ "/win32icon:$PSScriptRoot\GameBoost.ico" "/win32manifest:$repo\src\GameBoost\app.manifest" "/out:$payload\GameBoost.exe" /r:System.Windows.Forms.dll "$PSScriptRoot\Launcher.cs"
if ($LASTEXITCODE) {throw 'Falha ao compilar a entrada do aplicativo.'}
& "$PSScriptRoot\package.ps1" -PublishDirectory $payload
if($Portable){
    $env:GAMEBOOST_TEST_DLL="$test\Tests.dll"
    try{& "$PSScriptRoot\portable.ps1" -PublishDirectory $payload -RuntimeRoot $RuntimeRoot}
    finally{Remove-Item Env:GAMEBOOST_TEST_DLL -ErrorAction SilentlyContinue}
}
@{RuntimeRoot=$RuntimeRoot;HostFxr=$HostFxr} | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath "$repo\artifacts\runtime-local.json"
