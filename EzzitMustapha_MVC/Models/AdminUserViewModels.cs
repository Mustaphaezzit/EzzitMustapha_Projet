using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Gestion des utilisateurs (étape 12a), réservée à l'Admin.
    // Données personnelles : masquées dans la liste, complètes seulement sur la fiche.

    public static class AdminUserDisplay
    {
        public const int BlockReasonMinLength = 5;
        public const int BlockReasonMaxLength = 300;

        public static readonly (string Key, string Label, string Icon)[] Filters =
        {
            ("all", "Tous", "users"),
            ("blocked", "Bloqués", "ban"),
            ("locked", "Verrouillés", "lock"),
            ("staff", "Équipe", "shield")
        };

        public static readonly UserRole[] Roles = { UserRole.User, UserRole.Moderator, UserRole.Admin };

        public static (string Label, string Classes) Role(UserRole role) => role switch
        {
            UserRole.Admin => ("Admin", "bg-[#0a0a0a] text-white border-[#0a0a0a]"),
            UserRole.Moderator => ("Modérateur", "bg-blue-50 text-blue-700 border-blue-200"),
            _ => ("Utilisateur", "bg-neutral-50 text-neutral-600 border-neutral-200")
        };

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
            if (string.IsNullOrWhiteSpace(phone) || phone.Length < 6) return "—";
            return phone.Substring(0, 5) + " ••• ••• " + phone.Substring(phone.Length - 2);
        }

        public static string Action(string action) => action switch
        {
            "UserBlocked" => "Compte bloqué",
            "UserUnblocked" => "Compte débloqué",
            "UserUnlocked" => "Compte déverrouillé",
            "UserRoleChanged" => "Rôle modifié",
            _ => action
        };
    }

    public class AdminUserListViewModel
    {
        public string Filter { get; set; } = "all";
        public string? Search { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public Dictionary<string, int> Counts { get; set; } = new();
        public List<AdminUserListItem> Items { get; set; } = new();
    }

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
        public DateTime CreatedAt { get; set; }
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
        public string PhoneNumber { get; set; } = "";
        public bool PhoneConfirmed { get; set; }
        public string? City { get; set; }
        public UserRole Role { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }

        public bool IsBlocked { get; set; }
        public string? BlockedReason { get; set; }
        public DateTime? BlockedAt { get; set; }
        public DateTime? LockoutEnd { get; set; }
        public bool IsLocked => LockoutEnd.HasValue && LockoutEnd > DateTime.UtcNow;

        // Garde-fous affichés
        public bool IsMe { get; set; }
        public bool IsLastAdmin { get; set; }
        public bool CanBlock => !IsMe && Role != UserRole.Admin;
        public bool CanChangeRole => !IsMe && !IsBlocked;

        // Activité : des compteurs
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
        public string Action { get; set; } = "";
        public string? Details { get; set; }
        public string StaffName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
