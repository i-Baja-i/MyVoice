using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MyVoice
{
    internal sealed class PronunciationRules
    {
        readonly Dictionary<string, string> replacements =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Regex pattern;

        public PronunciationRules(string rules)
        {
            foreach (string line in (rules ?? "").Split('\n'))
            {
                if (String.IsNullOrWhiteSpace(line)) continue;

                int separator = line.IndexOf('=');
                string spelling = separator < 0 ? "" : line.Substring(0, separator).Trim();
                string pronunciation = line.Substring(separator + 1).Trim();
                if (spelling.Length == 0 || pronunciation.Length == 0)
                    throw new FormatException("Use one spelling = pronunciation per line.");

                replacements[spelling] = pronunciation;
            }

            if (replacements.Count == 0) return;

            // Try “New York” before “New”. Only match the original message.
            var phrases = replacements.Keys.OrderByDescending(key => key.Length).Select(Regex.Escape);
            pattern = new Regex(@"(?<!\w)(?:" + String.Join("|", phrases) + @")(?!\w)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public string Apply(string message)
        {
            return pattern == null ? message : pattern.Replace(message, match => replacements[match.Value]);
        }
    }
}
