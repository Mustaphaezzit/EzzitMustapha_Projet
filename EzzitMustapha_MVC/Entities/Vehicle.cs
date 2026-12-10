using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(OwnerId))]
public class Vehicle : Base
{
    public int OwnerId { get; set; }
    public User Owner { get; set; } = null!;

    [MaxLength(50)] public string Brand { get; set; } = "";
    [MaxLength(50)] public string Model { get; set; } = "";
    [MaxLength(30)] public string Color { get; set; } = "";
    public int? Year { get; set; }

    [MaxLength(20)] public string LicensePlate { get; set; } = "";
    [MaxLength(20)] public string LicensePlateNormalized { get; set; } = "";   // calculée dans VehicleService

    public bool IsAlertsEnabled { get; set; } = true;
    public TimeOnly? QuietHoursStart { get; set; }
    public TimeOnly? QuietHoursEnd { get; set; }

    // Vérification de propriété (carte grise ou autre document)
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.NotSubmitted;
    public DateTime? VerifiedAt { get; set; }
    public int? VerifiedByUserId { get; set; }
    public User? VerifiedByUser { get; set; }
    [MaxLength(300)] public string? VerificationRejectionReason { get; set; }

    public List<VehicleDocument> Documents { get; set; } = new();
    public List<VehicleQrCode> QrCodes { get; set; } = new();
    public List<VehicleAlert> Alerts { get; set; } = new();
}
