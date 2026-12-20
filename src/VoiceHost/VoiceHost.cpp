#define NOMINMAX
#ifdef _WIN32
#include <windows.h>
#include <fcntl.h>
#include <io.h>
#else
#include <iconv.h>
#include <dlfcn.h>
#include <thread>
#endif
#include <cstring>
#include <cstdint>
#include <cstdio>
#include <algorithm>
#include <cmath>
#include <string>
#include <vector>
#include "c-api.h"

// The helper runs in voice/kokoro, isolated from Piper's older ONNX Runtime.
// UTF-8 requests are a speaker ID, a speed percentage and one line of text.
// Responses are a little-endian byte count followed by mono PCM16 at 22050 Hz.
using Init = int(*)(int,int,const char*,int);
using Select = int(*)(const char*);
using Phonemes = const char*(*)(const void**,int,int,int*);
static Select selectVoice;
static Phonemes phonemes;

static void replace(std::string& value, const std::string& from, const std::string& to) {
    for (size_t i = 0; (i = value.find(from, i)) != std::string::npos; i += to.size())
        value.replace(i, from.size(), to);
}

static std::vector<int32_t> codepoints(const std::string& ipa) {
    if (ipa.empty()) return {};
#ifdef _WIN32
    std::wstring chars(ipa.size(), 0);
    int n = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, ipa.data(),
                                static_cast<int>(ipa.size()), chars.data(), static_cast<int>(chars.size()));
    return std::vector<int32_t>(chars.begin(), chars.begin() + n);
#else
    auto converter = iconv_open("UTF-32LE", "UTF-8");
    if (converter == (iconv_t)-1) return {};
    std::vector<int32_t> chars(ipa.size());
    char* input = const_cast<char*>(ipa.data());
    char* output = reinterpret_cast<char*>(chars.data());
    size_t remaining = ipa.size(), space = chars.size() * sizeof(int32_t);
    auto result = iconv(converter, &input, &remaining, &output, &space);
    iconv_close(converter);
    if (result == static_cast<size_t>(-1)) return {};
    chars.resize(chars.size() - space / sizeof(int32_t));
    return chars;
#endif
}

static std::vector<int32_t> pronounce(const char* text, int speaker) {
    const bool spanish = speaker == 28 || speaker == 29;
    const bool uk = speaker >= 20 && speaker <= 23;
    if (selectVoice(spanish ? "es" : uk ? "en" : "en-us") != 0) return {};
    const void* cursor = text;
    std::string ipa;
    while (cursor && *static_cast<const char*>(cursor)) {
        int ending = 0;
        auto before = cursor;
        const char* clause = phonemes(&cursor, 1, 2, &ending);
        if (!clause || before == cursor) break;
        if (!*clause) continue;
        if (!ipa.empty()) ipa += ' ';
        ipa += clause;
        switch (ending & 0x7000) {
            case 0x2000: ipa += '?'; break;
            case 0x3000: ipa += '!'; break;
            case 0x1000: ipa += ','; break;
            default: ipa += (ending & 0x80000) ? '.' : ','; break;
        }
    }
    if (spanish) {
        replace(ipa, "tʃ", "ʧ");
        return codepoints(ipa);
    }
    // Collapse IPA diphthongs and affricates to the model's single tokens.
    replace(ipa, "aɪ", "I"); replace(ipa, "aʊ", "W");
    replace(ipa, "eɪ", "A"); replace(ipa, "ɔɪ", "Y");
    replace(ipa, "oʊ", "O"); replace(ipa, "əʊ", "Q");
    replace(ipa, "dʒ", "ʤ"); replace(ipa, "tʃ", "ʧ");
    replace(ipa, "ɚ", "əɹ"); replace(ipa, "ɐ", "ə");
    replace(ipa, "n̩", "ᵊn"); replace(ipa, "l̩", "ᵊl");
    replace(ipa, "ɾ", "T"); replace(ipa, "ʔ", "t");
    // An unstressed first-person pronoun can disappear after a pause.
    if (ipa.rfind("I",0) == 0) ipa.insert(0,"ˈ");
    replace(ipa," I"," ˈI");
    if (!uk) {
        replace(ipa, "ɜːɹ", "ɜɹ"); replace(ipa, "ɜː", "ɜɹ");
        replace(ipa, "ː", "");
    }
    if (ipa.empty()) return {};
    return codepoints(ipa);
}

static std::vector<int16_t> synthesize(const SherpaOnnxOfflineTts* tts, const char* text,
                                        int speaker, int speed, bool japanese) {
    if (speaker < 0 || speaker > 41 || speed < 50 || speed > 170) return {};
    // Alpha also has an English accent mode. Only Japanese requests arrive as phonemes.
    auto phones = japanese ? codepoints(text) : pronounce(text, speaker);
    if (phones.empty()) return {};
    SherpaOnnxGenerationConfig gen{};
    gen.sid = speaker;
    gen.speed = speed / 100.0f;
    gen.silence_scale = 0.85f;
    int32_t length = static_cast<int32_t>(phones.size());
    gen.phoneme_codepoints = phones.data();
    gen.phoneme_codepoints_lens = &length;
    gen.phoneme_codepoints_num_sentences = 1;
    const auto* wave = SherpaOnnxOfflineTtsGenerateWithConfig(tts, "", &gen, nullptr, nullptr);
    if (!wave) return {};
    std::vector<int16_t> pcm;
    if (wave->n > 0 && wave->sample_rate == 24000 && wave->n <= 24000*180) {
        pcm.resize(static_cast<size_t>(wave->n)*147/160);
        float peak = 0.0f;
        for (int i=0; i<wave->n; ++i) peak = std::max(peak,std::abs(wave->samples[i]));
        const float gain = std::min(2.0f,0.92f/std::max(0.01f,peak));
        for (size_t i=0; i<pcm.size(); ++i) {
            size_t at = i*160/147;
            float t = (i*160 % 147)/147.0f;
            float sample = wave->samples[at]*(1-t)+wave->samples[std::min(at+1,size_t(wave->n-1))]*t;
            pcm[i] = static_cast<int16_t>(std::clamp(sample*gain, -1.0f, 1.0f)*32767.0f);
        }
    }
    SherpaOnnxDestroyOfflineTtsGeneratedAudio(wave);
    return pcm;
}

int main() {
#ifdef _WIN32
    const int processors = static_cast<int>(GetActiveProcessorCount(ALL_PROCESSOR_GROUPS));
    _setmode(_fileno(stdout), _O_BINARY);
    auto dll = LoadLibraryW(L"..\\espeak-ng.dll");
    if (!dll) return 2;
    auto init = reinterpret_cast<Init>(GetProcAddress(dll, "espeak_Initialize"));
    selectVoice = reinterpret_cast<Select>(GetProcAddress(dll, "espeak_SetVoiceByName"));
    phonemes = reinterpret_cast<Phonemes>(GetProcAddress(dll,"espeak_TextToPhonemesWithTerminator"));
#else
    const int processors = static_cast<int>(std::thread::hardware_concurrency());
    auto dll = dlopen("../libespeak-ng.so.1", RTLD_NOW | RTLD_LOCAL);
    if (!dll) return 2;
    auto init = reinterpret_cast<Init>(dlsym(dll, "espeak_Initialize"));
    selectVoice = reinterpret_cast<Select>(dlsym(dll, "espeak_SetVoiceByName"));
    phonemes = reinterpret_cast<Phonemes>(dlsym(dll, "espeak_TextToPhonemesWithTerminator"));
#endif
    if (!init || !selectVoice || !phonemes || init(2,0,"..",0x8000) < 0) return 3;

    SherpaOnnxOfflineTtsConfig cfg{};
    cfg.model.kokoro.model = "model.onnx";
    cfg.model.kokoro.tokens = "tokens.txt";
    cfg.model.kokoro.voices = "voices.bin";
    cfg.model.kokoro.length_scale = 1;
    cfg.model.num_threads = std::clamp(processors/3,1,4);
    cfg.model.provider = "cpu";
    cfg.max_num_sentences = 1;
    cfg.silence_scale = 0.85f;
    const auto* tts = SherpaOnnxCreateOfflineTts(&cfg);
    if (!tts) return 4;
    char input[16384];
    while (fgets(input, sizeof(input), stdin)) {
        input[strcspn(input,"\r\n")] = 0;
        int speaker, speed;
        bool japanese = strncmp(input, "ja-", 3) == 0;
        const auto header = input + (japanese ? 3 : 0);
#ifdef _WIN32
        if (sscanf_s(header, "%d %d ", &speaker, &speed) != 2) break;
#else
        if (std::sscanf(header, "%d %d ", &speaker, &speed) != 2) break;
#endif
        auto first = strchr(input,' ');
        auto second = first ? strchr(first+1,' ') : nullptr;
        if (!second) break;
        auto audio = synthesize(tts, second+1, speaker, speed, japanese);
        auto size = static_cast<uint32_t>(audio.size()*sizeof(int16_t));
        if (!fwrite(&size, sizeof(size), 1, stdout)) break;
        if (size && fwrite(audio.data(),1,size,stdout)!=size) break;
        fflush(stdout);
    }
    SherpaOnnxDestroyOfflineTts(tts);
}
