using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Gestion des utilisateurs (étape 12a) : réservée à l'Admin.
    // Le rôle du cookie ouvre la porte ([Authorize]) ; GetCurrentAdmin() le revérifie en base à chaque requête.
    // Garde-fous : jamais sur son propre compte ; un Admin ne se bloque pas ; il reste toujours un Admin actif.
    [Route("admin/users")]
    [Authorize(Roles = "Admin")]
    public class AdminUsersController : AdminBaseController
    {
        private const int PageSize = 20;
        private const int MaxSearchLength = 100;

        private readonly ILogger<AdminUsersController> _logger;

        public AdminUsersController(MyDbContext myDb, ILogger<AdminUsersController> logger) : base(myDb)
        {
            _logger = logger;
        }

        // Admin en base, sinon null (un Admin rétrogradé perd l'accès sans attendre la fin de son cookie)
        private User? GetCurrentAdmin()
        {
            var staff = GetCurrentStaff();
            return staff?.Role == UserRole.Admin ? staff : null;
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(string filter = "all", string? q = null, int page = 1)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var now = DateTime.UtcNow;
            var users = _myDb.Users.Where(u => !u.IsDeleted);

            q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            if (q != null && q.Length > MaxSearchLength) q = q.Substring(0, MaxSearchLength);
            if (q != null)
            {
                users = users.Where(u => u.FullName.Contains(q)
                                         || (u.Pseudo != null && u.Pseudo.Contains(q))
                                         || (u.Email != null && u.Email.Contains(q))
                                         || u.PhoneNumber.Contains(q));
            }

            var counts = new Dictionary<string, int>
            {
                ["all"] = users.Count(),
                ["blocked"] = users.Count(u => u.IsBlocked),
                ["locked"] = users.Count(u => u.LockoutEnd != null && u.LockoutEnd > now),
                ["staff"] = users.Count(u => u.Role == UserRole.Admin || u.Role == UserRole.Moderator)
            };

            var query = filter switch
            {
                "blocked" => users.Where(u => u.IsBlocked),
                "locked" => users.Where(u => u.LockoutEnd != null && u.LockoutEnd > now),
                "staff" => users.Where(u => u.Role == UserRole.Admin || u.Role == UserRole.Moderator),
                _ => users
            };
            if (!counts.ContainsKey(filter)) filter = "all";

            int totalCount = query.Count();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var rows = query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(u => new
                {
                    u.Id, u.FullName, u.Pseudo, u.Email, u.PhoneNumber, u.Role, u.IsBlocked, u.LockoutEnd, u.CreatedAt, u.LastLoginAt,
                    VehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == u.Id && !v.IsDeleted)
                })
                .ToList();

            var items = rows.Select(u => new AdminUserListItem
            {
                Id = u.Id,
                FullName = u.FullName,
                Pseudo = u.Pseudo,
                EmailMasked = AdminUserDisplay.MaskEmail(u.Email),
                PhoneMasked = AdminUserDisplay.MaskPhone(u.PhoneNumber),
                Role = u.Role,
                IsBlocked = u.IsBlocked,
                IsLocked = u.LockoutEnd.HasValue && u.LockoutEnd > now,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt,
                VehicleCount = u.VehicleCount,
                IsMe = u.Id == admin.Id
            }).ToList();

            return View(new AdminUserListViewModel
            {
                Filter = filter,
                Search = q,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Counts = counts,
                Items = items
            });
        }

        // ==================== FICHE ====================

        [HttpGet("{id:int}")]
        public IActionResult Details(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user is null) return NotFound();

            var vm = new AdminUserDetailsViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Pseudo = user.Pseudo,
                Email = user.Email,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumber = user.PhoneNumber,
                PhoneConfirmed = user.PhoneConfirmed,
                City = user.City,
                Role = user.Role,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt,
                IsBlocked = user.IsBlocked,
                BlockedReason = user.BlockedReason,
                BlockedAt = user.BlockedAt,
                LockoutEnd = user.LockoutEnd,
                IsMe = user.Id == admin.Id,
                IsLastAdmin = user.Role == UserRole.Admin && OtherActiveAdmins(user.Id) == 0,

                VehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == id && !v.IsDeleted),
                VerifiedVehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == id && !v.IsDeleted && v.VerificationStatus == VerificationStatus.Verified),
                AlertsReceived = _myDb.VehicleAlerts.Count(a => a.Vehicle.OwnerId == id && !a.IsDeleted),
                PostCount = _myDb.Posts.Count(p => p.AuthorId == id && !p.IsDeleted),
                CommentCount = _myDb.PostComments.Count(c => c.AuthorId == id && !c.IsDeleted),
                ActiveListingCount = _myDb.Listings.Count(l => l.SellerId == id && !l.IsDeleted && l.Status == ListingStatus.Active && l.ExpiresAt > DateTime.UtcNow),
                ReportsFiled = _myDb.Reports.Count(r => r.ReporterUserId == id && !r.IsDeleted),
                ConfirmedReportsAgainst = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Actioned
                    && ((r.TargetType == ReportTargetType.Post && _myDb.Posts.Any(p => p.Id == r.TargetId && p.AuthorId == id))
                        || (r.TargetType == ReportTargetType.Comment && _myDb.PostComments.Any(c => c.Id == r.TargetId && c.AuthorId == id))
                        || (r.TargetType == ReportTargetType.Listing && _myDb.Listings.Any(l => l.Id == r.TargetId && l.SellerId == id))
                        || (r.TargetType == ReportTargetType.Message && _myDb.Messages.Any(m => m.Id == r.TargetId && m.SenderUserId == id))))
            };

            // Dernières décisions de l'équipe sur ce compte
            vm.History = _myDb.AuditLogs
                .Where(a => a.EntityName == nameof(User) && a.EntityId == id)
                .OrderByDescending(a => a.CreatedAt)
                .Take(10)
                .Select(a => new AdminUserAuditItem
                {
                    Action = a.Action,
                    Details = a.Details,
                    CreatedAt = a.CreatedAt,
                    StaffName = _myDb.Users.Where(s => s.Id == a.UserId).Select(s => s.FullName).FirstOrDefault() ?? "—"
                })
                .ToList();

            return View(vm);
        }

        // ==================== ACTIONS ====================

        [HttpPost("{id:int}/bloquer")]
        [ValidateAntiForgeryToken]
        public IActionResult Block(int id, string? reason)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user is null) return NotFound();

            reason = (reason ?? "").Trim();
            string? error =
                user.Id == admin.Id ? "Vous ne pouvez pas bloquer votre propre compte."
                : user.Role == UserRole.Admin ? "Un Admin ne peut pas être bloqué : changez d'abord son rôle."
                : user.IsBlocked ? "Ce compte est déjà bloqué."
                : reason.Length < AdminUserDisplay.BlockReasonMinLength || reason.Length > AdminUserDisplay.BlockReasonMaxLength
                    ? $"Indiquez le motif du blocage ({AdminUserDisplay.BlockReasonMinLength} à {AdminUserDisplay.BlockReasonMaxLength} caractères)."
                : null;
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            // Effet immédiat : GetCurrentUser() le déconnecte à sa prochaine requête ;
            // ses publications et annonces ne sont plus affichées tant qu'il est bloqué.
            user.IsBlocked = true;
            user.BlockedReason = reason;
            user.BlockedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserBlocked", user.Id, null);
            _myDb.SaveChanges();

            _logger.LogInformation("Utilisateur {UserId} bloqué par l'admin {AdminId}", user.Id, admin.Id);
            TempData["Success"] = "Compte bloqué. La personne est déconnectée et ses publications et annonces sont masquées.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/debloquer")]
        [ValidateAntiForgeryToken]
        public IActionResult Unblock(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user is null) return NotFound();

            if (user.IsBlocked)
            {
                user.IsBlocked = false;
                user.BlockedReason = null;
                user.BlockedAt = null;
                user.UpdatedAt = DateTime.UtcNow;
                AddAudit(admin.Id, "UserUnblocked", user.Id, null);
                _myDb.SaveChanges();
                _logger.LogInformation("Utilisateur {UserId} débloqué par l'admin {AdminId}", user.Id, admin.Id);
            }

            TempData["Success"] = "Compte débloqué. Ses publications et annonces sont de nouveau visibles.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/deverrouiller")]
        [ValidateAntiForgeryToken]
        public IActionResult Unlock(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user is null) return NotFound();

            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserUnlocked", user.Id, null);
            _myDb.SaveChanges();

            TempData["Success"] = "Compte déverrouillé : la personne peut de nouveau essayer de se connecter.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/role")]
        [ValidateAntiForgeryToken]
        public IActionResult ChangeRole(int id, UserRole? role)
        {
            var admin = GetCurrentAdmin();
            if (admin is null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user is null) return NotFound();

            string? error =
                role == null || !AdminUserDisplay.Roles.Contains(role.Value) ? "Choisissez un rôle."
                : user.Id == admin.Id ? "Vous ne pouvez pas changer votre propre rôle."
                : user.IsBlocked ? "Débloquez d'abord ce compte."
                : user.Role == UserRole.Admin && role != UserRole.Admin && OtherActiveAdmins(user.Id) == 0
                    ? "Il doit rester au moins un Admin actif."
                : null;
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            if (user.Role != role)
            {
                var before = user.Role;
                user.Role = role!.Value;
                user.UpdatedAt = DateTime.UtcNow;
                AddAudit(admin.Id, "UserRoleChanged", user.Id, $"{before} → {user.Role}");
                _myDb.SaveChanges();
                _logger.LogInformation("Rôle de l'utilisateur {UserId} changé ({Before} → {After}) par l'admin {AdminId}", user.Id, before, user.Role, admin.Id);
            }

            // Un nouveau droit s'applique à la prochaine connexion (le rôle est dans le cookie) ;
            // un droit retiré s'applique tout de suite (AdminBaseController revérifie le rôle en base).
            TempData["Success"] = $"Rôle enregistré : {AdminUserDisplay.Role(user.Role).Label}. Un nouveau droit s'applique à la prochaine connexion de la personne.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== OUTILS ====================

        private int OtherActiveAdmins(int exceptUserId) =>
            _myDb.Users.Count(u => u.Id != exceptUserId && !u.IsDeleted && !u.IsBlocked && u.Role == UserRole.Admin);

        // Identifiants seulement (jamais le motif ni une donnée personnelle) ; details = changement de rôle
        private void AddAudit(int adminId, string action, int userId, string? details)
        {
            _myDb.AuditLogs.Add(new AuditLog
            {
                UserId = adminId,
                Action = action,
                EntityName = nameof(User),
                EntityId = userId,
                Details = details ?? ""
            });
        }
    }
}
