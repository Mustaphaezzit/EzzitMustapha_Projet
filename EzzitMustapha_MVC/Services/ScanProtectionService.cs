using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace EzzitMustapha_MVC.Services
{
    // Anonymisation du scanner (hash de l'IP) et limites anti-abus en mémoire.
    // Les compteurs sont perdus au redémarrage : accepté pour ce projet.
    public class ScanProtectionService
    {
        // Limites (étape 07)
        public const int MaxAlertsPerIpPerHour = 5;
        public const int MaxAlertsPerVehiclePerHour = 10;
        public static readonly TimeSpan SessionVehicleCooldown = TimeSpan.FromMinutes(10);

        private readonly IMemoryCache _cache;
        private readonly string _salt;
        private static readonly object _lock = new();

        public ScanProtectionService(IMemoryCache cache, IConfiguration config)
        {
            _cache = cache;
            // Sel secret lu dans la configuration ("Scan:IpHashSalt" dans appsettings.json, ou Scan__IpHashSalt dans .env) : jamais en dur dans le code
            _salt = config["Scan:IpHashSalt"] ?? "";
        }

        // SHA-256(valeur + sel) : l'IP en clair n'est jamais stockée
        public string Hash(string? value)
        {
            if (string.IsNullOrWhiteSpace(_salt) || _salt.Length < 16)
                throw new InvalidOperationException("Configuration manquante : ajoutez \"Scan\": { \"IpHashSalt\": \"...\" } (au moins 16 caractères) dans appsettings.json.");

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes((value ?? "") + _salt));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        // Vérifie toutes les limites ; renvoie le délai d'attente si l'une est atteinte, sinon null.
        public TimeSpan? CheckLimits(string ipHash, int sessionId, int vehicleId)
        {
            lock (_lock)
            {
                // 1. Alertes envoyées depuis cette adresse IP dans l'heure
                TimeSpan? wait = Remaining($"scan:ip:{ipHash}", MaxAlertsPerIpPerHour);
                if (wait != null) return wait;

                // 2. Une alerte par session et par véhicule toutes les 10 minutes
                wait = Remaining($"scan:sv:{sessionId}:{vehicleId}", 1);
                if (wait != null) return wait;

                // 3. Alertes reçues par ce véhicule dans l'heure
                return Remaining($"scan:veh:{vehicleId}", MaxAlertsPerVehiclePerHour);
            }
        }

        // À appeler une fois l'alerte réellement créée
        public void RegisterAlert(string ipHash, int sessionId, int vehicleId)
        {
            lock (_lock)
            {
                Increment($"scan:ip:{ipHash}", TimeSpan.FromHours(1));
                Increment($"scan:sv:{sessionId}:{vehicleId}", SessionVehicleCooldown);
                Increment($"scan:veh:{vehicleId}", TimeSpan.FromHours(1));
            }
        }

        private TimeSpan? Remaining(string key, int max)
        {
            if (_cache.TryGetValue(key, out Window? window) && window != null && window.Count >= max)
            {
                var wait = window.EndsAt - DateTime.UtcNow;
                return wait > TimeSpan.Zero ? wait : null;
            }
            return null;
        }

        private void Increment(string key, TimeSpan duration)
        {
            if (!_cache.TryGetValue(key, out Window? window) || window is null || window.EndsAt <= DateTime.UtcNow)
            {
                window = new Window { EndsAt = DateTime.UtcNow.Add(duration) };
            }

            window.Count++;
            _cache.Set(key, window, window.EndsAt);
        }

        private class Window
        {
            public int Count { get; set; }
            public DateTime EndsAt { get; set; }
        }
    }
}
