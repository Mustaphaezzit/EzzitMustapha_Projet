using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(EntityName), nameof(EntityId))]
[Index(nameof(CreatedAt))]
public class AuditLog
{
    [Key] public int Id { get; set; }
    public int? UserId { get; set; }

    [MaxLength(50)] public string Action { get; set; } = "";
    [MaxLength(100)] public string EntityName { get; set; } = "";
    public int? EntityId { get; set; }
    [MaxLength(500)] public string Details { get; set; } = "";   
    [MaxLength(64)] public string IpAddress { get; set; } = "";  
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
