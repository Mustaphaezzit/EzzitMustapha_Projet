using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(UserId), nameof(IsRead), nameof(CreatedAt))]
public class Notification : Base
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public NotificationType Type { get; set; }
    [MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(500)] public string Body { get; set; } = "";       // texte court et neutre

    [MaxLength(50)] public string? ReferenceType { get; set; }    // ex. "Alert"
    public int? ReferenceId { get; set; }

    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? SentAt { get; set; }
}
