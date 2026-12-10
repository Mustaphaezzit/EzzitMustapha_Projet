using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(Token), IsUnique = true)]
public class VehicleQrCode : Base
{
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;

    [MaxLength(64)] public string Token { get; set; } = "";   
    public bool IsActive { get; set; } = true;               
    public DateTime? RevokedAt { get; set; }
    [MaxLength(200)] public string? RevokedReason { get; set; }
    public int ScanCount { get; set; }
    public DateTime? LastScannedAt { get; set; }
}
