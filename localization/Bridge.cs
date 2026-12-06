using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace JuiceChinese
{
    public static class Bridge
    {
        private static Dictionary<string, string> translations;
        private static TMP_FontAsset fallback;
        private static bool fontAttempted;
        private static TMP_FontAsset pixel;
        private static TMP_FontAsset comic;
        private static readonly HashSet<TMP_FontAsset> styledFonts = new HashSet<TMP_FontAsset>();
        private static readonly HashSet<string> audited = new HashSet<string>();
        private static readonly bool audit = Environment.GetEnvironmentVariable("JUICE_ZH_AUDIT") == "1";
        private static readonly Regex Cjk = new Regex(@"[　-ヿ㐀-鿿＀-￯]");
        private static readonly Regex Markup = new Regex(@"(<[/a-zA-Z][^>]*>)");
        private static readonly Regex OuterTag = new Regex(@"^(<b>|<i>|<color=[^>]+>|<size=[^>]+>)([\s\S]*)(</b>|</i>|</color>|</size>)$");
        private static readonly List<KeyValuePair<string, string>> prefixes = new List<KeyValuePair<string, string>>();
        private static readonly List<KeyValuePair<Regex, string>> templates = new List<KeyValuePair<Regex, string>>();
        private static readonly Regex Placeholder = new Regex(@"\{(\d+)(?::[^}]+)?\}");
        private static string DataDirectory { get { return Path.Combine(Application.dataPath, "Chinese"); } }

        public static List<TMP_FontAsset> AddFont(List<TMP_FontAsset> existing)
        {
            if (!fontAttempted)
            {
                fontAttempted = true;
                try
                {
                    Font font = Resources.Load<Font>("fonts/juice chinese");
                    if (font != null && font.HasCharacter('果') && font.HasCharacter('汁'))
                    {
                        fallback = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                        fallback.name = "Juice Chinese Fallback";
                        string missing;
                        if (fallback.TryAddCharacters("果汁银河，泡泡镇！", out missing))
                            Debug.Log("[JuiceChinese] Chinese font ready: " + font.name);
                        else
                            Debug.LogWarning("[JuiceChinese] Missing test glyphs: " + missing);
                    }
                    else Debug.LogWarning("[JuiceChinese] No Chinese font available.");
                }
                catch (Exception error) { Debug.LogWarning("[JuiceChinese] " + error.ToString()); }
            }
            if (fallback == null) return existing;
            if (existing == null) return new List<TMP_FontAsset> { fallback };
            if (!existing.Contains(fallback)) existing.Add(fallback);
            return existing;
        }

        private static void LoadDictionary()
        {
            translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(DataDirectory, "interface.tsv"), Encoding.UTF8))
                {
                    int divider = line.IndexOf('\t');
                    if (divider < 1 || line.StartsWith("# ", StringComparison.Ordinal)) continue;
                    string key = Unescape(line.Substring(0, divider));
                    string value = Unescape(line.Substring(divider + 1));
                    if (key[0] == '^')
                        prefixes.Add(new KeyValuePair<string, string>(key.Substring(1), value));
                    else if (key[0] == '~')
                        AddTemplate(key.Substring(1), value);
                    else
                        translations[key] = value;
                }
                prefixes.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
                Debug.Log("[JuiceChinese] Interface entries loaded: " + (translations.Count + prefixes.Count + templates.Count));
            }
            catch (Exception error) { Debug.LogWarning("[JuiceChinese] " + error.ToString()); }
        }

        private static void AddTemplate(string key, string value)
        {
            int last = 0;
            var pattern = new StringBuilder(@"\A");
            foreach (Match slot in Placeholder.Matches(key))
            {
                pattern.Append(Regex.Escape(key.Substring(last, slot.Index - last)));
                pattern.Append("(?<s").Append(slot.Groups[1].Value).Append(slot.Value.Contains(":") ? @">[0-9.,-]+)" : @">[\s\S]+?)");
                last = slot.Index + slot.Length;
            }
            pattern.Append(Regex.Escape(key.Substring(last))).Append(@"\z");
            templates.Add(new KeyValuePair<Regex, string>(new Regex(pattern.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), value));
        }

        private static string Unescape(string value)
        {
            return value.Replace(@"\r", "\r").Replace(@"\n", "\n");
        }

        private static TMP_FontAsset CreateStyle(string resource, string label)
        {
            Font source = Resources.Load<Font>(resource);
            if (source == null || !source.HasCharacter('果')) return null;
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 48, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (font == null) return null;
            font.name = label;
            if (label == "Juice Chinese Comic") font.boldStyle = 0;
            return font;
        }

        internal static TMP_FontAsset CaptionFont()
        {
            if (!fontAttempted) AddFont(null);
            return fallback;
        }

        private static void StyleFont(TMP_FontAsset primary)
        {
            if (primary == null || !styledFonts.Add(primary)) return;
            string name = primary.name ?? "";
            TMP_FontAsset style = null;
            if (name.IndexOf("5tall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("0xA000", StringComparison.OrdinalIgnoreCase) >= 0)
                style = pixel ?? (pixel = CreateStyle("fonts/juice pixel", "Juice Chinese Pixel"));
            else if (name.IndexOf("Redkost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Charybdis", StringComparison.OrdinalIgnoreCase) >= 0)
                style = comic ?? (comic = CreateStyle("fonts/juice comic", "Juice Chinese Comic"));
            if (style == null) return;
            var list = primary.fallbackFontAssetTable == null
                ? new List<TMP_FontAsset>() : new List<TMP_FontAsset>(primary.fallbackFontAssetTable);
            list.Insert(0, style);
            primary.fallbackFontAssetTable = list;
            Debug.Log("[JuiceChinese] Style " + style.name + " for " + primary.name);
        }

        public static string Render(TMP_Text component, string text)
        {
            if (String.IsNullOrEmpty(text)) return text;
            if (translations == null) LoadDictionary();
            string converted = Translate(text, 0);
            if (component == null) return converted;
            if (!Cjk.IsMatch(converted))
            {
                if (audit && converted == text && audited.Count < 3000 && text.Length <= 1100 &&
                    Regex.IsMatch(Markup.Replace(text, ""), "[A-Za-z]{3}") && audited.Add(text))
                    Debug.Log("[JuiceChinese/Audit] " + component.name + " | " + text.Replace("\n", "\\n").Replace("\r", ""));
                return converted;
            }
            TMP_InputField field = component.GetComponentInParent<TMP_InputField>(true);
            if (field != null && field.textComponent == component) return text;
            StyleFont(component.font);
            if (component.font != null &&
                (component.font.name.IndexOf("Redkost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 component.font.name.IndexOf("Charybdis", StringComparison.OrdinalIgnoreCase) >= 0))
                converted = converted.Replace("<b>", "").Replace("</b>", "");
            if (!component.richText || !(component is TextMeshProUGUI) ||
                converted.StartsWith("<size=", StringComparison.Ordinal))
                return converted;
            return Fit(component, converted);
        }

        private static string Fit(TMP_Text component, string text)
        {
            if (component.name == "Chinese Voice Captions" || component.enableAutoSizing)
                return text;
            string plain = Markup.Replace(text, "");
            if (plain.Length == 0) return text;

            Rect rect = component.rectTransform.rect;
            Vector4 margin = component.margin;
            float width = rect.width - Math.Max(0, margin.x) - Math.Max(0, margin.z);
            float height = rect.height - Math.Max(0, margin.y) - Math.Max(0, margin.w);
            var fitter = component.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            if (fitter != null && fitter.verticalFit != UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained)
                height = 0;
            int percentage = FontFit.Percentage(plain, component.fontSize, width, height, component.enableWordWrapping);
            return "<size=" + percentage + "%>" + text + "</size>";
        }

        private static string Translate(string text, int depth)
        {
            if (depth > 5) return text;
            string value;
            if (translations.TryGetValue(text, out value)) return value;
            string trimmed = text.Trim();
            if (trimmed.Length > 0 && trimmed.Length != text.Length && translations.TryGetValue(trimmed, out value))
                return text.Substring(0, text.IndexOf(trimmed, StringComparison.Ordinal)) + value
                     + text.Substring(text.IndexOf(trimmed, StringComparison.Ordinal) + trimmed.Length);
            if (trimmed.EndsWith(":", StringComparison.Ordinal)
                && translations.TryGetValue(trimmed.Substring(0, trimmed.Length - 1), out value))
                return value + "：";
            foreach (var pair in templates)
            {
                Match match = pair.Key.Match(text);
                if (match.Success)
                    return Placeholder.Replace(pair.Value, slot => Translate(match.Groups["s" + slot.Groups[1].Value].Value, depth + 1));
            }
            if (text.IndexOf('<') >= 0)
            {
                Match tag = OuterTag.Match(text);
                if (tag.Success)
                {
                    string open = tag.Groups[1].Value;
                    string close = tag.Groups[3].Value;
                    int equal = open.IndexOf('=');
                    string name = open.Substring(1, equal < 0 ? open.Length - 2 : equal - 1);
                    if (close == "</" + name + ">")
                        return open + Translate(tag.Groups[2].Value, depth + 1) + close;
                }
            }
            foreach (var pair in prefixes)
                if (text.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase))
                    return pair.Value + Translate(text.Substring(pair.Key.Length), depth + 1);
            int colon = text.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && colon < 42 && translations.TryGetValue(text.Substring(0, colon).Trim(), out value))
                return value + "：" + Translate(text.Substring(colon + 2), depth + 1);
            if (text.IndexOf('\n') >= 0 && text.Length < 1800)
            {
                string[] lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    lines[i] = Translate(lines[i], depth + 1);
                return String.Join("\n", lines);
            }
            if (text.IndexOf('<') >= 0 && text.Length < 2200)
            {
                string[] segments = Markup.Split(text);
                for (int i = 0; i < segments.Length; i += 2)
                    if (segments[i].Length > 0 && segments[i].Length < text.Length)
                        segments[i] = Translate(segments[i], depth + 1);
                return String.Concat(segments);
            }
            return text;
        }
    }
}
