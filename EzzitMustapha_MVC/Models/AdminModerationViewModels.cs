using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // File de modération (étape 10). Jamais de nom, d'e-mail ni de plaque : seulement ce qu'il faut pour décider.

    public class ModerationListViewModel
    {
        public bool ShowClosed { get; set; }          // false = « À examiner », true = « Traités »
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int OpenCount { get; set; }
        public int ClosedCount { get; set; }
        public List<ModerationListItem> Items { get; set; } = new();
    }

    public class ModerationListItem
    {
        public int Id { get; set; }
        public ReportTargetType TargetType { get; set; }   // Alert ou Message (conversation)
        public ReportReason Reason { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public AlertCategory? Category { get; set; }
        public string VehicleName { get; set; } = "";
        public string MessagePreview { get; set; } = "";
    }

    public class ModerationReviewViewModel
    {
        // Le signalement
        public int Id { get; set; }
        public ReportReason Reason { get; set; }
        public string? Details { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }      // membre de l'équipe qui a décidé
        public string? DecisionComment { get; set; }
        public bool IsOpen => Status == ReportStatus.Open;

        // Ce qui est signalé : l'alerte elle-même, ou les messages d'une conversation
        public ReportTargetType TargetType { get; set; }
        public bool IsMessageReport => TargetType == ReportTargetType.Message;
        public string ReporterLabel { get; set; } = "";      // rôle de la personne qui signale (jamais son nom)
        public bool ReportedPartyIsScanner { get; set; }     // la personne signalée est l'expéditeur de l'alerte
        public bool CanBan => ReportedPartyIsScanner && !SessionBanned;

        // L'alerte signalée
        public bool AlertFound { get; set; }
        public AlertCategory Category { get; set; }
        public AlertUrgency Urgency { get; set; }
        public AlertStatus AlertStatus { get; set; }
        public ModerationStatus AlertModeration { get; set; }
        public string OriginalMessage { get; set; } = "";
        public string AiProcessedMessage { get; set; } = "";   // version reformulée, vue par le propriétaire
        public string? AiModel { get; set; }                   // null = pas de reformulation par l'IA
        public DateTime AlertCreatedAt { get; set; }
        public string VehicleName { get; set; } = "";
        public List<ModerationMessageItem> Messages { get; set; } = new();

        // La session anonyme du scanner (jamais l'IP : seulement des compteurs)
        public int AlertCountFromSession { get; set; }
        public int AbuseReportCount { get; set; }
        public bool SessionBanned { get; set; }
        public DateTime? BannedUntil { get; set; }
        public List<ModerationSessionAlertItem> RecentAlertsFromSession { get; set; } = new();
    }

    public class ModerationMessageItem
    {
        public bool FromScanner { get; set; }
        public bool IsReported { get; set; }          // le message ciblé par le signalement
        public string Content { get; set; } = "";
        public DateTime SentAt { get; set; }
        public bool Hidden { get; set; }
        public int Id { get; set; }
    }

    public class ModerationSessionAlertItem
    {
        public DateTime CreatedAt { get; set; }
        public AlertCategory Category { get; set; }
        public AlertStatus Status { get; set; }
        public string VehicleName { get; set; } = "";
        public bool IsThisAlert { get; set; }
    }
}
