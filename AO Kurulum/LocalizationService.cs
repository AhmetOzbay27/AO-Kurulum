using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AOKurulum
{
    public static class LocalizationService
    {
        private static readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool initialized;

        public static void Initialize(string locale)
        {
            if (initialized)
                return;
            initialized = true;
            string normalizedLocale = string.IsNullOrWhiteSpace(locale) ? "tr-TR" : locale.Trim();
            string path = Path.Combine(AppContext.BaseDirectory, "Localization", normalizedLocale + ".json");
            if (!File.Exists(path))
                return;
            string json = File.ReadAllText(path);
            Dictionary<string, string> parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (parsed == null)
                return;
            foreach (KeyValuePair<string, string> pair in parsed)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                    continue;
                values[pair.Key] = pair.Value ?? string.Empty;
            }
        }

        public static string Get(string key, string fallback = "")
        {
            if (string.IsNullOrWhiteSpace(key))
                return fallback;
            if (values.TryGetValue(key, out string value))
                return string.IsNullOrWhiteSpace(value) ? fallback : value;
            return fallback;
        }
    }
}
