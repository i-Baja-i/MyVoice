# The archive and its checksum travel together in dependencies.csv.
$projectRoot = Split-Path -Parent $PSScriptRoot
$dependencies = Import-Csv -LiteralPath "$PSScriptRoot\dependencies.csv"

function Get-NativeTools {
    $installer = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    $vs = $null
    if (Test-Path -LiteralPath $installer) {
        $vs = & $installer -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    }
    if (!$vs) { throw 'Install the Desktop development with C++ workload in Visual Studio Installer.' }

    $version = (Get-Content -LiteralPath "$vs\VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt" -Raw).Trim()
    $vc = "$vs\VC\Tools\MSVC\$version"
    if (!(Test-Path "$vc\bin\Hostx64\x64\cl.exe")) { throw 'Install the MSVC x64/x86 build tools in Visual Studio Installer.' }
    $cmake = "$vs\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"
    if (!(Test-Path -LiteralPath $cmake)) {
        $cmake = (Get-Command cmake.exe -CommandType Application -ErrorAction SilentlyContinue).Source
    }
    if (!$cmake) { throw 'Install C++ CMake tools for Windows in Visual Studio Installer.' }

    # Use headers and libraries from the same installed SDK.
    $kits = Get-ItemPropertyValue 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' KitsRoot10 -ErrorAction SilentlyContinue
    $sdk = $null
    if ($kits) {
        $kits = $kits.TrimEnd('\')
        $sdk = Get-ChildItem "$kits\Include" -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^10\.0\.\d+\.\d+$' } |
            Sort-Object { [version]$_.Name } -Descending |
            Where-Object {
                (Test-Path "$($_.FullName)\um\Windows.h") -and (Test-Path "$($_.FullName)\ucrt\stdio.h") -and
                (Test-Path "$kits\Lib\$($_.Name)\um\x64\kernel32.lib") -and
                (Test-Path "$kits\Lib\$($_.Name)\ucrt\x64\libucrt.lib")
            } | Select-Object -First 1
    }
    if (!$sdk) { throw 'Install a Windows SDK with x64 libraries in Visual Studio Installer.' }
    $msbuild = "$vs\MSBuild\Current\Bin\amd64\MSBuild.exe"
    if (!(Test-Path -LiteralPath $msbuild)) { throw 'Install MSBuild with Visual Studio 2022 or later.' }
    return @{ MSBuild = $msbuild; VC = $vc; CMake = $cmake; Include = $sdk.FullName }
}

function Get-Dependency([string]$Name) {
    $item = $dependencies | Where-Object File -eq $Name
    if (!$item -or $item.SHA256 -notmatch '^[0-9a-f]{64}$') { throw "Unknown dependency: $Name" }
    $folder = if ($item.Group -eq 'Runtime') { 'downloads' } else { 'upstream' }
    $cache = Join-Path $projectRoot "build\$folder"
    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    $path = Join-Path $cache $Name
    if (!(Test-Path -LiteralPath $path)) {
        Write-Host "Downloading $Name"
        & curl.exe --fail --location --silent --show-error --proto '=https' --retry 3 --output "$path.part" $item.Url
        if ($LASTEXITCODE -or (Get-FileHash -LiteralPath "$path.part").Hash -ne $item.SHA256) {
            throw "Download or checksum failed: $Name"
        }
        Move-Item -LiteralPath "$path.part" -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $item.SHA256) {
        throw "Checksum mismatch for $path. Check the upstream release before updating dependencies.csv."
    }
    return $path
}

function Expand-Dependency([string]$Name, [string]$Destination, [int]$Strip = 0, [string[]]$Files = @()) {
    $archive = Get-Dependency $Name
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    & tar.exe -xf $archive -C $Destination --strip-components $Strip @Files
    if ($LASTEXITCODE) { throw "Could not extract $Name" }
}
