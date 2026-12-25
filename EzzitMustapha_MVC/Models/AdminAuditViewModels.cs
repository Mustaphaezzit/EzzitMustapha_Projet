using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Journal d'audit (Admin seulement, lecture seule) : libellés affichés pour les codes enregistrés en base.
    public static class AdminAuditDisplay
    {
        // Codes proposés dans le filtre « Action » (et seuls acceptés par le contrôleur)
        public static readonly string[] Actions =
        {
            "VehicleApproved", "VehicleRejected", "VehicleResubmitted", "VehicleDeleted", "QrRegenerated",
            "AlertReportedAsAbuse", "ReportActioned", "ReportDismissed",
            "ScannerSessionBanned", "ScannerSessionUnbanned",
            "UserBlocked", "UserUnblocked", "UserUpdated", "UserDeleted", "UserRestored", "UserPurged",
            "UserLocked", "UserUnlocked", "UserRoleChanged",
            "AccountExported", "AccountDeleted", "DataPurged"
        };

        // Objets proposés dans le filtre « Objet »
        public static readonly string[] Entities = { "User", "Vehicle", "VehicleAlert", "Report", "ScannerSession", "System" };

        public static string ActionLabel(string action)
        {
            switch (action)
            {
                case "VehicleApproved": return "Véhicule validé";
                case "VehicleRejected": return "Carte grise refusée";
                case "VehicleResubmitted": return "Carte grise renvoyée";
                case "VehicleDeleted": return "Véhicule supprimé";
                case "QrRegenerated": return "QR Code régénéré";
                case "AlertReportedAsAbuse": return "Alerte signalée comme abus";
                case "ReportActioned": return "Signalement confirmé";
                case "ReportDismissed": return "Signalement classé";
                case "ScannerSessionBanned": return "Scanner bloqué";
                case "ScannerSessionUnbanned": return "Scanner débloqué";
                case "UserBlocked": return "Compte désactivé";
                case "UserUnblocked": return "Compte activé";
                case "UserUpdated": return "Compte modifié";
                case "UserDeleted": return "Compte mis à la corbeille";
                case "UserRestored": return "Compte restauré";
                case "UserPurged": return "Compte supprimé définitivement";
                case "UserLocked": return "Compte verrouillé";
                case "UserUnlocked": return "Compte déverrouillé";
                case "UserRoleChanged": return "Rôle modifié";
                case "AccountExported": return "Données exportées";
                case "AccountDeleted": return "Compte supprimé";
                case "DataPurged": return "Purge des données anciennes";
                default: return action;
            }
        }

        public static string ActionIcon(string action)
        {
            switch (action)
            {
                case "VehicleApproved": return "badge-check";
                case "VehicleRejected": return "file-x";
                case "VehicleResubmitted": return "file-up";
                case "VehicleDeleted": return "trash-2";
                case "QrRegenerated": return "qr-code";
                case "AlertReportedAsAbuse": return "flag";
                case "ReportActioned": return "shield-alert";
                case "ReportDismissed": return "shield-check";
                case "ScannerSessionBanned": return "ban";
                case "ScannerSessionUnbanned": return "unlock";
                case "UserBlocked": return "user-x";
                case "UserUnblocked": return "user-check";
                case "UserUpdated": return "user-pen";
                case "UserDeleted": return "trash-2";
                case "UserRestored": return "undo-2";
                case "UserPurged": return "user-minus";
                case "UserLocked": return "lock";
                case "UserUnlocked": return "lock-open";
                case "UserRoleChanged": return "shield";
                case "AccountExported": return "download";
                case "AccountDeleted": return "user-minus";
                case "DataPurged": return "eraser";
                default: return "circle-dot";
            }
        }

        // Décision prise contre quelqu'un : affichée en rouge
        public static bool IsDanger(string action)
        {
            switch (action)
            {
                case "VehicleRejected":
                case "ReportActioned":
                case "ScannerSessionBanned":
                case "UserBlocked":
                case "UserDeleted":
                case "UserPurged":
                case "UserLocked":
                case "AccountDeleted":
                    return true;
                default:
                    return false;
            }
        }

        public static string EntityLabel(string entity)
        {
            switch (entity)
            {
                case "User": return "Comptes";
                case "Vehicle": return "Véhicules";
                case "VehicleAlert": return "Alertes";
                case "Report": return "Signalements";
                case "ScannerSession": return "Scanners";
                case "System": return "Système";
                default: return entity;
            }
        }

        public static string RoleLabel(UserRole role)
        {
            if (role == UserRole.Admin) return "Admin";
            if (role == UserRole.Moderator) return "Modérateur";
            return "Utilisateur";
        }
    }

    // Une entrée du journal, avec le nom de son auteur
    public class AdminAuditItem
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Action { get; set; } = "";
        public string EntityName { get; set; } = "";
        public int? EntityId { get; set; }
        public string? Details { get; set; }
        public int? ActorId { get; set; }
        public string ActorName { get; set; } = "";      // vide = système, ou compte supprimé définitivement
        public UserRole? ActorRole { get; set; }
    }

    // Détail d'une entrée : l'entrée, l'objet visé et son historique, les actions récentes du même auteur
    public class AdminAuditDetailsViewModel
    {
        public AdminAuditItem Entry { get; set; } = new AdminAuditItem();
        public string? ActorEmail { get; set; }
        public bool ActorDeleted { get; set; }
        public string? TargetLabel { get; set; }
        public List<AdminAuditItem> SameObject { get; set; } = new List<AdminAuditItem>();
        public List<AdminAuditItem> SameActor { get; set; } = new List<AdminAuditItem>();
    }
}
