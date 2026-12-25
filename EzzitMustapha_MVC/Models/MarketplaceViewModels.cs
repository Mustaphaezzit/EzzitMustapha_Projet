using System.ComponentModel.DataAnnotations;
using System.Globalization;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Marketplace (étape 11c). Jamais de nom, d'e-mail, de téléphone ni d'identifiant du vendeur : seulement son pseudo.

    public static class MarketplaceDisplay
    {
        public const int TitleMaxLength = 120;
        public const int DescriptionMaxLength = 3000;
        public const int ValidityDays = 30;
        public const int MaxActiveListings = 10;
        public const decimal MaxPrice = 10_000_000m;

        public static readonly ListingCategory[] Categories =
        {
            ListingCategory.Parts, ListingCategory.Accessories, ListingCategory.Services, ListingCategory.Vehicles, ListingCategory.Other
        };

        public static (string Label, string Icon) Category(ListingCategory category)
        {
            switch (category)
            {
                case ListingCategory.Parts: return ("Pièces", "cog");
                case ListingCategory.Accessories: return ("Accessoires", "package");
                case ListingCategory.Services: return ("Services", "wrench");
                case ListingCategory.Vehicles: return ("Véhicules", "car-front");
                default: return ("Autre", "tag");
            }
        }

        public static string Condition(ListingCondition? condition)
        {
            if (condition == ListingCondition.New) return "Neuf";
            if (condition == ListingCondition.Used) return "Occasion";
            return "";
        }

        // Liste fermée : le filtre par ville fonctionne sans fautes de frappe
        public static readonly string[] Cities =
        {
            "Casablanca", "Rabat", "Salé", "Témara", "Kénitra", "Mohammedia", "El Jadida", "Settat",
            "Marrakech", "Safi", "Essaouira", "Agadir", "Tiznit", "Laâyoune", "Dakhla",
            "Fès", "Meknès", "Ifrane", "Béni Mellal", "Khouribga",
            "Tanger", "Tétouan", "Larache", "Al Hoceïma", "Nador", "Oujda", "Errachidia", "Ouarzazate", "Autre"
        };

        // « 1 500 MAD » ou « Prix à débattre »
        public static string Price(decimal? price)
        {
            if (price == null) return "Prix à débattre";
            var culture = CultureInfo.GetCultureInfo("fr-FR");
            string format = price.Value % 1 == 0 ? "N0" : "N2";
            return price.Value.ToString(format, culture) + " MAD";
        }

        // « expire dans 12 jours », « expire aujourd'hui », « expirée »
        public static string ExpiresIn(DateTime expiresAtUtc)
        {
            var left = expiresAtUtc - DateTime.UtcNow;
            if (left <= TimeSpan.Zero) return "Expirée";
            if (left.TotalDays < 1) return "Expire aujourd'hui";
            int days = (int)Math.Ceiling(left.TotalDays);
            return days == 1 ? "Expire demain" : $"Expire dans {days} jours";
        }
    }

    // ==================== LISTE ====================

    public class ListingListViewModel
    {
        public ListingCategory? Category { get; set; }
        public string? City { get; set; }
        public string? Search { get; set; }
        public bool Mine { get; set; }                  // onglet « Mes annonces » (actives, vendues et expirées)
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int MyCount { get; set; }
        public bool HasPseudo { get; set; }
        public List<ListingListItem> Items { get; set; } = new();
    }

    public class ListingListItem
    {
        public int Id { get; set; }
        public ListingCategory Category { get; set; }
        public ListingCondition? Condition { get; set; }
        public string Title { get; set; } = "";
        public decimal? Price { get; set; }
        public string City { get; set; } = "";
        public string SellerPseudo { get; set; } = "";
        public bool IsMine { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsSold { get; set; }
        public bool IsHidden { get; set; }              // masquée par la modération (visible du vendeur seulement)

        public bool IsExpired
        {
            get { return !IsSold && ExpiresAt <= DateTime.UtcNow; }
        }
    }

    // ==================== CRÉATION / MODIFICATION ====================

    public class ListingFormViewModel
    {
        public int? Id { get; set; }                    // null = nouvelle annonce

        [Required(ErrorMessage = "Choisissez une catégorie.")]
        public ListingCategory? Category { get; set; }

        public ListingCondition? Condition { get; set; }

        [Required(ErrorMessage = "Le titre est obligatoire.")]
        [StringLength(MarketplaceDisplay.TitleMaxLength, MinimumLength = 5, ErrorMessage = "Le titre doit faire entre 5 et 120 caractères.")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "La description est obligatoire.")]
        [StringLength(MarketplaceDisplay.DescriptionMaxLength, MinimumLength = 20, ErrorMessage = "La description doit faire entre 20 et 3000 caractères.")]
        public string Description { get; set; } = "";

        [Range(1, 10_000_000, ErrorMessage = "Le prix doit être compris entre 1 et 10 000 000 MAD.")]
        public decimal? Price { get; set; }             // vide = prix à débattre

        [Required(ErrorMessage = "Choisissez une ville.")]
        public string City { get; set; } = "";
    }

    // ==================== DÉTAIL ====================

    public class ListingDetailsViewModel
    {
        public int Id { get; set; }
        public ListingCategory Category { get; set; }
        public ListingCondition? Condition { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal? Price { get; set; }
        public string City { get; set; } = "";
        public string SellerPseudo { get; set; } = "";
        public DateTime SellerSince { get; set; }       // membre depuis (mois / année seulement à l'affichage)
        public int SellerActiveCount { get; set; }
        public bool IsMine { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsSold { get; set; }
        public DateTime? SoldAt { get; set; }
        public bool IsHidden { get; set; }

        public bool IsExpired
        {
            get { return !IsSold && ExpiresAt <= DateTime.UtcNow; }
        }

        // Expirée ou dans les 7 derniers jours
        public bool CanRenew
        {
            get { return IsMine && !IsSold && !IsHidden && ExpiresAt <= DateTime.UtcNow.AddDays(7); }
        }

        public List<ListingListItem> Related { get; set; } = new();   // même catégorie

        // Contact (étape 11c-2)
        public bool HasPseudo { get; set; }
        public int? MyConversationId { get; set; }      // acheteur : conversation déjà ouverte avec le vendeur
        public int InterestedCount { get; set; }        // vendeur : nombre de personnes qui ont écrit

        public string DefaultMessage
        {
            get
            {
                string shortTitle = Title;
                if (Title.Length > 60) shortTitle = Title.Substring(0, 60) + "…";
                return "Bonjour, votre annonce « " + shortTitle + " » est-elle toujours disponible ?";
            }
        }
    }
}
