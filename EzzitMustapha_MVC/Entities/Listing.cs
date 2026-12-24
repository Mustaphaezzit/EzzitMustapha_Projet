using System.ComponentModel.DataAnnotations;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;

// Annonce de la marketplace (étape 11c). Le vendeur n'est montré que par son pseudo.
public class Listing : Base
{
    public int SellerId { get; set; }
    public User Seller { get; set; } = null!;

    public ListingCategory Category { get; set; }
    public ListingCondition? Condition { get; set; }          // null pour un service
    [MaxLength(120)] public string Title { get; set; } = "";
    [MaxLength(3000)] public string Description { get; set; } = "";
    public decimal? Price { get; set; }                        // en dirhams (MAD) ; null = « prix à débattre »
    [MaxLength(60)] public string City { get; set; } = "";

    public ListingStatus Status { get; set; } = ListingStatus.Active;
    public DateTime ExpiresAt { get; set; }                    // CreatedAt + 30 jours, repoussé par « Renouveler »
    public DateTime? SoldAt { get; set; }
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Visible;
}
