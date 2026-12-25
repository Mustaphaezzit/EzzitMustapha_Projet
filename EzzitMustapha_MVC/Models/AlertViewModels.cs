using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Côté propriétaire : jamais d'information sur le scanner (ni session, ni IP, ni message original).

    public class AlertListViewModel
    {
        public int? VehicleId { get; set; }
        public AlertStatus? Status { get; set; }
        public AlertUrgency? Urgency { get; set; }

        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int UnprocessedCount { get; set; }

        // Nombre d'alertes par statut, selon les filtres véhicule / urgence
        public Dictionary<AlertStatus, int> StatusCounts { get; set; } = new();
        public int CountFor(AlertStatus s)
        {
            if (StatusCounts.ContainsKey(s)) return StatusCounts[s];
            return 0;
        }
        public int CountAll
        {
            get { return StatusCounts.Where(kv => kv.Key != AlertStatus.Spam && kv.Key != AlertStatus.Blocked).Sum(kv => kv.Value); }
        }

        public List<AlertVehicleOption> Vehicles { get; set; } = new();
        public List<AlertListItem> Items { get; set; } = new();
    }

    public class AlertVehicleOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class AlertListItem
    {
        public int Id { get; set; }
        public string VehicleName { get; set; } = "";
        public AlertCategory Category { get; set; }
        public AlertUrgency Urgency { get; set; }
        public AlertStatus Status { get; set; }
        public string MessagePreview { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public int UnreadMessages { get; set; }          // messages du scanner non lus (étape 09)
    }

    public class AlertDetailsViewModel
    {
        public int Id { get; set; }
        public int VehicleId { get; set; }
        public string VehicleName { get; set; } = "";
        public AlertCategory Category { get; set; }
        public AlertUrgency Urgency { get; set; }
        public AlertStatus Status { get; set; }
        public string Message { get; set; } = "";       // AiProcessedMessage, jamais OriginalMessage
        public DateTime CreatedAt { get; set; }
        public DateTime? SeenAt { get; set; }
        public DateTime? ResolvedAt { get; set; }

        public bool CanAcknowledge
        {
            get { return Status == AlertStatus.Seen; }
        }
        public bool CanResolve
        {
            get { return Status == AlertStatus.Seen || Status == AlertStatus.Acknowledged; }
        }
        public bool CanReport
        {
            get { return Status == AlertStatus.Seen || Status == AlertStatus.Acknowledged; }
        }

        // Conversation anonyme (étape 09). Mine = message du propriétaire.
        public bool HasConversation { get; set; }
        public int? ConversationId { get; set; }
        public string? SenderName { get; set; }          // nom du scanner s'il a choisi d'envoyer avec son compte, sinon null
        public bool ConversationOpen { get; set; }
        public bool ConversationClosedByOwner { get; set; }
        public DateTime? ConversationExpiresAt { get; set; }
        public List<ChatMessageItem> ConversationMessages { get; set; } = new();
    }
}
