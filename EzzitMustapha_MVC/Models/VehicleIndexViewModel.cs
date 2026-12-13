using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    public class VehicleIndexViewModel
    {
        public List<VehicleSummaryItem> Vehicles { get; set; } = new();
        public bool CanAdd { get; set; }
        public int MaxVehicles { get; set; }
    }

    public class VehicleSummaryItem
    {
        public int Id { get; set; }
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public int? Year { get; set; }
        public string LicensePlate { get; set; } = string.Empty;
        public VerificationStatus Status { get; set; }
        public string? RejectionReason { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public string? QrToken { get; set; }
    }
}