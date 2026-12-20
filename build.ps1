#Requires -Version 5.1
param([switch]$Samples, [switch]$Stage, [switch]$Check)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if ($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitProcess) {
    throw 'Run this script in 64-bit Windows PowerShell 5.1 or PowerShell 7 on Windows x64.'
}
foreach ($tool in 'curl.exe','tar.exe') {
    if (!(Get-Command $tool -CommandType Application -ErrorAction SilentlyContinue)) {
        throw "Missing $tool. Make sure the Windows tools are on your PATH."
    }
}
. .\scripts\Dependencies.ps1
$tools = Get-NativeTools
$references = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
if (!(Test-Path "$references\PresentationFramework.dll") -or !(Test-Path "$references\System.Speech.dll")) {
    throw 'Install the .NET Framework 4.8 targeting pack in Visual Studio Installer.'
}

$shell = if ($PSVersionTable.PSEdition -eq 'Desktop') { 'powershell.exe' } else { 'pwsh.exe' }
$shellPath = Join-Path $PSHOME $shell
$arguments = @('-nologo', '-verbosity:minimal', '-p:Configuration=Release', '-p:Platform=x64',
               "-p:MyVoicePowerShell=$shellPath")
if ($Check) {
    & $tools.MSBuild MyVoice.sln @arguments -t:ValidateSolutionConfiguration
    if ($LASTEXITCODE) { throw 'Check the Release x64 solution configuration.' }
    Write-Host "PowerShell: $shellPath"
    Write-Host "MSBuild: $($tools.MSBuild)"
    Write-Host "MSVC: $($tools.VC)"
    Write-Host "CMake: $($tools.CMake)"
    Write-Host "Windows SDK: $($tools.Include)"
    Write-Host 'Build tools found. Run .\build.ps1 to build MyVoice.'
    return
}

& $tools.MSBuild MyVoice.sln @arguments "-p:StageBuild=$Stage"
if ($LASTEXITCODE) { throw 'MyVoice build failed.' }
if ($Stage) {
    Copy-Item LICENSE,THIRD_PARTY_NOTICES.md build -Force
    New-Item -ItemType Directory -Force -Path build\voice\licenses | Out-Null
    Copy-Item voice\licenses\*.txt build\voice\licenses -Force
}
if ($Samples) {
    & $tools.MSBuild src\MyVoice\MyVoice.csproj @arguments -p:GenerateSamples=true
    if ($LASTEXITCODE) { throw 'Could not build the preview generator.' }
    & .\build\GenerateSamples.exe
    if ($LASTEXITCODE) { throw 'Could not generate voice previews.' }
}
