# PowerShell 7, .NET SDK 10, .NET Framework compiler. Run under a normal user account.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
Set-Location -LiteralPath $PSScriptRoot
$build = Join-Path (Split-Path -Path $PSScriptRoot -Parent) ('build-'+[guid]::NewGuid().ToString('N'))
$bin = Join-Path $build 'program'
New-Item -ItemType Directory -Path $bin -Force | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /r:System.Drawing.dll "/out:$build\DrawIcon.exe" .\Setup\Icon.cs
& "$build\DrawIcon.exe" "$PSScriptRoot\Case-Password.ico"
$tools=@{
    'sops.exe'='A4A9A398858FE8B2EF72D9686D930BF7C5CECE9BE74AD83AC3B53CFDD70E6B1C'
    'age-keygen.exe'='8B9C27EF2AB6F215F689BF1E609BF82C8FAF4C041F32452FA80396B3F8C4F687'
}
function Copy-VaultTools([string] $folder) {
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    foreach ($tool in $tools.Keys) {
        $src=(Get-Command $tool -CommandType Application | Select-Object -First 1).Source
        if ((Get-FileHash -LiteralPath $src).Hash -ne $tools[$tool]) {throw "Unexpected version of $tool"}
        Copy-Item -LiteralPath $src -Destination $folder
    }
}
dotnet build .\Tests -c Release -v:q
$testbin=Join-Path $PSScriptRoot 'Tests\bin\Release\net10.0-windows'
Copy-VaultTools (Join-Path $testbin 'Araclar')
& "$testbin\Case-Password.Tests.exe" (Join-Path $build 'tests')
$version='10.0.10'
foreach ($project in @('Cli','Desktop')) {
    dotnet publish $project -c Release -r win-x64 --self-contained true "-p:RuntimeFrameworkVersion=$version" -p:SatelliteResourceLanguages=tr -o $bin -v:q
}
Copy-VaultTools (Join-Path $bin 'Araclar')
$legal=Join-Path $bin 'Lisanslar'
New-Item -ItemType Directory -Path $legal -Force | Out-Null
Copy-Item -LiteralPath '.\Setup\AGE-LICENSE.txt','.\Setup\SOPS-LICENSE.txt' -Destination $legal
Copy-Item -LiteralPath '.\Kullanim.txt' -Destination $bin
$packages = if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
Copy-Item -LiteralPath "$packages\microsoft.netcore.app.runtime.win-x64\$version\LICENSE.TXT" -Destination "$legal\dotnet-license.txt"
Copy-Item -LiteralPath "$packages\microsoft.netcore.app.runtime.win-x64\$version\THIRD-PARTY-NOTICES.TXT" -Destination $legal
Copy-Item -LiteralPath "$packages\microsoft.windowsdesktop.app.runtime.win-x64\$version\LICENSE" -Destination "$legal\desktop-license.txt"
if(Get-ChildItem -LiteralPath $bin -File -Recurse | Where-Object { $_.Name -match '\.agekey$|\.sops\.json$|keys\.txt|\.tmp$|Case-Password\.Tests' }) {throw 'Package contains non-application data.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($bin,"$build\case-password.zip",[IO.Compression.CompressionLevel]::Optimal,$false)
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32icon:Case-Password.ico /win32manifest:Setup\Setup.manifest /r:System.IO.Compression.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll "/resource:$build\case-password.zip,case-password.zip" "/out:$build\Case-Password-Kur.exe" .\Setup\Setup.cs
Write-Output $build
