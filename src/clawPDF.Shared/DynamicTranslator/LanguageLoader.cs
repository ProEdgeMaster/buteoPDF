using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ButeoPDF.Shared.DynamicTranslator
{
    public class LanguageLoader
    {
        private readonly IList<Language> _languages;

        public LanguageLoader(IEnumerable<string> searchFolders)
        {
            if (searchFolders != null)
            {
                foreach (var candidate in searchFolders)
                {
                    if (string.IsNullOrEmpty(candidate))
                        continue;

                    var fullPath = Path.GetFullPath(candidate);
                    if (Directory.Exists(fullPath) && Directory.EnumerateFiles(fullPath, "*.ini").Any())
                    {
                        TranslationFolder = fullPath;
                        break;
                    }
                }
            }

            _languages = !string.IsNullOrEmpty(TranslationFolder)
                ? Translator.FindTranslations(TranslationFolder)
                : new List<Language>();
        }

        public string TranslationFolder { get; }

        public Language FindBestLanguage(CultureInfo culture)
        {
            if (culture == null || _languages.Count == 0)
                return null;

            var exactMatch = _languages.FirstOrDefault(l =>
                string.Equals(l.Iso2, culture.Name, StringComparison.OrdinalIgnoreCase));
            if (exactMatch != null)
                return exactMatch;

            var twoLetter = culture.TwoLetterISOLanguageName;
            if (!string.IsNullOrEmpty(twoLetter))
            {
                var prefixMatch = _languages.FirstOrDefault(l =>
                    string.Equals(l.Iso2, twoLetter, StringComparison.OrdinalIgnoreCase) ||
                    l.Iso2.StartsWith(twoLetter + "-", StringComparison.OrdinalIgnoreCase));
                if (prefixMatch != null)
                    return prefixMatch;
            }

            return _languages.FirstOrDefault(l =>
                string.Equals(l.CommonName, "English", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileNameWithoutExtension(l.FileName), "English", StringComparison.OrdinalIgnoreCase));
        }

        public string GetTranslationFile(string languageName)
        {
            var found = GetTranslationFileIfExists(languageName);
            if (found != null)
                return found;

            return GetTranslationFileIfExists("English");
        }

        public string GetTranslationFileIfExists(string languageName)
        {
            if (string.IsNullOrEmpty(TranslationFolder) || string.IsNullOrEmpty(languageName))
                return null;

            var match = _languages.FirstOrDefault(l =>
                string.Equals(l.CommonName, languageName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileNameWithoutExtension(l.FileName), languageName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(l.FileName, languageName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(l.Iso2, languageName, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                var path = Path.Combine(TranslationFolder, match.FileName);
                if (File.Exists(path))
                    return path;
            }

            var directCandidate = Path.Combine(TranslationFolder,
                languageName.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ? languageName : languageName + ".ini");
            if (File.Exists(directCandidate))
                return directCandidate;

            return null;
        }
    }
}
