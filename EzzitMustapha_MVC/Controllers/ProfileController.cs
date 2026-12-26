using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Profil de l'utilisateur connecté (loi 09-08) : voir et corriger ses informations,
    // télécharger ses données, supprimer son compte. Toujours le compte connecté : aucun id dans l'URL.
    [Route("profil")]
    public class ProfileController : OwnerBaseController
    {
        public const string DeleteWord = "SUPPRIMER";

        private readonly AccountDataService _accountData;
        private readonly PasswordHasher<User> _hasher = new PasswordHasher<User>();

        public ProfileController(MyDbContext myDb, AccountDataService accountData) : base(myDb)
        {
            _accountData = accountData;
        }

        // ==================== PAGE ====================

        // modifier = true : le bloc « À propos » s'ouvre en formulaire
        [HttpGet("")]
        public IActionResult Index(bool modifier = false)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var now = DateTime.UtcNow;

            var vm = new ProfileViewModel();
            vm.FullName = user.FullName;
            vm.City = user.City;
            vm.Pseudo = user.Pseudo;
            vm.RoleLabel = AdminUserDisplay.RoleLabel(user.Role);
            vm.IsStaff = user.Role == UserRole.Admin || user.Role == UserRole.Moderator;
            vm.EditMode = modifier;
            vm.Email = user.Email;
            vm.EmailConfirmed = user.EmailConfirmed;
            vm.PhoneNumber = AdminUserDisplay.RealPhone(user.PhoneNumber);
            vm.PhoneConfirmed = user.PhoneConfirmed;
            vm.CreatedAt = user.CreatedAt;
            vm.LastLoginAt = user.LastLoginAt;
            vm.ConsentAcceptedAt = user.ConsentAcceptedAt;

            vm.VehicleCount = _myDb.Vehicles.Count(v => v.OwnerId == user.Id && !v.IsDeleted);
            vm.AlertsReceived = _myDb.VehicleAlerts.Count(a => a.Vehicle.OwnerId == user.Id && !a.Vehicle.IsDeleted && !a.IsDeleted);
            vm.PostCount = _myDb.Posts.Count(p => p.AuthorId == user.Id && !p.IsDeleted);
            vm.ActiveListingCount = _myDb.Listings.Count(l => l.SellerId == user.Id && !l.IsDeleted
                                                              && l.Status == ListingStatus.Active && l.ExpiresAt > now);

            vm.HasPassword = !string.IsNullOrEmpty(user.PasswordHash);
            vm.IsLastAdmin = _accountData.IsLastAdmin(user);

            vm.Form.FullName = user.FullName;
            vm.Form.City = user.City;

            return View(vm);
        }

        // ==================== MODIFIER (nom et ville) ====================

        // E-mail et téléphone ne se changent pas ici : ils servent à se connecter et demanderaient une nouvelle vérification
        [HttpPost("")]
        [ValidateAntiForgeryToken]
        public IActionResult Update(ProfileFormViewModel form)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            form.FullName = (form.FullName ?? "").Trim();
            form.City = string.IsNullOrWhiteSpace(form.City) ? null : form.City.Trim();

            // ModelState.IsValid : règles [Required] et [StringLength] de ProfileFormViewModel.FullName
            string? error = null;
            if (!ModelState.IsValid || form.FullName.Length < 2)
                error = "Le nom doit faire entre 2 et 150 caractères.";
            else if (form.City != null && !MarketplaceDisplay.Cities.Contains(form.City))
                error = "Choisissez une ville de la liste.";

            // Erreur : retour au formulaire ouvert (Post/Redirect/Get), le message s'affiche en haut de la page
            if (error != null)
            {
                TempData["Error"] = error;
                return Redirect(Url.Action(nameof(Index), new { modifier = true }) + "#apropos");
            }

            user.FullName = form.FullName;
            user.City = form.City;
            user.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();
            RefreshNameClaim(user.FullName);

            TempData["Success"] = "Profil enregistré.";
            return RedirectToAction(nameof(Index));
        }

        // ==================== MES DONNÉES ====================

        // Fichier JSON téléchargé directement : pas de lien stocké, pas de copie gardée sur le serveur
        [HttpPost("exporter")]
        [ValidateAntiForgeryToken]
        public IActionResult Export()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var data = _accountData.Export(user);

            var options = new JsonSerializerOptions();
            options.WriteIndented = true;                                   // fichier lisible, une valeur par ligne
            options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;  // accents écrits tels quels (é et non \u00e9)
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(data, options);

            _myDb.AuditLogs.Add(new AuditLog { UserId = user.Id, Action = "AccountExported", EntityName = nameof(User), EntityId = user.Id, Details = "" });
            _myDb.SaveChanges();

            Response.Headers.CacheControl = "no-store";
            return File(json, "application/json", "nbehni-mes-donnees-" + DateTime.Now.ToString("yyyyMMdd") + ".json");
        }

        // ==================== SUPPRIMER MON COMPTE ====================

        [HttpPost("supprimer")]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string? confirmation, string? password)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            string? error = null;
            if ((confirmation ?? "").Trim() != DeleteWord)
                error = "Tapez " + DeleteWord + " en majuscules pour confirmer.";
            // Compte avec mot de passe : on le redemande (un compte Google / GitHub seul n'en a pas)
            else if (!string.IsNullOrEmpty(user.PasswordHash)
                     && _hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
                error = "Mot de passe incorrect.";
            else if (_accountData.IsLastAdmin(user))
                error = "Vous êtes le dernier Admin : nommez d'abord un autre Admin avant de supprimer votre compte.";

            if (error != null)
            {
                TempData["Error"] = error;
                return Redirect(Url.Action(nameof(Index)) + "#supprimer");
            }

            // Données personnelles effacées, QR désactivés, cartes grises effacées, contenus retirés (voir AccountDataService)
            _accountData.DeleteAccount(user);
            HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();

            TempData["Success"] = "Votre compte et vos données ont été supprimés. Merci d'avoir utilisé Nbehni.";
            return RedirectToAction("Index", "Home");
        }

        // ==================== OUTILS ====================

        // Le nom affiché en haut de page vient du cookie : on le réécrit avec le nouveau nom,
        // en gardant les autres informations et la durée de la session (pas de reconnexion demandée)
        private void RefreshNameClaim(string fullName)
        {
            var auth = HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
            if (!auth.Succeeded || auth.Principal is null) return;

            var claims = auth.Principal.Claims.Where(c => c.Type != ClaimTypes.Name).ToList();
            claims.Add(new Claim(ClaimTypes.Name, fullName));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
            HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, auth.Properties).GetAwaiter().GetResult();
        }
    }
}
