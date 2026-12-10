using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


public class VehicleAlertAttachment : Base
{
    public int AlertId { get; set; }
    public VehicleAlert Alert { get; set; } = null!;

    [MaxLength(64)] public string FileName { get; set; } = "";       // nom aléatoire (FileService)
    [MaxLength(50)] public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
}
