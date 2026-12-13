using System.Text.RegularExpressions;

namespace EzzitMustapha_MVC.Services
{
    // Nettoie le message d'une alerte : texte brut, sans coordonnées ni liens.
    // But : empêcher scanner et propriétaire d'échanger leurs coordonnées (anonymat des deux côtés).
    public static class AlertMessageSanitizer
    {
        public const int MaxLength = 300;
        private const string Mask = "[masqué]";

        private static readonly Regex Tags = new(@"<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Emails = new(@"[A-Za-z0-9._%+\-]+\s*(@|\(at\)|\[at\])\s*[A-Za-z0-9.\-]+\s*(\.|\(dot\))\s*[A-Za-z]{2,}", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Urls = new(@"(https?://|www\.)\S+|\b[\w\-]+\.(com|ma|net|org|fr|io|me|ly|co|info|app)\b(/\S*)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // 8 chiffres ou plus, éventuellement séparés par espaces, points, tirets ou parenthèses (+212 6.., 06 .., etc.)
        private static readonly Regex Phones = new(@"\+?\(?\d[\d\s.\-()]{6,}\d", RegexOptions.Compiled);
        private static readonly Regex Spaces = new(@"\s{2,}", RegexOptions.Compiled);

        public static string Clean(string? message, out bool masked)
        {
            masked = false;
            if (string.IsNullOrWhiteSpace(message)) return "";

            var text = Tags.Replace(message, " ");
            text = text.Replace("<", " ").Replace(">", " ");

            var before = text;
            text = Emails.Replace(text, Mask);
            text = Urls.Replace(text, Mask);
            text = Phones.Replace(text, m => CountDigits(m.Value) >= 8 ? Mask : m.Value);
            masked = text != before;

            text = Spaces.Replace(text, " ").Trim();
            return text.Length > MaxLength ? text[..MaxLength] : text;
        }

        private static int CountDigits(string value) => value.Count(char.IsDigit);
    }
}
