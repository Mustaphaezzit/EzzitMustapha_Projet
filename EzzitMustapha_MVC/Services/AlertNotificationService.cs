using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;

namespace EzzitMustapha_MVC.Services
{
    // Prévient le propriétaire d'une nouvelle alerte :
    //  - toujours une notification interne (cloche) ;
    //  - un e-mail en plus pour Critique (même en heures silencieuses) et Haute (hors heures silencieuses) ;
    //  - au plus MaxEmailsPerHour e-mails d'alerte par propriétaire et par heure.
    // Jamais le message du passant dans l'e-mail. Une panne ici ne doit jamais faire échouer l'alerte.
    public class AlertNotificationService
    {
        private const int MaxEmailsPerHour = 5;

        private readonly MyDbContext _myDb;
        private readonly EmailService _emailService;
        private readonly NotificationPushService _push;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<AlertNotificationService> _logger;

        public AlertNotificationService(MyDbContext myDb, EmailService emailService, NotificationPushService push, IConfiguration config,
                                        IWebHostEnvironment env, ILogger<AlertNotificationService> logger)
        {
            _myDb = myDb;
            _emailService = emailService;
            _push = push;
            _config = config;
            _env = env;
            _logger = logger;
        }

        // À appeler APRÈS le SaveChanges de l'alerte. requestBaseUrl ne sert qu'en développement (voir BuildAlertLink).
        public void NotifyNewAlert(int alertId, string requestBaseUrl)
        {
            try
            {
                var data = _myDb.VehicleAlerts
                    .Where(a => a.Id == alertId)
                    .Select(a => new
                    {
                        a.Id,
                        a.Category,
                        a.Urgency,
                        a.Vehicle.Brand,
                        a.Vehicle.Model,
                        a.Vehicle.QuietHoursStart,
                        a.Vehicle.QuietHoursEnd,
                        OwnerId = a.Vehicle.OwnerId,
                        a.Vehicle.Owner.FullName,
                        a.Vehicle.Owner.Email,
                        a.Vehicle.Owner.EmailConfirmed,
                        a.Vehicle.Owner.IsBlocked
                    })
                    .FirstOrDefault();

                if (data is null) return;

                var vehicleName = $"{data.Brand} {data.Model}";
                var category = AlertDisplay.Category(data.Category).Label;
                var urgency = AlertDisplay.Urgency(data.Urgency).Label;

                // 1. Notification interne (toujours)
                var notification = new Notification
                {
                    UserId = data.OwnerId,
                    Type = NotificationType.NewAlert,
                    Channel = NotificationChannel.InApp,
                    Title = $"Nouvelle alerte : {category}",
                    Body = $"Urgence {urgency.ToLowerInvariant()} sur votre {vehicleName}. Ouvrez l'alerte pour lire le message.",
                    ReferenceType = NotificationReference.Alert,
                    ReferenceId = data.Id
                };
                _myDb.Notifications.Add(notification);
                _myDb.SaveChanges();

                // Cloche mise à jour tout de suite si le propriétaire a une page ouverte
                _push.PushNew(data.OwnerId, notification.Title);

                // 2. E-mail ?
                bool isCritical = data.Urgency == AlertUrgency.Critical;
                bool wantsEmail = isCritical
                                  || (data.Urgency == AlertUrgency.High && !IsInQuietHours(data.QuietHoursStart, data.QuietHoursEnd));

                if (!wantsEmail || data.IsBlocked || !data.EmailConfirmed || string.IsNullOrWhiteSpace(data.Email))
                    return;

                var since = DateTime.UtcNow.AddHours(-1);
                int sentLastHour = _myDb.Notifications.Count(n => n.UserId == data.OwnerId
                                                                  && n.Type == NotificationType.NewAlert
                                                                  && n.Channel == NotificationChannel.Email
                                                                  && n.SentAt > since);
                if (sentLastHour >= MaxEmailsPerHour)
                {
                    _logger.LogInformation("E-mail d'alerte non envoyé (limite horaire) pour l'utilisateur {UserId}", data.OwnerId);
                    return;
                }

                var link = BuildAlertLink(data.Id, requestBaseUrl);
                if (link is null)
                {
                    _logger.LogWarning("E-mail d'alerte non envoyé : App:BaseUrl n'est pas configurée");
                    return;
                }

                // 3. Envoi après le SaveChanges (aucune transaction ouverte), puis trace sur la notification
                _emailService.EnvoyerNouvelleAlerte(data.Email, data.FullName, vehicleName, category, urgency, isCritical, link);

                notification.Channel = NotificationChannel.Email;
                notification.SentAt = DateTime.UtcNow;
                _myDb.SaveChanges();
            }
            catch (Exception ex)
            {
                // Ni adresse ni contenu dans les logs : type d'erreur et identifiant seulement
                _logger.LogWarning("Notification de l'alerte {AlertId} incomplète ({Error})", alertId, ex.GetType().Name);
            }
        }

        // Heure locale du serveur ; une plage qui passe minuit (22:00 → 07:00) est gérée.
        public static bool IsInQuietHours(TimeOnly? start, TimeOnly? end)
        {
            if (start is null || end is null || start == end) return false;

            var now = TimeOnly.FromDateTime(DateTime.Now);
            return start < end
                ? now >= start && now < end
                : now >= start || now < end;
        }

        // Le lien de l'e-mail ne doit pas dépendre de l'en-tête Host envoyé par le passant (AllowedHosts = "*") :
        // on utilise App:BaseUrl ; à défaut, l'URL de la requête uniquement en développement.
        private string? BuildAlertLink(int alertId, string requestBaseUrl)
        {
            var baseUrl = _config["App:BaseUrl"];
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                if (!_env.IsDevelopment()) return null;
                baseUrl = requestBaseUrl;
            }

            return $"{baseUrl.TrimEnd('/')}/Alerts/Details/{alertId}";
        }
    }
}
