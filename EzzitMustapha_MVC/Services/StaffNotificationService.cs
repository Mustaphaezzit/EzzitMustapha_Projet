using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Services
{
    // Notifications de l'équipe (Admin + Modérateur) : carte grise à valider, nouveau signalement.
    // À appeler APRÈS le SaveChanges de l'action : si l'envoi échoue, l'action de l'utilisateur n'est jamais annulée.
    // Textes neutres : ni le contenu signalé, ni le nom, ni la plaque.
    public class StaffNotificationService
    {
        private readonly MyDbContext _myDb;
        private readonly NotificationPushService _push;
        private readonly ILogger<StaffNotificationService> _logger;

        public StaffNotificationService(MyDbContext myDb, NotificationPushService push, ILogger<StaffNotificationService> logger)
        {
            _myDb = myDb;
            _push = push;
            _logger = logger;
        }

        public void VehicleToReview(int vehicleId)
        {
            Notify("Carte grise à valider", "Un propriétaire attend la validation de son véhicule.",
                   NotificationReference.AdminVehicle, vehicleId);
        }

        public void NewReport(string what)
        {
            Notify("Nouveau signalement", "Un signalement (" + what + ") attend une décision.",
                   NotificationReference.AdminReports, null);
        }

        private void Notify(string title, string body, string referenceType, int? referenceId)
        {
            try
            {
                var staffIds = _myDb.Users
                    .Where(u => !u.IsDeleted && !u.IsBlocked && (u.Role == UserRole.Admin || u.Role == UserRole.Moderator))
                    .Select(u => u.Id)
                    .ToList();
                if (staffIds.Count == 0) return;

                foreach (var id in staffIds)
                {
                    _myDb.Notifications.Add(new Notification
                    {
                        UserId = id,
                        Type = NotificationType.System,
                        Channel = NotificationChannel.InApp,
                        Title = title,
                        Body = body,
                        ReferenceType = referenceType,
                        ReferenceId = referenceId
                    });
                }
                _myDb.SaveChanges();

                foreach (var id in staffIds)
                {
                    _push.PushNew(id, title);
                }
            }
            catch (Exception ex)
            {
                // Pas de contenu ni d'identité dans le log : le type de référence et le type d'erreur seulement
                _logger.LogWarning("Notification de l'équipe non envoyée ({Reference}, {Error})", referenceType, ex.GetType().Name);
            }
        }
    }
}
