using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(VehicleId))]
public class VehicleDocument : Base
{
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;

    public DocumentType Type { get; set; } = DocumentType.RegistrationCard;
    [MaxLength(100)] public string FilePath { get; set; } = "";      
    [MaxLength(50)] public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
}
