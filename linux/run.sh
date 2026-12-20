#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "$0")/.."

if [[ $(uname -sm) != 'Linux x86_64' ]]; then
    echo 'MyVoice currently supports x86-64 Linux.' >&2
    exit 1
fi
for tool in dotnet g++ curl sha256sum awk unzip tar bzip2; do
    command -v "$tool" >/dev/null || { echo "Missing $tool. See linux/README.md." >&2; exit 1; }
done

if [[ "$#" -gt 0 && ( "$#" -ne 1 || "$1" != --build ) ]]; then
    echo 'Usage: bash linux/run.sh [--build]' >&2
    exit 1
fi

if [[ "$#" == 0 ]]; then
    for tool in pw-loopback pw-cat pw-dump; do
        command -v "$tool" >/dev/null || { echo "Missing $tool. Install the PipeWire tools first." >&2; exit 1; }
    done
fi

app="$PWD/build/linux"
voice="$app/voice"
host="$voice/kokoro"
cache="$PWD/build/downloads"
mkdir -p "$host" "$cache"

fetch() {
    local file=$1 entry hash url
    entry=$(awk -F, -v file="$file" '$2 == file { print $3, $4 }' tools/Build/dependencies.csv linux/dependencies.csv)
    read -r hash url <<< "$entry"
    [[ "$hash" =~ ^[A-F0-9]{64}$ && "$url" == https://* ]] || { echo "Missing dependency: $file" >&2; exit 1; }
    local target="$cache/$file"
    if [[ ! -f "$target" ]]; then
        echo "Downloading $file"
        curl -q --fail --location --proto '=https' --retry 3 --connect-timeout 20 --speed-time 60 \
            --speed-limit 512 --output "$target.part" "$url"
        target="$target.part"
    fi
    if ! printf '%s  %s\n' "$hash" "$target" | sha256sum --check --status; then
        echo "Checksum error for $target. Check the download before retrying." >&2
        exit 1
    fi
    if [[ "$target" != "$cache/$file" ]]; then mv -- "$target" "$cache/$file"; fi
}

piper=piper_linux_x86_64.tar.gz
sherpa=sherpa-onnx-v2.0.4-linux-x64-shared-lib.tar.bz2
kokoro=kokoro-int8-multi-lang-v1_0.tar.bz2
version=$(sha256sum tools/Build/dependencies.csv linux/dependencies.csv linux/run.sh)
if [[ ! -f "$app/voices.version" || $(cat "$app/voices.version") != "$version" ||
      ! -x "$voice/piper" || ! -f "$host/model.onnx" || ! -f "$host/libsherpa-onnx-c-api.so" ||
      ! -f "$voice/IpaDic/sys.dic" || ! -f "$cache/c-api.h" || ! -f "$host/voices.bin" ||
      ! -f "$voice/en_US-ljspeech-high.onnx" || ! -f "$voice/ru_RU-natasha-medium.onnx" ||
      ! -f "$voice/ru_RU-denis-medium.onnx" ]]; then
    for file in "$piper" "$sherpa" c-api.h ipadic.zip float.tar.bz2 "$kokoro" \
                en_US-ljspeech-high.onnx ru_RU-natasha-medium.onnx ru_RU-denis-medium.onnx; do
        fetch "$file"
    done
    echo 'Preparing the 22 offline voices…'
    tar -xzf "$cache/$piper" -C "$voice" --strip-components=1
    tar -xjf "$cache/$sherpa" -C "$host" --strip-components=2 --wildcards '*/lib/*.so'
    tar -xjf "$cache/float.tar.bz2" -C "$host" --strip-components=1 kokoro-multi-lang-v1_0/model.onnx
    tar -xjf "$cache/$kokoro" -C "$host" --strip-components=1 \
        kokoro-int8-multi-lang-v1_0/{voices.bin,tokens.txt}
    mkdir -p "$voice/IpaDic"
    unzip -oqj "$cache/ipadic.zip" 'content/IpaDic/*' -d "$voice/IpaDic"
    cp "$cache"/{en_US-ljspeech-high,ru_RU-natasha-medium,ru_RU-denis-medium}.onnx "$voice/"
    printf '%s\n' "$version" > "$app/voices.version"
fi

cp voice/*.onnx*.json voice/MODEL_CARD.txt "$voice/"
cp -r voice/licenses "$voice/"
cp LICENSE THIRD_PARTY_NOTICES.md "$app/"
g++ -O2 -std=c++17 -I"$cache" src/VoiceHost/VoiceHost.cpp -L"$host" \
    -Wl,-rpath,'$ORIGIN' -Wl,-rpath-link,"$host" -lsherpa-onnx-c-api -ldl -o "$host/VoiceHost"
dotnet publish linux/MyVoice.csproj -c Release -r linux-x64 --self-contained true -o "$app"
if [[ "$#" == 0 ]]; then
    exec "$app/MyVoice"
fi
