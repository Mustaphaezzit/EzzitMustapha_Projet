using System.Text.RegularExpressions;
using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Gestion des comptes (Admin seulement) : modifier, activer/désactiver, verrouiller/déverrouiller, changer le rôle,
    // mettre à la corbeille, restaurer, supprimer définitivement. E-mail à la personne quand l'état de son compte change.
    // Le rôle du cookie ouvre la porte ([Authorize]) ; GetCurrentAdmin() le revérifie en base à chaque requête.
    // Garde-fous : jamais sur son propre compte ; un Admin ne se désactive pas ; il reste toujours un Admin actif.
    [Route("admin/users")]
    [Authorize(Roles = "Admin")]
    public class AdminUsersController : AdminBaseController
    {
        private const int PageSize = 20;
        private const int MaxSearchLength = 100;

        private readonly AccountDataService _accountData;
        private readonly EmailService _emailService;

        public AdminUsersController(MyDbContext myDb, AccountDataService accountData, EmailService emailService) : base(myDb)
        {
            _accountData = accountData;
            _emailService = emailService;
        }

        // Admin en base, sinon null (un Admin rétrogradé perd l'accès sans attendre la fin de son cookie)
        private User? GetCurrentAdmin()
        {
            var staff = GetCurrentStaff();
            if (staff == null || staff.Role != UserRole.Admin) return null;
            return staff;
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(string? tab = null, string status = "all", string? q = null, int page = 1)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var now = DateTime.UtcNow;

            // Valeurs connues seulement
            if (tab == null || !AdminUserDisplay.Tabs.Any(t => t.Key == tab)) tab = "all";
            if (!AdminUserDisplay.Statuses.Any(s => s.Key == status)) status = "all";
            if (tab == "trash") status = "all";

            q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            if (q != null && q.Length > MaxSearchLength) q = q.Substring(0, MaxSearchLength);

            bool trash = tab == "trash";
            UserRole? role = RoleOfTab(tab);

            // Compteurs des onglets (ils suivent la recherche) et des statuts (dans l'onglet choisi)
            var tabCounts = new Dictionary<string, int>();
            tabCounts["all"] = CountMatching(false, null, "all", q, now);
            tabCounts["users"] = CountMatching(false, UserRole.User, "all", q, now);
            tabCounts["moderators"] = CountMatching(false, UserRole.Moderator, "all", q, now);
            tabCounts["admins"] = CountMatching(false, UserRole.Admin, "all", q, now);
            tabCounts["trash"] = CountMatching(true, null, "all", q, now);

            var statusCounts = new Dictionary<string, int>();
            foreach (var s in AdminUserDisplay.Statuses)
            {
                statusCounts[s.Key] = CountMatching(trash, role, s.Key, q, now);
            }

            int totalCount = statusCounts[status];
            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            // Corbeille : derniers supprimés d'abord ; ailleurs : derniers inscrits d'abord
            var rows = _myDb.Users
                .Where(u => ((trash && u.IsDeleted) || (!trash && !u.IsDeleted))
                            && (role == null || u.Role == role)
                            && (status != "active" || !u.IsBlocked)
                            && (status != "disabled" || u.IsBlocked)
                            && (status != "locked" || (u.LockoutEnd != null && u.LockoutEnd > now))
                            && (q == null
                                || u.FullName.Contains(q)
                                || (u.Pseudo != null && u.Pseudo.Contains(q))
                                || (u.Email != null && u.Email.Contains(q))
                                || u.PhoneNumber.Contains(q)))
                .OrderByDescending(u => trash ? u.DeletedAt : (DateTime?)u.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(u => new
                {
                    u.Id, u.FullName, u.Pseudo, u.Email, u.PhoneNumber, u.Role, u.IsBlocked, u.LockoutEnd,
                    u.IsDeleted, u.DeletedAt, u.CreatedAt, u.LastLoginAt,
                    VehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == u.Id && !v.IsDeleted)
                })
                .ToList();

            var items = new List<AdminUserListItem>();
            foreach (var u in rows)
            {
                var item = new AdminUserListItem();
                item.Id = u.Id;
                item.FullName = u.FullName;
                item.Pseudo = u.Pseudo;
                item.EmailMasked = AdminUserDisplay.MaskEmail(u.Email);
                item.PhoneMasked = AdminUserDisplay.MaskPhone(u.PhoneNumber);
                item.Role = u.Role;
                item.IsBlocked = u.IsBlocked;
                item.IsLocked = u.LockoutEnd != null && u.LockoutEnd > now;
                item.IsDeleted = u.IsDeleted;
                item.IsPurged = AdminUserDisplay.IsPurged(u.PhoneNumber);
                item.DeletedAt = u.DeletedAt;
                item.CreatedAt = u.CreatedAt;
                item.LastLoginAt = u.LastLoginAt;
                item.VehicleCount = u.VehicleCount;
                item.IsMe = u.Id == admin.Id;
                items.Add(item);
            }

            ViewBag.Tab = tab;
            ViewBag.Status = status;
            ViewBag.Search = q;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;
            ViewBag.TabCounts = tabCounts;
            ViewBag.StatusCounts = statusCounts;
            ViewData["ActiveSub"] = tab;
            return View(items);
        }

        // ==================== FICHE ====================

        [HttpGet("{id:int}")]
        public IActionResult Details(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            // La corbeille reste consultable : pas de filtre IsDeleted ici
            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            var now = DateTime.UtcNow;
            bool isMe = user.Id == admin.Id;
            bool isPurged = AdminUserDisplay.IsPurged(user.PhoneNumber);
            bool isLastAdmin = user.Role == UserRole.Admin && !user.IsDeleted && OtherActiveAdmins(user.Id) == 0;

            var vm = new AdminUserDetailsViewModel();
            vm.Id = user.Id;
            vm.FullName = user.FullName;
            vm.Pseudo = user.Pseudo;
            vm.Email = user.Email;
            vm.EmailConfirmed = user.EmailConfirmed;
            vm.PhoneNumber = AdminUserDisplay.RealPhone(user.PhoneNumber);
            vm.PhoneConfirmed = user.PhoneConfirmed;
            vm.City = user.City;
            vm.Role = user.Role;
            vm.CreatedAt = user.CreatedAt;
            vm.LastLoginAt = user.LastLoginAt;
            vm.IsBlocked = user.IsBlocked;
            vm.BlockedReason = user.BlockedReason;
            vm.BlockedAt = user.BlockedAt;
            vm.LockoutEnd = user.LockoutEnd;
            vm.IsLocked = user.LockoutEnd != null && user.LockoutEnd > now;
            vm.LockedByAdmin = vm.IsLocked && user.LockedByAdmin;
            vm.LockReason = vm.LockedByAdmin ? user.LockReason : null;
            vm.IsDeleted = user.IsDeleted;
            vm.DeletedAt = user.DeletedAt;
            vm.IsPurged = isPurged;
            vm.IsMe = isMe;
            vm.IsLastAdmin = isLastAdmin;
            vm.CanEdit = !isPurged;
            vm.CanBlock = !isMe && !user.IsDeleted && user.Role != UserRole.Admin;
            vm.CanLock = !isMe && !user.IsDeleted && user.Role != UserRole.Admin && !user.IsBlocked;
            vm.CanChangeRole = !isMe && !user.IsDeleted && !user.IsBlocked;
            vm.CanDelete = !isMe && !user.IsDeleted && !isLastAdmin;

            vm.VehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == id && !v.IsDeleted);
            vm.VerifiedVehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == id && !v.IsDeleted && v.VerificationStatus == VerificationStatus.Verified);
            vm.AlertsReceived = _myDb.VehicleAlerts.Count(a => a.Vehicle.OwnerId == id && !a.IsDeleted);
            vm.PostCount = _myDb.Posts.Count(p => p.AuthorId == id && !p.IsDeleted);
            vm.CommentCount = _myDb.PostComments.Count(c => c.AuthorId == id && !c.IsDeleted);
            vm.ActiveListingCount = _myDb.Listings.Count(l => l.SellerId == id && !l.IsDeleted && l.Status == ListingStatus.Active && l.ExpiresAt > now);
            vm.ReportsFiled = _myDb.Reports.Count(r => r.ReporterUserId == id && !r.IsDeleted);
            vm.ConfirmedReportsAgainst = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Actioned
                && ((r.TargetType == ReportTargetType.Post && _myDb.Posts.Any(p => p.Id == r.TargetId && p.AuthorId == id))
                    || (r.TargetType == ReportTargetType.Comment && _myDb.PostComments.Any(c => c.Id == r.TargetId && c.AuthorId == id))
                    || (r.TargetType == ReportTargetType.Listing && _myDb.Listings.Any(l => l.Id == r.TargetId && l.SellerId == id))
                    || (r.TargetType == ReportTargetType.Message && _myDb.Messages.Any(m => m.Id == r.TargetId && m.SenderUserId == id))));

            // Dernières décisions de l'équipe sur ce compte
            vm.History = _myDb.AuditLogs
                .Where(a => a.EntityName == nameof(User) && a.EntityId == id)
                .OrderByDescending(a => a.CreatedAt)
                .Take(10)
                .Select(a => new AdminUserAuditItem
                {
                    Id = a.Id,
                    Action = a.Action,
                    Details = a.Details,
                    CreatedAt = a.CreatedAt,
                    StaffName = _myDb.Users.Where(s => s.Id == a.UserId).Select(s => s.FullName).FirstOrDefault() ?? "—"
                })
                .ToList();

            ViewData["ActiveSub"] = AdminUserDisplay.TabOf(user.Role, user.IsDeleted);
            return View(vm);
        }

        // ==================== MODIFIER ====================

        [HttpGet("{id:int}/modifier")]
        public IActionResult Edit(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();
            if (AdminUserDisplay.IsPurged(user.PhoneNumber))
            {
                TempData["Error"] = "Ce compte a été supprimé définitivement : il ne peut plus être modifié.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var vm = new AdminUserEditViewModel();
            vm.Id = user.Id;
            vm.IsDeleted = user.IsDeleted;
            vm.FullName = user.FullName;
            vm.Pseudo = user.Pseudo;
            vm.Email = user.Email;
            vm.PhoneNumber = AdminUserDisplay.RealPhone(user.PhoneNumber);
            vm.City = user.City;
            vm.EmailConfirmed = user.EmailConfirmed;
            vm.PhoneConfirmed = user.PhoneConfirmed;

            ViewData["ActiveSub"] = AdminUserDisplay.TabOf(user.Role, user.IsDeleted);
            return View(vm);
        }

        [HttpPost("{id:int}/modifier")]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(int id, AdminUserEditViewModel vm)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();
            if (AdminUserDisplay.IsPurged(user.PhoneNumber)) return RedirectToAction(nameof(Details), new { id });

            vm.Id = id;
            vm.IsDeleted = user.IsDeleted;
            vm.FullName = (vm.FullName ?? "").Trim();
            vm.Pseudo = string.IsNullOrWhiteSpace(vm.Pseudo) ? null : vm.Pseudo.Trim();
            vm.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim().ToLowerInvariant();
            vm.City = string.IsNullOrWhiteSpace(vm.City) ? null : vm.City.Trim();
            string? phone = null;
            if (!string.IsNullOrWhiteSpace(vm.PhoneNumber)) phone = AdminUserDisplay.NormalizePhone(vm.PhoneNumber);

            // Mêmes règles d'unicité que l'inscription (e-mail, téléphone) et que la communauté (pseudo).
            // Première erreur trouvée → ViewBag.Error, affichée en haut du formulaire.
            string? pseudo = vm.Pseudo;
            string? email = vm.Email;
            string? error = null;
            if (pseudo != null && _myDb.Users.Any(u => u.Id != id && u.Pseudo != null && u.Pseudo.ToLower() == pseudo.ToLower()))
                error = "Ce pseudo est déjà pris.";
            else if (email != null && _myDb.Users.Any(u => u.Id != id && !u.IsDeleted && u.Email != null && u.Email.ToLower() == email))
                error = "Un autre compte utilise déjà cet e-mail.";
            else if (phone != null && !Regex.IsMatch(phone, @"^\+?\d{9,15}$"))
                error = "Numéro invalide (ex. 06 12 34 56 78).";
            else if (phone != null && _myDb.Users.Any(u => u.Id != id && u.PhoneNumber == phone))
                error = "Un autre compte utilise déjà ce numéro.";
            else if (vm.City != null && !MarketplaceDisplay.Cities.Contains(vm.City))
                error = "Choisissez une ville de la liste.";
            else if (email == null && phone == null)
                error = "Gardez au moins un e-mail ou un téléphone : sinon la personne ne peut plus se connecter.";

            // ModelState.IsValid : règles [Required], [StringLength]… du ViewModel
            if (error != null || !ModelState.IsValid)
            {
                ViewBag.Error = error;
                ViewData["ActiveSub"] = AdminUserDisplay.TabOf(user.Role, user.IsDeleted);
                return View(vm);
            }

            // Champs changés : leurs NOMS seulement vont dans l'audit (jamais les valeurs)
            var changed = new List<string>();
            if (user.FullName != vm.FullName) { user.FullName = vm.FullName; changed.Add("nom"); }
            if (user.Pseudo != vm.Pseudo) { user.Pseudo = vm.Pseudo; changed.Add("pseudo"); }
            if (user.Email != vm.Email) { user.Email = vm.Email; changed.Add("e-mail"); }
            if (user.City != vm.City) { user.City = vm.City; changed.Add("ville"); }
            if (AdminUserDisplay.RealPhone(user.PhoneNumber) != phone)
            {
                // Sans téléphone : valeur technique unique, comme à l'inscription
                if (phone == null) user.PhoneNumber = "NO_PHONE_" + Guid.NewGuid().ToString("N").Substring(0, 11);
                else user.PhoneNumber = phone;
                changed.Add("téléphone");
            }
            bool emailConfirmed = vm.EmailConfirmed && user.Email != null;
            bool phoneConfirmed = vm.PhoneConfirmed && phone != null;
            if (user.EmailConfirmed != emailConfirmed) { user.EmailConfirmed = emailConfirmed; changed.Add("vérification e-mail"); }
            if (user.PhoneConfirmed != phoneConfirmed) { user.PhoneConfirmed = phoneConfirmed; changed.Add("vérification téléphone"); }

            if (changed.Count == 0)
            {
                TempData["Success"] = "Aucun changement.";
                return RedirectToAction(nameof(Details), new { id });
            }

            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserUpdated", user.Id, string.Join(", ", changed));
            _myDb.SaveChanges();

            TempData["Success"] = "Compte enregistré.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== ACTIVER / DÉSACTIVER ====================

        [HttpPost("{id:int}/desactiver")]
        [ValidateAntiForgeryToken]
        public IActionResult Block(int id, string? reason)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            reason = (reason ?? "").Trim();
            string? error = null;
            if (user.Id == admin.Id) error = "Vous ne pouvez pas désactiver votre propre compte.";
            else if (user.IsDeleted) error = "Ce compte est dans la corbeille.";
            else if (user.Role == UserRole.Admin) error = "Un Admin ne peut pas être désactivé : changez d'abord son rôle.";
            else if (user.IsBlocked) error = "Ce compte est déjà désactivé.";
            else if (reason.Length < AdminUserDisplay.BlockReasonMinLength || reason.Length > AdminUserDisplay.BlockReasonMaxLength)
                error = "Indiquez le motif (" + AdminUserDisplay.BlockReasonMinLength + " à " + AdminUserDisplay.BlockReasonMaxLength + " caractères).";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            // Effet immédiat : GetCurrentUser() le déconnecte à sa prochaine requête ;
            // ses publications et annonces ne sont plus affichées tant qu'il est désactivé.
            user.IsBlocked = true;
            user.BlockedReason = reason;
            user.BlockedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserBlocked", user.Id, null);
            _myDb.SaveChanges();

            SendAccountEmail(user, "Votre compte est désactivé",
                "L'équipe Nbehni a désactivé votre compte : vous ne pouvez plus vous connecter, et vos publications et annonces ne sont plus affichées.",
                reason);

            TempData["Success"] = "Compte désactivé. La personne est déconnectée et ses publications et annonces sont masquées.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/activer")]
        [ValidateAntiForgeryToken]
        public IActionResult Unblock(int id, string? back)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            if (user.IsBlocked)
            {
                user.IsBlocked = false;
                user.BlockedReason = null;
                user.BlockedAt = null;
                user.UpdatedAt = DateTime.UtcNow;
                AddAudit(admin.Id, "UserUnblocked", user.Id, null);
                _myDb.SaveChanges();

                SendAccountEmail(user, "Votre compte est de nouveau actif",
                    "L'équipe Nbehni a réactivé votre compte : vous pouvez de nouveau vous connecter.", null);
            }

            TempData["Success"] = "Compte activé : la personne peut de nouveau se connecter.";
            return Back(back, id);
        }

        // ==================== VERROUILLER / DÉVERROUILLER ====================

        // Verrouillage temporaire (1, 7 ou 30 jours) avec motif : la personne est déconnectée et ne peut plus se connecter
        // jusqu'à la date de fin ; contrairement à la désactivation, ses publications et annonces restent visibles.
        // Sur un compte déjà verrouillé : remplace la durée et le motif.
        [HttpPost("{id:int}/verrouiller")]
        [ValidateAntiForgeryToken]
        public IActionResult Lock(int id, int days, string? reason)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            reason = (reason ?? "").Trim();
            string? error = null;
            if (user.Id == admin.Id) error = "Vous ne pouvez pas verrouiller votre propre compte.";
            else if (user.IsDeleted) error = "Ce compte est dans la corbeille.";
            else if (user.Role == UserRole.Admin) error = "Un Admin ne peut pas être verrouillé : changez d'abord son rôle.";
            else if (user.IsBlocked) error = "Ce compte est déjà désactivé.";
            else if (!AdminUserDisplay.LockDays.Contains(days)) error = "Choisissez la durée du verrouillage.";
            else if (reason.Length < AdminUserDisplay.BlockReasonMinLength || reason.Length > AdminUserDisplay.BlockReasonMaxLength)
                error = "Indiquez le motif (" + AdminUserDisplay.BlockReasonMinLength + " à " + AdminUserDisplay.BlockReasonMaxLength + " caractères).";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            // Effet immédiat : GetCurrentUser() le déconnecte à sa prochaine requête,
            // et la page de connexion refuse l'accès tant que LockoutEnd n'est pas passé.
            user.LockoutEnd = DateTime.UtcNow.AddDays(days);
            user.LockedByAdmin = true;
            user.LockReason = reason;
            user.FailedLoginCount = 0;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserLocked", user.Id, days + " jour(s)");   // durée seulement, jamais le motif
            _myDb.SaveChanges();

            SendAccountEmail(user, "Votre compte est verrouillé",
                "L'équipe Nbehni a verrouillé votre compte jusqu'au " + user.LockoutEnd.Value.ToLocalTime().ToString("dd/MM/yyyy à HH:mm")
                + ". Vous ne pouvez pas vous connecter avant cette date.",
                reason);

            TempData["Success"] = "Compte verrouillé pour " + days + " jour(s). La personne est déconnectée.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Lève un verrouillage : par l'équipe, ou automatique (trop d'essais de mot de passe)
        [HttpPost("{id:int}/deverrouiller")]
        [ValidateAntiForgeryToken]
        public IActionResult Unlock(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && !u.IsDeleted);
            if (user == null) return NotFound();

            bool wasLocked = user.LockoutEnd != null && user.LockoutEnd > DateTime.UtcNow;

            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.LockedByAdmin = false;
            user.LockReason = null;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserUnlocked", user.Id, null);
            _myDb.SaveChanges();

            if (wasLocked)
            {
                SendAccountEmail(user, "Votre compte est déverrouillé",
                    "L'équipe Nbehni a déverrouillé votre compte : vous pouvez de nouveau vous connecter.", null);
            }

            TempData["Success"] = "Compte déverrouillé : la personne peut de nouveau se connecter.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== RÔLE ====================

        [HttpPost("{id:int}/role")]
        [ValidateAntiForgeryToken]
        public IActionResult ChangeRole(int id, UserRole? role)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            string? error = null;
            if (role == null || !AdminUserDisplay.Roles.Contains(role.Value)) error = "Choisissez un rôle.";
            else if (user.Id == admin.Id) error = "Vous ne pouvez pas changer votre propre rôle.";
            else if (user.IsDeleted) error = "Restaurez d'abord ce compte.";
            else if (user.IsBlocked) error = "Activez d'abord ce compte.";
            else if (user.Role == UserRole.Admin && role != UserRole.Admin && OtherActiveAdmins(user.Id) == 0)
                error = "Il doit rester au moins un Admin actif.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            if (user.Role != role!.Value)
            {
                var before = user.Role;
                user.Role = role.Value;
                user.UpdatedAt = DateTime.UtcNow;
                AddAudit(admin.Id, "UserRoleChanged", user.Id, before + " → " + user.Role);
                _myDb.SaveChanges();
            }

            // Un nouveau droit s'applique à la prochaine connexion (le rôle est dans le cookie) ;
            // un droit retiré s'applique tout de suite (AdminBaseController revérifie le rôle en base).
            TempData["Success"] = "Rôle enregistré : " + AdminUserDisplay.RoleLabel(user.Role) + ". Un nouveau droit s'applique à la prochaine connexion de la personne.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== CORBEILLE ====================

        // Suppression logique : le compte ne peut plus se connecter, ses contenus publics et ses QR ne répondent plus.
        // Tout est conservé et revient avec « Restaurer ».
        [HttpPost("{id:int}/supprimer")]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id, string? back)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            string? error = null;
            if (user.Id == admin.Id) error = "Vous ne pouvez pas supprimer votre propre compte ici.";
            else if (user.IsDeleted) error = "Ce compte est déjà dans la corbeille.";
            else if (user.Role == UserRole.Admin && OtherActiveAdmins(user.Id) == 0) error = "Il doit rester au moins un Admin actif.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            user.SoftDelete();
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserDeleted", user.Id, null);
            _myDb.SaveChanges();

            TempData["Success"] = "Compte placé dans la corbeille. Vous pouvez le restaurer à tout moment.";
            return Back(back, id);
        }

        [HttpPost("{id:int}/restaurer")]
        [ValidateAntiForgeryToken]
        public IActionResult Restore(int id, string? back)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && u.IsDeleted);
            if (user == null) return NotFound();

            // Un autre compte actif a pu prendre le même e-mail entre-temps (l'inscription ignore la corbeille)
            string? email = user.Email == null ? null : user.Email.ToLower();
            string? error = null;
            if (AdminUserDisplay.IsPurged(user.PhoneNumber))
                error = "Ce compte a été supprimé définitivement : il ne peut pas être restauré.";
            else if (email != null && _myDb.Users.Any(u => u.Id != id && !u.IsDeleted && u.Email != null && u.Email.ToLower() == email))
                error = "Un autre compte actif utilise maintenant cet e-mail : modifiez d'abord l'e-mail de ce compte.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            user.IsDeleted = false;
            user.DeletedAt = null;
            user.UpdatedAt = DateTime.UtcNow;
            AddAudit(admin.Id, "UserRestored", user.Id, null);
            _myDb.SaveChanges();

            TempData["Success"] = "Compte restauré : la personne peut se reconnecter et retrouve ses véhicules, publications et annonces.";
            return Back(back, id);
        }

        // Suppression définitive, seulement depuis la corbeille. Ligne supprimée si rien n'y est lié ;
        // sinon données personnelles effacées de façon irréversible (la ligne reste pour l'intégrité de la base).
        [HttpPost("{id:int}/supprimer-definitivement")]
        [ValidateAntiForgeryToken]
        public IActionResult Purge(int id)
        {
            var admin = GetCurrentAdmin();
            if (admin == null) return RedirectToAction("Index", "Auth");

            var user = _myDb.Users.FirstOrDefault(u => u.Id == id && u.IsDeleted);
            if (user == null) return NotFound();
            if (user.Id == admin.Id || AdminUserDisplay.IsPurged(user.PhoneNumber))
            {
                TempData["Error"] = "Ce compte ne peut pas être supprimé définitivement.";
                return RedirectToAction(nameof(Details), new { id });
            }

            bool hardDeleted = _accountData.PurgeAccount(user, admin.Id);
            if (hardDeleted) TempData["Success"] = "Compte supprimé définitivement.";
            else TempData["Success"] = "Compte supprimé définitivement : ses données personnelles sont effacées (ses anciens contenus restent anonymes pour l'historique).";
            return RedirectToAction(nameof(Index), new { tab = "trash" });
        }

        // ==================== OUTILS ====================

        // Nombre de comptes qui correspondent aux filtres (même condition que la liste de Index)
        // (trash : corbeille ou non ; role : null = tous ; status : all / active / disabled / locked)
        private int CountMatching(bool trash, UserRole? role, string status, string? q, DateTime now)
        {
            return _myDb.Users.Count(u =>
                ((trash && u.IsDeleted) || (!trash && !u.IsDeleted))
                && (role == null || u.Role == role)
                && (status != "active" || !u.IsBlocked)
                && (status != "disabled" || u.IsBlocked)
                && (status != "locked" || (u.LockoutEnd != null && u.LockoutEnd > now))
                && (q == null
                    || u.FullName.Contains(q)
                    || (u.Pseudo != null && u.Pseudo.Contains(q))
                    || (u.Email != null && u.Email.Contains(q))
                    || u.PhoneNumber.Contains(q)));
        }

        private static UserRole? RoleOfTab(string tab)
        {
            switch (tab)
            {
                case "users": return UserRole.User;
                case "moderators": return UserRole.Moderator;
                case "admins": return UserRole.Admin;
                default: return null;
            }
        }

        // Retour à la liste d'où vient l'action (lien local seulement), sinon à la fiche
        private IActionResult Back(string? back, int id)
        {
            if (!string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)) return LocalRedirect(back);
            return RedirectToAction(nameof(Details), new { id });
        }

        private int OtherActiveAdmins(int exceptUserId)
        {
            return _myDb.Users.Count(u => u.Id != exceptUserId && !u.IsDeleted && !u.IsBlocked && u.Role == UserRole.Admin);
        }

        // E-mail à la personne, envoyé APRÈS l'enregistrement : une panne SMTP n'annule jamais la décision.
        // Pas d'adresse e-mail (compte par téléphone seulement) : rien n'est envoyé.
        private void SendAccountEmail(User user, string title, string text, string? reason)
        {
            if (string.IsNullOrWhiteSpace(user.Email)) return;

            try
            {
                var link = Url.Action("Index", "Auth", null, Request.Scheme)!;
                _emailService.EnvoyerEtatCompte(user.Email, user.FullName, title, text, reason, link);
            }
            catch (Exception)
            {
                TempData["Warning"] = "Décision enregistrée, mais l'e-mail à la personne n'a pas pu être envoyé.";
            }
        }

        // Identifiants seulement (jamais le motif ni une valeur personnelle) ; details = rôle ou noms des champs changés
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
