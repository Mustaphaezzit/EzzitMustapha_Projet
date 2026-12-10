using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EzzitMustapha_MVC.Services
{
    public class OtpService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<OtpService> _logger;
        private static readonly HttpClient _http = new HttpClient();

        public OtpService(IConfiguration config, ILogger<OtpService> logger)
        {
            _config = config;
            _logger = logger;
        }

        public string GenererCodeOtp()
        {
            return RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        }

        public void EnvoyerOtp(string phoneNumber, string codeOtp)
        {
            var apiKey = _config["Brevo:ApiKey"]?.Trim();
            var sender = _config["Brevo:Sender"]?.Trim() ?? "Nbehni";

            _logger.LogWarning("=== [NBEHNI OTP] Numéro: {Phone} | Code: {Code} ===", phoneNumber, codeOtp);

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("Clé API Brevo manquante dans appsettings.Development.json.");
            }

            // Brevo attend le numéro sans le signe '+' (ex: "212655307241")
            var recipient = phoneNumber.TrimStart('+');
            var url = "https://api.brevo.com/v3/transactionalSMS/send";

            var payload = new
            {
                sender = sender,
                recipient = recipient,
                content = $"Nbehni : Votre code de verification est {codeOtp}. Valable 5 minutes.",
                type = "transactional"
            };

            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("api-key", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var response = _http.SendAsync(request).GetAwaiter().GetResult();
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("=== [BREVO ERREUR {Status}] {Body} ===", (int)response.StatusCode, body);
                throw new Exception($"Échec d'envoi SMS Brevo ({(int)response.StatusCode}).");
            }

            _logger.LogWarning("=== [BREVO REPONSE] {Body} ===", body);
        }
    }
}