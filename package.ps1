$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$stage = Join-Path $PSScriptRoot ('build\release-' + [guid]::NewGuid().ToString('N'))
$windows = Join-Path $stage 'windows'
$source = Join-Path $stage 'source'
$voices = @(
    'Bella','Heart','Nova','Sky','Sarah','Emma','Aoede','Jessica','Kore','Isabella',
    'Alpha','Tebukuro','Gongitsune','Nezumi','Natasha','LJ',
    'Alpha-JP','Kumo-JP','Natasha-RU','Denis-RU','Dora-ES','Alex-ES'
)
$metadata = @(
    'voice/MODEL_CARD.txt', 'voice/en_US-ljspeech-high.onnx.json',
    'voice/ru_RU-natasha-medium.onnx.json', 'voice/ru_RU-natasha-medium.onnx.ru.json',
    'voice/ru_RU-denis-medium.onnx.json'
)
$licenses = @(
    'denis-MODEL_CARD','natasha-MODEL_CARD','Sources','eSpeak-APACHE','eSpeak-BSD','eSpeak-NG','eSpeak-UCD',
    'fmt','Kokoro','LibNMeCab-LGPL','LibNMeCab-Notices','libtashkeel','nlohmann-json',
    'ONNX-Kokoro-Notices','ONNX-Kokoro','ONNX-Notices','ONNX-Runtime','Piper-Phonemize','Piper',
    'Sherpa-ONNX','spdlog','uni-algo','utf8cpp'
)
$common = @('Start here.txt','LICENSE','THIRD_PARTY_NOTICES.md') + $metadata
foreach ($name in $licenses) { $common += "voice/licenses/$name.txt" }

function Copy-ReleaseFile([string]$File, [string]$Root) {
    $target = Join-Path $Root $File
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    Copy-Item -LiteralPath $File -Destination $target
}

function New-Archive([string]$Name, [string]$Folder) {
    $zip = Join-Path $stage $Name
    $items = Get-ChildItem -LiteralPath $Folder -Force -Name
    & tar.exe -a -cf $zip -C $Folder @items
    if ($LASTEXITCODE) { throw "Could not create $Name" }
    $entries = & tar.exe -tf $zip
    if ($LASTEXITCODE -or $entries -match '(^|/)(\.git/|.*\.(pfx|pem|key|pdb|sys|cab|cat)$)') {
        throw "Check contents of $Name"
    }
    foreach ($file in $common) {
        if ($entries -notcontains $file) { throw "$Name is missing $file" }
    }
    return $entries
}

# Only package the files listed here. The working folder may contain personal voice packs.
& .\scripts\Restore-Voices.ps1 -Destination $windows
foreach ($file in $common) {
    Copy-ReleaseFile $file $windows
    Copy-ReleaseFile $file $source
}
Copy-ReleaseFile 'MyVoice.exe' $windows
Copy-ReleaseFile 'voice/kokoro/VoiceHost.exe' $windows
New-Item -ItemType Directory -Path "$windows\voice\samples" | Out-Null
foreach ($name in $voices) {
    $wav = Get-Item -LiteralPath "build\samples\$name.wav"
    if ($wav.Length -le 44) { throw "Empty preview for $name" }
    Copy-Item -LiteralPath $wav.FullName -Destination "$windows\voice\samples"
}

$project = @('.gitignore','.gitattributes','.github/workflows/windows.yml','README.md',
    'BUILDING.md','MyVoice.sln','build.ps1','package.ps1','src/Directory.Build.props',
    'scripts/dependencies.csv','scripts/espeak-files.txt')
foreach ($folder in 'src/MyVoice','src/MyVoice/Localization','src/VoiceHost','scripts') {
    $project += Get-ChildItem -LiteralPath $folder -File |
        Where-Object Extension -in '.csproj','.vcxproj','.cs','.cpp','.h','.xaml','.resx','.md','.ps1' |
        ForEach-Object { "$folder/$($_.Name)" }
}
foreach ($file in $project | Sort-Object -Unique) { Copy-ReleaseFile $file $source }

$files = New-Archive 'MyVoice-Windows.zip' $windows
if (@($files -match '^voice/samples/.+\.wav$').Count -ne $voices.Count -or
    $files -match '(?i)irina|/(vcruntime|msvcp)\d+.*\.dll$|\.inf$') { throw 'Unexpected Windows payload' }
foreach ($file in 'MyVoice.exe','LibNMeCab.dll','voice/espeak-ng-data/en_dict','voice/piper.exe',
    'voice/kokoro/VoiceHost.exe','voice/kokoro/model.onnx','voice/IpaDic/COPYING','voice/IpaDic/sys.dic') {
    if ($files -notcontains $file) { throw "Missing $file" }
}
& .\scripts\Restore-Sources.ps1 -Destination "$source\upstream"
$files = New-Archive 'MyVoice-Source.zip' $source
$projectFiles = $files -notmatch '^upstream/'
if ($projectFiles -match '(^|/)tests?/|Tests?\.(cs|cpp|ps1|exe)$') {
    throw 'Local tests found in the source archive'
}
foreach ($file in 'MyVoice.sln','src/Directory.Build.props','src/MyVoice/MyVoice.csproj','src/MyVoice/App.cs',
    'src/VoiceHost/VoiceHost.vcxproj','src/VoiceHost/VoiceHost.cpp','upstream/piper/src/cpp/main.cpp',
    'upstream/espeak/COPYING','upstream/phonemize/src/phonemize.cpp',
    'upstream/mecab/src/LibNMeCab/LibNMeCab.csproj','upstream/sherpa-source.zip') {
    if ($files -notcontains $file) { throw "Source bundle is missing $file" }
}

$assets = 'MyVoice-Windows.zip','MyVoice-Source.zip'
foreach ($name in $assets) {
    Copy-Item -LiteralPath (Join-Path $stage $name) -Destination $PSScriptRoot -Force
}
$assets | ForEach-Object { (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant() + '  ' + $_ } |
    Set-Content -LiteralPath SHA256SUMS.txt -Encoding Ascii
Get-Item -LiteralPath $assets
$resolved = (Resolve-Path -LiteralPath $stage).Path
if ((Split-Path $resolved) -eq "$PSScriptRoot\build" -and (Split-Path $resolved -Leaf) -match '^release-[a-f0-9]{32}$') {
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
