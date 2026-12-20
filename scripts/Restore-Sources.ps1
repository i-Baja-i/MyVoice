param([string]$Destination = (Join-Path (Split-Path -Parent $PSScriptRoot) 'upstream'))
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Dependencies.ps1"

# Only ship Piper's native program. The notebooks, recordings and example
# voice are separate from the Windows engine and aren't part of this build.
Expand-Dependency 'piper-source.zip' "$Destination\piper" 1 @(
    'piper-2023.11.14-2/CMakeLists.txt', 'piper-2023.11.14-2/LICENSE.md',
    'piper-2023.11.14-2/VERSION', 'piper-2023.11.14-2/src/cpp',
    'piper-2023.11.14-2/.github/workflows/main.yml', 'piper-2023.11.14-2/README.md'
)
foreach ($name in 'phonemize','mecab','fmt','spdlog','sonic') {
    Expand-Dependency "$name-source.zip" "$Destination\$name" 1
}
# Windows may not let tar create Unix symlinks. Materialize the legacy
# include path as a copy and leave the cross-platform Sherpa tree archived.
Expand-Dependency 'espeak-source.zip' "$Destination\espeak" 1 @('--exclude', '*/src/include/espeak/speak_lib.h')
Copy-Item "$Destination\espeak\src\include\espeak-ng\speak_lib.h" "$Destination\espeak\src\include\espeak\speak_lib.h" -Force
Copy-Item -LiteralPath (Get-Dependency 'sherpa-source.zip') -Destination $Destination -Force
