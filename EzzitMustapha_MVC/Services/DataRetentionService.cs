using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Services
{
    // Durées de conservation (loi 09-08), affichées aussi dans la politique de confidentialité.
    public static class RetentionPolicy
    {
        public const int ReadNotificationsMonths = 6;      // notifications lues : effacées
        public const int AlertTextMonths = 12;             // texte et position des alertes : effacés (la ligne reste pour les statistiques)
        public const int MessageMonths = 12;               // messages des conversations terminées : texte effacé
        public const int RejectedDocumentDays = 90;        // carte grise refusée ou véhicule supprimé : fichier effacé
        public const int ScannerSessionMonths = 12;        // empreinte d'une session de scan inactive : effacée
    }

    // Ce qui a été effacé par une purge
    public class PurgeResult
    {
        public int Notifications { get; set; }
        public int Alerts { get; set; }
        public int Messages { get; set; }
        public int Documents { get; set; }
        public int ScannerSessions { get; set; }

        public int Total()
        {
            return Notifications + Alerts + Messages + Documents + ScannerSessions;
        }

        public string Describe()
        {
            return "notifications " + Notifications + ", alertes " + Alerts + ", messages " + Messages
                   + ", documents " + Documents + ", sessions " + ScannerSessions;
        }
    }

    // Applique les durées de conservation. Lancé par un Admin depuis le tableau de bord
    // (pas de tâche de fond : le projet reste synchrone).
    public class DataRetentionService
    {
        public const string ErasedText = "[effacé après la durée de conservation]";

        private readonly MyDbContext _myDb;
        private readonly DocumentStorage _documents;
        private readonly ILogger<DataRetentionService> _logger;

        public DataRetentionService(MyDbContext myDb, DocumentStorage documents, ILogger<DataRetentionService> logger)
        {
            _myDb = myDb;
            _documents = documents;
            _logger = logger;
        }

        public PurgeResult Purge(int adminId)
        {
            var now = DateTime.UtcNow;
            var result = new PurgeResult();

            // 1. Notifications lues anciennes : effacées
            var notifLimit = now.AddMonths(-RetentionPolicy.ReadNotificationsMonths);
            var notifications = _myDb.Notifications
                .Where(n => n.IsRead && n.CreatedAt < notifLimit)
                .ToList();
            _myDb.Notifications.RemoveRange(notifications);
            result.Notifications = notifications.Count;

            // 2. Alertes anciennes : texte et position effacés
            var alertLimit = now.AddMonths(-RetentionPolicy.AlertTextMonths);
            var alerts = _myDb.VehicleAlerts
                .Where(a => a.CreatedAt < alertLimit && (a.OriginalMessage != ErasedText || a.Latitude != null))
                .ToList();
            foreach (var a in alerts)
            {
                a.OriginalMessage = ErasedText;
                a.AiProcessedMessage = ErasedText;
                a.Latitude = null;
                a.Longitude = null;
                a.UpdatedAt = now;
            }
            result.Alerts = alerts.Count;

            // 3. Messages des conversations fermées ou expirées : texte effacé
            var messageLimit = now.AddMonths(-RetentionPolicy.MessageMonths);
            var messages = _myDb.Messages
                .Where(m => m.SentAt < messageLimit && m.Content != ErasedText
                            && (m.Conversation.IsClosed || (m.Conversation.ExpiresAt != null && m.Conversation.ExpiresAt < now)))
                .ToList();
            foreach (var m in messages)
            {
                m.Content = ErasedText;
                m.UpdatedAt = now;
            }
            result.Messages = messages.Count;

            // 4. Cartes grises refusées depuis longtemps, ou d'un véhicule supprimé : fichier effacé
            var docLimit = now.AddDays(-RetentionPolicy.RejectedDocumentDays);
            var documents = _myDb.VehicleDocuments
                .Where(d => !d.IsDeleted && d.CreatedAt < docLimit
                            && (d.Vehicle.IsDeleted || d.Vehicle.VerificationStatus == VerificationStatus.Rejected))
                .ToList();
            var files = new List<string>();
            foreach (var d in documents)
            {
                if (!string.IsNullOrEmpty(d.FilePath)) files.Add(d.FilePath);
                d.SoftDelete();
            }
            result.Documents = documents.Count;

            // 5. Sessions de scan inactives et non bloquées : empreinte effacée
            var sessionLimit = now.AddMonths(-RetentionPolicy.ScannerSessionMonths);
            var sessions = _myDb.ScannerSessions
                .Where(s => s.LastSeenAt < sessionLimit && s.IpHash != ""
                            && (!s.IsBlacklisted || (s.BlacklistedUntil != null && s.BlacklistedUntil <= now)))
                .ToList();
            foreach (var s in sessions)
            {
                s.IpHash = "";
                s.UserAgentHash = "";
                s.UpdatedAt = now;
            }
            result.ScannerSessions = sessions.Count;

            var log = new AuditLog();
            log.UserId = adminId;
            log.Action = "DataPurged";
            log.EntityName = "System";
            log.Details = result.Describe();
            _myDb.AuditLogs.Add(log);
            _myDb.SaveChanges();

            // Fichiers effacés seulement après l'enregistrement
            foreach (var file in files)
            {
                try
                {
                    _documents.Delete(file);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Document non effacé pendant la purge ({Error})", ex.GetType().Name);
                }
            }

            _logger.LogInformation("Purge des données anciennes : {Result}", result.Describe());
            return result;
        }
    }
}
