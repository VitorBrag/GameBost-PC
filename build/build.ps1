$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    $sdk=Get-Command dotnet -ErrorAction SilentlyContinue
    if (!$sdk) {
        $defaultDotnet=Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
        if(Test-Path -LiteralPath $defaultDotnet) {
            $env:Path=(Split-Path $defaultDotnet -Parent)+';'+$env:Path
            $sdk=Get-Command dotnet
        }
    }
    if (!$sdk -or !((& dotnet --list-sdks) -match '^10\.0\.')) {
        $cache=Join-Path $repo 'artifacts\runtime-local.json'
        $official=Join-Path $env:ProgramFiles 'dotnet'
        $fxr=Get-ChildItem -LiteralPath "$official\host\fxr" -Directory -ErrorAction SilentlyContinue |
            Where-Object Name -Match '^10\.0\.\d+$' | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
        if($fxr -and (Test-Path -LiteralPath "$official\shared\Microsoft.WindowsDesktop.App\$($fxr.Name)") -and
            (Test-Path -LiteralPath "$official\ThirdPartyNotices.txt")) {
            & "$PSScriptRoot\offline.ps1" -RuntimeRoot $official -HostFxr (Join-Path $fxr.FullName 'hostfxr.dll') -Portable
            return
        }
        if (Test-Path -LiteralPath $cache) {
            $local=Get-Content -Raw -LiteralPath $cache | ConvertFrom-Json
            Write-Host 'Compilacao local com runtime .NET 10. O pacote requer Desktop Runtime 10 x64 no destino.'
            & "$PSScriptRoot\offline.ps1" -RuntimeRoot $local.RuntimeRoot -HostFxr $local.HostFxr
            return
        }
        throw 'Instale o SDK .NET 10 x64 para Windows da Microsoft para gerar a distribuicao autocontida.'
    }
    & dotnet run --project tests/GameBoost.Tests.csproj -c Release -- --ui
    if ($LASTEXITCODE) {throw 'Falha nos testes.'}
    $publish=Join-Path $repo ('artifacts\publish-'+[guid]::NewGuid().ToString('N'))
    & dotnet publish src/GameBoost/GameBoost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -o $publish
    if ($LASTEXITCODE) {throw 'Falha na publicacao.'}
    & "$PSScriptRoot\package.ps1" -PublishDirectory $publish
    & "$PSScriptRoot\portable.ps1" -PublishDirectory $publish
} finally {Pop-Location}
