using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(VehicleId), nameof(CreatedAt))]
[Index(nameof(Status))]
public class VehicleAlert : Base
{
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public int QrCodeId { get; set; }
    public VehicleQrCode QrCode { get; set; } = null!;
    public int ScannerSessionId { get; set; }
    public ScannerSession ScannerSession { get; set; } = null!;

    public AlertCategory Category { get; set; }
    public AlertUrgency Urgency { get; set; } = AlertUrgency.Medium;
    public AlertStatus Status { get; set; } = AlertStatus.New;

    [MaxLength(500)] public string OriginalMessage { get; set; } = "";       // visible des modérateurs seulement
    [MaxLength(500)] public string AiProcessedMessage { get; set; } = "";    // ce que voit le propriétaire
    [MaxLength(50)] public string? AiModel { get; set; }
    public double? AiConfidence { get; set; }
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Visible;

    public double? Latitude { get; set; }     // arrondie à ~100 m
    public double? Longitude { get; set; }

    public DateTime? SeenAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public List<VehicleAlertAttachment> Attachments { get; set; } = new();
}
