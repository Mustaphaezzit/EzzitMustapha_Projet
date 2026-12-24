using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


public class Conversation : Base
{
    public ConversationType Type { get; set; }

    public int? AlertId { get; set; }
    public VehicleAlert? Alert { get; set; }
    public int? ListingId { get; set; }                     // conversation de la marketplace (étape 11c-2)
    public Listing? Listing { get; set; }
    public int? ScannerSessionId { get; set; }
    public ScannerSession? ScannerSession { get; set; }

    [MaxLength(64)] public string? AccessTokenHash { get; set; }  
    public DateTime? ExpiresAt { get; set; }
    public bool IsClosed { get; set; }
    public DateTime? LastMessageAt { get; set; }

    public List<ConversationParticipant> Participants { get; set; } = new();
    public List<Message> Messages { get; set; } = new();
}
