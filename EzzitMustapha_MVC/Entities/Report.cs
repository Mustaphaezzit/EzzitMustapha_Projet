using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(Status), nameof(TargetType))]
public class Report : Base
{
    public int? ReporterUserId { get; set; }
    public User? ReporterUser { get; set; }

    public ReportTargetType TargetType { get; set; }
    public int TargetId { get; set; }
    public ReportReason Reason { get; set; }
    [MaxLength(1000)] public string? Details { get; set; }

    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public int? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public DateTime? ReviewedAt { get; set; }
    [MaxLength(500)] public string? DecisionComment { get; set; }
}
