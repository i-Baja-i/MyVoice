using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NMeCab.Specialized;

namespace MyVoice
{
    // IPADIC handles kanji and particles. Kokoro needs the sounds, not the spelling.
    internal sealed class Japanese : IDisposable
    {
        readonly MeCabIpaDicTagger tagger;
        static readonly Dictionary<char, string> Phones = BuildTable();
        static readonly string[] Digits = "ゼロ イチ ニ サン ヨン ゴ ロク ナナ ハチ キュー".Split(' ');
        static readonly string[] Letters = ("エー ビー シー ディー イー エフ ジー エイチ アイ ジェー ケー エル エム " +
            "エヌ オー ピー キュー アール エス ティー ユー ブイ ダブリュー エックス ワイ ゼット").Split(' ');

        public Japanese(string folder)
        {
            tagger = MeCabIpaDicTagger.Create(Path.Combine(folder, "IpaDic"));
        }

        static Dictionary<char, string> BuildTable()
        {
            const string kana = "アイウエオカキクケコガギグゲゴサシスセソザジズゼゾタチツテトダヂヅデド" +
                "ナニヌネノハヒフヘホバビブベボパピプペポマミムメモヤユヨラリルレロワヲンッーヴァィゥェォャュョ";
            string[] ipa = ("a i ɯ e o ka kʲi kɯ ke ko ɡa ɡʲi ɡɯ ɡe ɡo sa ɕi sɨ se so za ʥi zɨ ze zo " +
                "ta ʨi ʦɨ te to da ʥi zɨ de do na ɲi nɯ ne no ha çi ɸɯ he ho ba bʲi bɯ be bo " +
                "pa pʲi pɯ pe po ma mʲi mɯ me mo ja jɯ jo ɾa ɾʲi ɾɯ ɾe ɾo wa o ɴ ʔ ː vɯ a i ɯ e o ja jɯ jo").Split(' ');
            var table = new Dictionary<char, string>();
            for (int i = 0; i < kana.Length; i++) table.Add(kana[i], ipa[i]);
            return table;
        }

        static void AppendReading(StringBuilder result, string reading)
        {
            foreach (char value in reading)
            {
                char c = value >= 'ぁ' && value <= 'ゖ' ? (char)(value + 96) : value;
                if (c >= '0' && c <= '9') { AppendReading(result, Digits[c - '0']); continue; }
                char upper = Char.ToUpperInvariant(c);
                if (upper >= 'A' && upper <= 'Z') { AppendReading(result, Letters[upper - 'A']); continue; }

                int last = result.Length - 1;
                if (last >= 0 && result[last] == 'i' && "ャュョェ".IndexOf(c) >= 0)
                {
                    result[last] = c == 'ャ' ? 'a' : c == 'ュ' ? 'ɨ' : c == 'ョ' ? 'o' : 'e';
                    continue;
                }
                if (last >= 0 && "ɯɨoe".IndexOf(result[last]) >= 0 && "ァィゥェォ".IndexOf(c) >= 0)
                {
                    if (result[last] == 'ɯ' && (last == 0 || result[last - 1] == ' ')) result[last] = 'w';
                    else result.Length--;
                }

                string phone;
                if (Phones.TryGetValue(c, out phone)) result.Append(phone);
                else if ("。.!?、,".IndexOf(c) >= 0) result.Append(c == '。' ? '.' : c == '、' ? ',' : c);
                else if (c >= '一' && c <= '鿿')
                    throw new FormatException("Unknown Japanese reading for " + c + ". Try spelling it in kana.");
            }
        }

        public string Pronounce(string text)
        {
            var result = new StringBuilder();
            foreach (var node in tagger.Parse(text.Normalize(NormalizationForm.FormKC)))
            {
                string reading = node.Pronounciation;
                if (String.IsNullOrEmpty(reading) || reading == "*") reading = node.Surface;
                if (result.Length > 0 && node.PartsOfSpeech != "助詞" && node.PartsOfSpeech != "助動詞" &&
                    node.PartsOfSpeech != "記号" && node.PartsOfSpeechSection1 != "接尾") result.Append(' ');
                AppendReading(result, reading);
            }
            return result.ToString().Trim();
        }

        public void Dispose() { tagger.Dispose(); }
    }
}
