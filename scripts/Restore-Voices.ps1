param([string]$Destination = (Split-Path -Parent $PSScriptRoot), [switch]$IfNeeded)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Dependencies.ps1"
$voice = Join-Path $Destination 'voice'
$kokoro = Join-Path $voice 'kokoro'
$sherpa = 'sherpa-onnx-v2.0.4-win-x64-shared-MT-Release-lib'

$mecab = Join-Path $Destination 'LibNMeCab.dll'
$piperFiles = 'piper.exe','piper_phonemize.dll','espeak-ng.dll','libtashkeel_model.ort',
              'onnxruntime.dll','onnxruntime_providers_shared.dll'
$sherpaFiles = 'sherpa-onnx-c-api.dll','onnxruntime.dll','onnxruntime_providers_shared.dll'
$models = $dependencies | Where-Object File -like '*.onnx'
$data = Get-Content -LiteralPath "$PSScriptRoot\espeak-files.txt"

if ($IfNeeded) {
    $required = @($mecab, "$projectRoot\build\sherpa\c-api.h", "$projectRoot\build\sherpa\$sherpa\lib\sherpa-onnx-c-api.lib")
    $required += ($piperFiles + $models.File) | ForEach-Object { "$voice\$_" }
    $required += ($sherpaFiles + 'model.onnx','tokens.txt','voices.bin') | ForEach-Object { "$kokoro\$_" }
    $required += 'char.bin','matrix.bin','sys.dic','unk.dic' | ForEach-Object { "$voice\IpaDic\$_" }
    $required += $data | ForEach-Object { "$voice\espeak-ng-data\$_" }
    $missing = $required | Where-Object { ![IO.File]::Exists($_) } | Select-Object -First 1
    if (!$missing) {
        $expected = ($dependencies | Where-Object File -eq 'c-api.h').SHA256
        if ((Get-FileHash "$projectRoot\build\sherpa\c-api.h").Hash -eq $expected) { return }
    }
}

Write-Host 'Restoring speech engines and voices. The first download is about 880 MB.'
if (!(Test-Path $mecab) -or (Get-FileHash $mecab).Hash -ne '4ED0AA4EA0C661188FE197879CB71A4534C4111AFFB31726D7CC7FD1503704BE') {
    Expand-Dependency 'mecab.zip' $Destination 2 'lib/netstandard2.0/LibNMeCab.dll'
}
Expand-Dependency 'ipadic.zip' $voice 1 'content/IpaDic'
$piper = Join-Path $projectRoot 'build\piper-native\piper'
if (!(Test-Path "$piper\piper.exe")) { & "$PSScriptRoot\Build-Piper.ps1" }
foreach ($name in $piperFiles) {
    Copy-Item -LiteralPath "$piper\$name" -Destination $voice -Force
}
foreach ($file in $data) {
    $target = Join-Path $voice "espeak-ng-data\$file"
    New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
    Copy-Item -LiteralPath "$piper\espeak-ng-data\$file" -Destination $target -Force
}
foreach ($model in $models) {
    Copy-Item -LiteralPath (Get-Dependency $model.File) -Destination $voice -Force
}

Expand-Dependency 'float.tar.bz2' $kokoro 1 'kokoro-multi-lang-v1_0/model.onnx'
Expand-Dependency 'kokoro-int8-multi-lang-v1_0.tar.bz2' $kokoro 1 @(
    'kokoro-int8-multi-lang-v1_0/voices.bin', 'kokoro-int8-multi-lang-v1_0/tokens.txt'
)
Expand-Dependency "$sherpa.tar.bz2" "$projectRoot\build\sherpa" 0 @(
    "$sherpa/lib/sherpa-onnx-c-api.lib", "$sherpa/lib/sherpa-onnx-c-api.dll",
    "$sherpa/lib/onnxruntime.dll", "$sherpa/lib/onnxruntime_providers_shared.dll"
)
Copy-Item -LiteralPath (Get-Dependency 'c-api.h') -Destination "$projectRoot\build\sherpa" -Force
foreach ($dll in $sherpaFiles) {
    Copy-Item -LiteralPath "$projectRoot\build\sherpa\$sherpa\lib\$dll" -Destination $kokoro -Force
}
Write-Host "Restored the speech engines and models in $voice"
