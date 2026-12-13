using System.Security.Cryptography;

namespace EzzitMustapha_MVC.Services
{
    public static class VehicleService
    {

        public static string NormalizePlate(string? plate)
        {
            if (string.IsNullOrWhiteSpace(plate))
                return string.Empty;

            return new string(plate.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }


        public static string GenerateQrToken()
        {
            return Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        }
    }
}