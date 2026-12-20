# Every translation needs the same keys and placeholders as English.
$ErrorActionPreference = 'Stop'
$reference = @{}
foreach ($name in 'Strings.en', 'Strings.ja', 'Strings.ru', 'Strings.es', 'VoiceSamples') {
    $source = Join-Path $PSScriptRoot "$name.resx"
    [xml]$document = Get-Content -LiteralPath $source -Raw -Encoding UTF8
    $strings = @{}
    foreach ($entry in $document.root.data) {
        $key = [string]$entry.name
        $value = [string]$entry.value
        if ($strings.ContainsKey($key)) { throw "Duplicate key $key in $source" }
        if ([string]::IsNullOrWhiteSpace($value)) { throw "Empty value for $key in $source" }
        $strings[$key] = $value
        if ($name -eq 'VoiceSamples') {
            if ($value -notmatch '\{0\}' -or ($value.Replace('{0}', '') -match '[{}]')) {
                throw "Expected a voice name placeholder {0} in $key in $source"
            }
            continue
        }

        $argsUsed = [regex]::Matches($value, '\{\d+\}') | ForEach-Object { $_.Value } | Sort-Object
        if ($name -eq 'Strings.en') { $reference[$key] = $argsUsed -join ',' }
        elseif (!$reference.ContainsKey($key)) { throw "Unknown key $key in $source" }
        elseif ($reference[$key] -ne ($argsUsed -join ',')) { throw "Check placeholders for $key in $source" }
    }
    $required = if ($name -eq 'VoiceSamples') { 'en', 'ja', 'ru', 'es', 'fallback' } else { $reference.Keys }
    foreach ($key in $required) {
        if (!$strings.ContainsKey($key)) { throw "Missing key $key in $source" }
    }
}
