using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace EzzitMustapha_MVC.Entities
{
    public class ApplicationUser : IdentityUser<int>
    {
        [MaxLength(150)] public string FullName { get; set; } = "";
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(64)] public string? AvatarFileName { get; set; }

        public bool IsBlocked { get; set; }
        [MaxLength(300)] public string? BlockedReason { get; set; }
        public DateTime? BlockedAt { get; set; }

        public DateTime? ConsentAcceptedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
