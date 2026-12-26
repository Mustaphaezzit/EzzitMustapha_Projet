using System.ComponentModel.DataAnnotations;

namespace EzzitMustapha_MVC.Models
{
    // Page Profil (fonctionnalités 7 et 8)
    public class ProfileViewModel
    {
        public string FullName { get; set; } = "";
        public string? City { get; set; }
        public string? Pseudo { get; set; }
        public string RoleLabel { get; set; } = "";
        public bool IsStaff { get; set; }             // Admin ou Modérateur : badge « Équipe Nbehni »
        public bool EditMode { get; set; }            // formulaire « À propos » ouvert (/profil?modifier=true)
        public string? AvatarUrl { get; set; }        // null = initiale du nom
        public string? CoverUrl { get; set; }         // null = bandeau par défaut

        public string? Email { get; set; }
        public bool EmailConfirmed { get; set; }
        public string? PhoneNumber { get; set; }
        public bool PhoneConfirmed { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime? ConsentAcceptedAt { get; set; }

        // Chiffres affichés sous le nom
        public int VehicleCount { get; set; }
        public int AlertsReceived { get; set; }
        public int PostCount { get; set; }
        public int ActiveListingCount { get; set; }

        // Suppression du compte
        public bool HasPassword { get; set; }         // false : compte Google / GitHub seul (pas de mot de passe à redemander)
        public bool IsLastAdmin { get; set; }

        public ProfileFormViewModel Form { get; set; } = new ProfileFormViewModel();
    }

    // Formulaire « À propos » : nom et ville seulement
    public class ProfileFormViewModel
    {
        [Required(ErrorMessage = "Indiquez votre nom.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Le nom doit faire entre 2 et 150 caractères.")]
        [Display(Name = "Nom complet")]
        public string FullName { get; set; } = "";

        [Display(Name = "Ville")]
        public string? City { get; set; }
    }
}
