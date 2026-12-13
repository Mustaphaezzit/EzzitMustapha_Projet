namespace EzzitMustapha_MVC.Models
{
    public class DashboardViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        public int VehicleCount { get; set; }
        public int PendingCount { get; set; }
        public int VerifiedCount { get; set; }
        public int RejectedCount { get; set; }

        public int? VerifiedVehicleId { get; set; }

        // Alertes reçues
        public int NewAlertCount { get; set; }          // jamais ouvertes
        public int UnprocessedAlertCount { get; set; }  // nouvelles, vues ou prises en compte

        public int CompletedStepsCount
        {
            get
            {
                int steps = 1; 
                if (VehicleCount > 0) steps++; 
                if (VerifiedCount > 0) steps++; 
                return steps;
            }
        }
    }
}