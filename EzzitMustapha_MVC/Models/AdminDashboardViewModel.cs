namespace EzzitMustapha_MVC.Models
{
    public class AdminDashboardViewModel
    {
        public string FirstName { get; set; } = "";
        public bool IsAdmin { get; set; }

        // Véhicules (Admin et Moderator)
        public int PendingCount { get; set; }
        public int VerifiedCount { get; set; }
        public int RejectedCount { get; set; }
        public DateTime? OldestPendingAt { get; set; }

        // Modération (Admin et Moderator) : signalements qui attendent une décision
        public int OpenReportCount { get; set; }

        // Les 5 demandes qui attendent depuis le plus longtemps
        public List<AdminVehicleListItem> OldestPending { get; set; } = new List<AdminVehicleListItem>();

        // Activité des 7 derniers jours (Admin et Moderator)
        public int AlertsThisWeek { get; set; }
        public int ConversationsThisWeek { get; set; }
        public int PostsThisWeek { get; set; }
        public int ListingsThisWeek { get; set; }
        public int ReportsThisWeek { get; set; }
        public int BannedScannerCount { get; set; }

        // Utilisateurs (Admin uniquement : null pour un modérateur)
        public int? UserCount { get; set; }
        public int? BlockedUserCount { get; set; }
        public int? StaffCount { get; set; }
        public int? NewUsersThisWeek { get; set; }
    }
}
