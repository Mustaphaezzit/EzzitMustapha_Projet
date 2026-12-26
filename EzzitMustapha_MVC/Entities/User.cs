using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;

[Index(nameof(PhoneNumber), IsUnique = true)]
public class User : Base
{
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(20)] public string? Pseudo { get; set; }                // nom public dans la communauté (étape 11), jamais FullName
    [MaxLength(20)] public string PhoneNumber { get; set; } = "";      // format +2126xxxxxxxx
    public bool PhoneConfirmed { get; set; }                           // true après le code OTP
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(64)] public string? AvatarFileName { get; set; }       // photo de profil (App_Data/Profiles, nom aléatoire)
    [MaxLength(64)] public string? CoverFileName { get; set; }        // photo de couverture (même dossier)

    [MaxLength(255)] public string PasswordHash { get; set; } = "";    // jamais le mot de passe lui-même
    public UserRole Role { get; set; } = UserRole.User;

    // Protection contre les essais de mots de passe
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEnd { get; set; }                          // verrouillé jusqu'à cette date

    // Verrouillage décidé par un admin (6b) : même LockoutEnd, plus un motif obligatoire.
    // false = verrouillage automatique après 5 essais de mot de passe.
    public bool LockedByAdmin { get; set; }
    [MaxLength(300)] public string? LockReason { get; set; }

    // Blocage par un admin
    public bool IsBlocked { get; set; }
    [MaxLength(300)] public string? BlockedReason { get; set; }
    public DateTime? BlockedAt { get; set; }

    public DateTime? ConsentAcceptedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    // Vérification E-mail & OTP
    public bool EmailConfirmed { get; set; } = false;
    public string? EmailVerificationToken { get; set; }
    public DateTime? EmailVerificationTokenExpiresAt { get; set; }
    public string? PhoneOtpCode { get; set; }
    public DateTime? PhoneOtpExpiresAt { get; set; }

    [StringLength(255)]
    public string? PasswordResetToken { get; set; }

    public DateTime? PasswordResetTokenExpiresAt { get; set; }
}