using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    public class NotificationListViewModel
    {
        public bool UnreadOnly { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int AllCount { get; set; }
        public int UnreadCount { get; set; }
        public List<NotificationItem> Items { get; set; } = new();
    }

    public class NotificationItem
    {
        public int Id { get; set; }
        public NotificationType Type { get; set; }
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public bool IsRead { get; set; }
        public bool SentByEmail { get; set; }
        public bool HasTarget { get; set; }
        public DateTime CreatedAt { get; set; }

        public string Icon
        {
            get
            {
                switch (Type)
                {
                    case NotificationType.NewAlert: return "bell-ring";
                    case NotificationType.NewMessage: return "message-circle";
                    case NotificationType.VehicleVerification: return "badge-check";
                    case NotificationType.AlertResolved: return "check-circle";
                    case NotificationType.PostComment: return "message-square";
                    case NotificationType.PostLike: return "heart";
                    case NotificationType.ModerationDecision: return "shield-check";
                    default: return "info";
                }
            }
        }
    }
}
