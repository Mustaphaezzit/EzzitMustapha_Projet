using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(IpHash))]
public class ScannerSession : Base
{
    [MaxLength(64)] public string IpHash { get; set; } = "";          // SHA256(ip + sel), jamais l'IP en clair
    [MaxLength(64)] public string UserAgentHash { get; set; } = "";

    public bool IsBlacklisted { get; set; }
    public DateTime? BlacklistedUntil { get; set; }

    public int AlertCount { get; set; }
    public int AbuseReportCount { get; set; }
    public DateTime FirstSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
}
