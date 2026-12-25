using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // ==================== LISTE /admin/vehicles ====================

    public class AdminVehicleListViewModel
    {
        public VerificationStatus Status { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }

        public int PendingCount { get; set; }
        public int VerifiedCount { get; set; }
        public int RejectedCount { get; set; }

        public List<AdminVehicleListItem> Items { get; set; } = new();
    }

    public class AdminVehicleListItem
    {
        public int Id { get; set; }
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string Color { get; set; } = "";
        public int? Year { get; set; }
        public string LicensePlate { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public DateTime? SubmittedAt { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public bool HasPlateConflict { get; set; }   // même plaque sur une autre fiche validée ou en attente
    }

    // ==================== FICHE /admin/vehicles/{id} ====================

    public class AdminVehicleReviewViewModel
    {
        public int Id { get; set; }
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string Color { get; set; } = "";
        public int? Year { get; set; }
        public string LicensePlate { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }

        public VerificationStatus Status { get; set; }
        public string? RejectionReason { get; set; }
        public DateTime? VerifiedAt { get; set; }

        // Document à examiner (null si aucun ou déjà supprimé après décision)
        public int? DocumentId { get; set; }
        public string DocumentContentType { get; set; } = "";
        public long DocumentSizeBytes { get; set; }
        public bool DocumentFileExists { get; set; }

        public bool IsPdf
        {
            get { return DocumentContentType == "application/pdf"; }
        }

        public List<AdminPlateConflictItem> PlateConflicts { get; set; } = new();
        public bool HasVerifiedConflict
        {
            get { return PlateConflicts.Any(c => c.Status == VerificationStatus.Verified); }
        }
    }

    public class AdminPlateConflictItem
    {
        public int VehicleId { get; set; }
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public VerificationStatus Status { get; set; }
        public bool SameOwner { get; set; }
    }
}
