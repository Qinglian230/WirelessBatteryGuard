param([switch]$Test)
$ErrorActionPreference='Stop'
$projectRoot=$PSScriptRoot
. (Join-Path $projectRoot 'version-tools.ps1')
$version=Get-GuardVersion -ProjectRoot $projectRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not(Test-Path -LiteralPath $compiler)){throw 'Windows x64 with .NET Framework 4.8 is required.'}
$buildOutput=Join-Path $projectRoot 'artifacts'
New-Item -ItemType Directory -Force -Path $buildOutput | Out-Null
$generated=Join-Path $buildOutput 'Version.g.cs'
$attributes="using System.Reflection;`n[assembly:AssemblyVersion(""$version.0"")]`n[assembly:AssemblyFileVersion(""$version.0"")]`n[assembly:AssemblyInformationalVersion(""$version"")]`n"
[IO.File]::WriteAllText($generated,$attributes,(New-Object Text.UTF8Encoding($false)))
$refs=@('System.Windows.Forms.dll','System.Drawing.dll','System.Web.Extensions.dll','System.Core.dll')
foreach($assembly in @('System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.WindowsRuntime','System.Collections')) {
    $assemblyRoot=Join-Path $env:WINDIR "Microsoft.NET\assembly\GAC_MSIL\$assembly"
    $refs+=Get-ChildItem -LiteralPath $assemblyRoot -Recurse -Filter "$assembly.dll" | Select-Object -First 1 -ExpandProperty FullName
}
$metadataRoot=Join-Path $env:WINDIR 'System32\WinMetadata'
if(Test-Path -LiteralPath (Join-Path $metadataRoot 'Windows.Gaming.winmd')) {
    $refs+=Get-ChildItem (Join-Path $metadataRoot '*.winmd') | ForEach-Object FullName
} else {
    $sdkMetadata=Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
    $union=Get-ChildItem -LiteralPath $sdkMetadata -Recurse -Filter Windows.winmd -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
    if(-not $union){throw 'Windows WinRT metadata missing; install Windows SDK union metadata.'}
    $refs+=$union.FullName
}
$compileArgs=@('/nologo','/utf8output','/codepage:65001','/warnaserror+','/optimize+','/platform:x64','/target:winexe',('/out:'+(Join-Path $buildOutput 'WirelessBatteryGuard.exe')))
$compileArgs+=('/win32manifest:'+(Join-Path $projectRoot 'app.manifest'))
$compileArgs+=$refs | ForEach-Object {'/r:'+$_}
$compileArgs+=Get-ChildItem (Join-Path $projectRoot 'src\*.cs') | ForEach-Object FullName
$compileArgs+=$generated
& $compiler @compileArgs
if($LASTEXITCODE -ne 0){throw 'Application compilation failed.'}
Copy-Item -LiteralPath (Join-Path $projectRoot 'app.config') -Destination (Join-Path $buildOutput 'WirelessBatteryGuard.exe.config') -Force
Write-Output "Built: $buildOutput\WirelessBatteryGuard.exe"
if($Test) {
    $testArgs=@('/nologo','/utf8output','/codepage:65001','/warnaserror+','/platform:x64','/target:exe',('/out:'+(Join-Path $buildOutput 'GuardTests.exe')),('/r:'+(Join-Path $buildOutput 'WirelessBatteryGuard.exe')))
    $testArgs+=Get-ChildItem (Join-Path $projectRoot 'tests\*.cs') | ForEach-Object FullName
    & $compiler @testArgs
    if($LASTEXITCODE -ne 0){throw 'Test compilation failed.'}
    & (Join-Path $buildOutput 'GuardTests.exe')
    if($LASTEXITCODE -ne 0){throw 'Tests failed.'}
    & (Join-Path $projectRoot 'tests\VersioningChecks.ps1')
}
