$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Dependencies.ps1"
$cmake = (Get-NativeTools).CMake
if (!(Test-Path "$projectRoot\upstream\sherpa-source.zip")) {
    & "$PSScriptRoot\Restore-Sources.ps1"
}
$work = Join-Path $projectRoot 'build\piper-native'

function Build-Component([string]$Name, [string[]]$Options) {
    $output = "$work\obj-$Name"
    & $cmake -S "$projectRoot\upstream\$Name" -B $output -A x64 "-DCMAKE_INSTALL_PREFIX=$work\$Name" @Options
    if ($LASTEXITCODE) { throw "CMake configure failed for $Name" }
    & $cmake --build $output --config Release --target install --parallel 1
    if ($LASTEXITCODE) { throw "Build failed for $Name" }
}

Expand-Dependency 'onnx-sdk.zip' "$work\onnx" 1
Build-Component 'espeak' @(
    "-DFETCHCONTENT_SOURCE_DIR_SONIC-GIT:PATH=$projectRoot\upstream\sonic",
    '-DUSE_ASYNC=OFF', '-DBUILD_SHARED_LIBS=ON', '-DUSE_MBROLA=OFF',
    '-DUSE_LIBSONIC=OFF', '-DUSE_LIBPCAUDIO=OFF', '-DUSE_KLATT=OFF',
    '-DUSE_SPEECHPLAYER=OFF', '-DEXTRA_cmn=ON', '-DEXTRA_ru=ON', '-DCMAKE_C_FLAGS=-D_FILE_OFFSET_BITS=64'
)
Build-Component 'phonemize' @("-DESPEAK_NG_DIR:PATH=$work\espeak", "-DONNXRUNTIME_DIR:PATH=$work\onnx")
Build-Component 'fmt' @('-DFMT_TEST=OFF')
Build-Component 'spdlog' @('-DSPDLOG_BUILD_EXAMPLE=OFF')
Build-Component 'piper' @("-DFMT_DIR:PATH=$work\fmt", "-DSPDLOG_DIR:PATH=$work\spdlog", "-DPIPER_PHONEMIZE_DIR:PATH=$work\phonemize")
Write-Host "Rebuilt Piper in $work\piper"
