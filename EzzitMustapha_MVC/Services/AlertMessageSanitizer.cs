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
        private static readonly Regex InlineSpaces = new(@"[ \t\f\v]{2,}", RegexOptions.Compiled);
        private static readonly Regex ManyNewLines = new(@"\n{3,}", RegexOptions.Compiled);

        public static string Clean(string? message, out bool masked)
        {
            return Clean(message, MaxLength, out masked);
        }

        // Même nettoyage avec une autre longueur maximale (forum : titre 150, texte 4000, commentaire 1000).
        // keepLineBreaks : garde les paragraphes (au plus une ligne vide de suite) au lieu de tout mettre sur une ligne.
        public static string Clean(string? message, int maxLength, out bool masked, bool keepLineBreaks = false)
        {
            masked = false;
            if (string.IsNullOrWhiteSpace(message)) return "";

            var text = Tags.Replace(message, " ");
            text = text.Replace("<", " ").Replace(">", " ");

            var before = text;
            text = Emails.Replace(text, Mask);
            text = Urls.Replace(text, Mask);
            text = Phones.Replace(text, MaskPhone);
            masked = text != before;

            if (keepLineBreaks)
            {
                text = text.Replace("\r\n", "\n").Replace('\r', '\n');
                text = InlineSpaces.Replace(text, " ");
                text = string.Join("\n", text.Split('\n').Select(line => line.Trim()));
                text = ManyNewLines.Replace(text, "\n\n").Trim();
            }
            else
            {
                text = Spaces.Replace(text, " ").Trim();
            }
            return text.Length > maxLength ? text.Substring(0, maxLength) : text;
        }

        // Appelée par Phones.Replace pour chaque suite qui ressemble à un numéro : masquée à partir de 8 chiffres
        private static string MaskPhone(Match m)
        {
            if (CountDigits(m.Value) >= 8) return Mask;
            return m.Value;
        }

        private static int CountDigits(string value)
        {
            return value.Count(char.IsDigit);
        }
    }
}
