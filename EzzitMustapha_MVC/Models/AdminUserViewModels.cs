using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Gestion des comptes, réservée à l'Admin.
    // Onglets par rôle (Utilisateurs / Modérateurs / Admins) + Corbeille (suppression logique, restaurable).
    // Données personnelles : masquées dans la liste, complètes seulement sur la fiche.

    public static class AdminUserDisplay
    {
        public const int BlockReasonMinLength = 5;
        public const int BlockReasonMaxLength = 300;

        // Durées proposées pour un verrouillage par un admin (en jours)
        public static readonly int[] LockDays = { 1, 7, 30 };

        // Téléphone d'un compte supprimé définitivement mais gardé anonyme : ni restauration ni modification
        public const string PurgedPhonePrefix = "supprime-";

        // Onglets (le premier, « Tous », n'a pas de clé dans l'adresse)
        public static readonly (string Key, string Label, string Icon)[] Tabs =
        {
            ("all", "Tous", "users"),
            ("users", "Utilisateurs", "user"),
            ("moderators", "Modérateurs", "shield"),
            ("admins", "Admins", "crown"),
            ("trash", "Corbeille", "trash-2")
        };

        public static readonly (string Key, string Label)[] Statuses =
        {
            ("all", "Tous"),
            ("active", "Actifs"),
            ("disabled", "Désactivés"),
            ("locked", "Verrouillés")
        };

        public static readonly UserRole[] Roles = { UserRole.User, UserRole.Moderator, UserRole.Admin };

        public static string RoleLabel(UserRole role)
        {
            switch (role)
            {
                case UserRole.Admin: return "Admin";
                case UserRole.Moderator: return "Modérateur";
                default: return "Utilisateur";
            }
        }

        public static string RoleClasses(UserRole role)
        {
            switch (role)
            {
                case UserRole.Admin: return "bg-[#0a0a0a] text-white border-[#0a0a0a]";
                case UserRole.Moderator: return "bg-blue-50 text-blue-700 border-blue-200";
                default: return "bg-neutral-50 text-neutral-600 border-neutral-200";
            }
        }

        // Onglet d'un compte selon son rôle (pour le lien « Retour à la liste » et le sous-menu)
        public static string TabOf(UserRole role, bool isDeleted)
        {
            if (isDeleted) return "trash";
            switch (role)
            {
                case UserRole.Admin: return "admins";
                case UserRole.Moderator: return "moderators";
                default: return "users";
            }
        }

        // Les comptes sans téléphone ont une valeur technique (NO_PHONE_…, OAUTH_…, supprime-…) : jamais affichée
        public static string? RealPhone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;
            if (phone.StartsWith("NO_PHONE_") || phone.StartsWith("OAUTH_") || phone.StartsWith(PurgedPhonePrefix)) return null;
            return phone;
        }

        public static bool IsPurged(string? phone)
        {
            return phone != null && phone.StartsWith(PurgedPhonePrefix);
        }

        // « k•••••@gmail.com »
        public static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return "—";
            int at = email.IndexOf('@');
            if (at <= 0) return "•••";
            return email[0] + new string('•', Math.Min(5, at)) + email.Substring(at);
        }

        // « +2126 ••• ••• 12 »
        public static string MaskPhone(string? phone)
        {
            var real = RealPhone(phone);
            if (real == null || real.Length < 6) return "—";
            return real.Substring(0, 5) + " ••• ••• " + real.Substring(real.Length - 2);
        }

        // Même règle que l'inscription : 06… / 07… → +2126… / +2127…
        public static string NormalizePhone(string phone)
        {
            var clean = Regex.Replace(phone.Trim(), @"[\s\-\.]", "");
            if (clean.StartsWith("0") && clean.Length == 10) return "+212" + clean.Substring(1);
            return clean;
        }
    }

    // Ligne de la liste (filtres, compteurs et pagination passent par ViewBag)
    public class AdminUserListItem
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string? Pseudo { get; set; }
        public string EmailMasked { get; set; } = "";
        public string PhoneMasked { get; set; } = "";
        public UserRole Role { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsLocked { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsPurged { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public int VehicleCount { get; set; }
        public bool IsMe { get; set; }
    }

    public class AdminUserDetailsViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string? Pseudo { get; set; }
        public string? Email { get; set; }
        public bool EmailConfirmed { get; set; }
        public string? PhoneNumber { get; set; }
        public bool PhoneConfirmed { get; set; }
        public string? City { get; set; }
        public UserRole Role { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }

        public bool IsBlocked { get; set; }
        public string? BlockedReason { get; set; }
        public DateTime? BlockedAt { get; set; }
        public DateTime? LockoutEnd { get; set; }
        public bool IsLocked { get; set; }
        public bool LockedByAdmin { get; set; }      // true : verrouillé par l'équipe (sinon : trop d'essais de mot de passe)
        public string? LockReason { get; set; }

        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
        public bool IsPurged { get; set; }

        // Garde-fous affichés (le contrôleur les revérifie à chaque action)
        public bool IsMe { get; set; }
        public bool IsLastAdmin { get; set; }
        public bool CanEdit { get; set; }
        public bool CanBlock { get; set; }
        public bool CanLock { get; set; }
        public bool CanChangeRole { get; set; }
        public bool CanDelete { get; set; }

        // Activité
        public int VehicleCount { get; set; }
        public int VerifiedVehicleCount { get; set; }
        public int AlertsReceived { get; set; }
        public int PostCount { get; set; }
        public int CommentCount { get; set; }
        public int ActiveListingCount { get; set; }
        public int ConfirmedReportsAgainst { get; set; }   // abus confirmés sur ses publications, commentaires, annonces, messages
        public int ReportsFiled { get; set; }

        public List<AdminUserAuditItem> History { get; set; } = new();
    }

    public class AdminUserAuditItem
    {
        public int Id { get; set; }
        public string Action { get; set; } = "";
        public string? Details { get; set; }
        public string StaffName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    // Modification d'un compte par l'Admin (le rôle se change sur la fiche, avec ses garde-fous)
    public class AdminUserEditViewModel
    {
        public int Id { get; set; }
        public bool IsDeleted { get; set; }

        [Required(ErrorMessage = "Indiquez le nom.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Entre 2 et 150 caractères.")]
        [Display(Name = "Nom complet")]
        public string FullName { get; set; } = "";

        [StringLength(20, MinimumLength = 3, ErrorMessage = "Le pseudo doit faire entre 3 et 20 caractères.")]
        [RegularExpression(@"^[A-Za-z0-9_.\-]+$", ErrorMessage = "Lettres sans accent, chiffres, « _ », « . » et « - » seulement.")]
        [Display(Name = "Pseudo (communauté)")]
        public string? Pseudo { get; set; }

        [EmailAddress(ErrorMessage = "Adresse e-mail invalide.")]
        [StringLength(150)]
        [Display(Name = "E-mail")]
        public string? Email { get; set; }

        [StringLength(20)]
        [Display(Name = "Téléphone")]
        public string? PhoneNumber { get; set; }

        [Display(Name = "Ville")]
        public string? City { get; set; }

        [Display(Name = "E-mail vérifié")]
        public bool EmailConfirmed { get; set; }

        [Display(Name = "Téléphone vérifié")]
        public bool PhoneConfirmed { get; set; }
    }
}
