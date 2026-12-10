namespace Nebula.Windows;
internal static class LanguagePreferenceStore
{
    private static readonly HashSet<string> SupportedLanguages =
    ["de-DE", "en-US", "ar", "fr", "tr", "am", "ru", "ce", "fa", "lv"];
    private static readonly string PreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NEBULA", "Windows", "language.txt");
    public static string? Load()
    {
        try
        {
            if (!File.Exists(PreferencePath)) return null;
            var language = File.ReadAllText(PreferencePath).Trim();
            return SupportedLanguages.Contains(language, StringComparer.OrdinalIgnoreCase) ? language : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
    public static void Save(string language)
    {
        if (!SupportedLanguages.Contains(language, StringComparer.OrdinalIgnoreCase)) return;
        var directory = Path.GetDirectoryName(PreferencePath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(PreferencePath, language);
    }
    public static string GetSystemLanguage()
    {
        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return language switch
        {
            "de" => "de-DE", "en" => "en-US",
            "ar" or "fr" or "tr" or "am" or "ru" or "ce" or "fa" or "lv" => language,
            _ => "de-DE"
        };
    }
}