using System.Security.Cryptography;
using System.Text;

namespace EzzitMustapha_MVC.Services
{
    // Jeton d'accès du scanner à sa conversation (/c/{jeton}).
    // 32 octets aléatoires : pas besoin de sel, on stocke seulement le SHA-256 en base.
    public static class ConversationToken
    {
        public const int MaxLength = 64;

        public static string Create()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'); // base64url, 43 caractères
        }

        public static string Hash(string token)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(hash).ToLowerInvariant(); // 64 caractères
        }
    }
}
