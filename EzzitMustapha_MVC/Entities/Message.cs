using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


[Index(nameof(ConversationId), nameof(SentAt))]
public class Message : Base
{
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;

    public int? SenderUserId { get; set; }                  // renseigné si l'expéditeur est un utilisateur inscrit
    public User? SenderUser { get; set; }
    public int? SenderScannerSessionId { get; set; }        // renseigné si c'est le scanner anonyme
    public ScannerSession? SenderScannerSession { get; set; }

    [MaxLength(1000)] public string Content { get; set; } = "";
    [MaxLength(64)] public string? AttachmentFileName { get; set; }
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Visible;
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
