using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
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
    public class AuthController : Controller
    {
        private readonly MyDbContext _myDb;
        private readonly EmailService _emailService;
        private readonly PasswordHasher<User> _hasher = new PasswordHasher<User>();

        public AuthController(MyDbContext myDb, EmailService emailService)
        {
            _myDb = myDb;
            _emailService = emailService;
        }

        private string NormalizePhone(string phone)
        {
            var clean = Regex.Replace(phone.Trim(), @"[\s\-\.]", "");
            if (clean.StartsWith("0") && clean.Length == 10)
            {
                return "+212" + clean.Substring(1);
            }
            return clean;
        }

        private void ConnecterUtilisateur(User user)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            };

            if (!string.IsNullOrEmpty(user.Email))
            {
                claims.Add(new Claim(ClaimTypes.Email, user.Email));
            }

            if (!string.IsNullOrEmpty(user.PhoneNumber) && !user.PhoneNumber.StartsWith("NO_PHONE_"))
            {
                claims.Add(new Claim(ClaimTypes.MobilePhone, user.PhoneNumber));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal).GetAwaiter().GetResult();
        }

        // ==================== CONNEXION ====================

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Index(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var input = model.Identifier.Trim();
                bool isEmailLogin = input.Contains("@");
                User? user = null;

                if (isEmailLogin)
                {
                    var email = input.ToLower();
                    user = _myDb.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);
                }
                else
                {
                    var phone = NormalizePhone(input);
                    user = _myDb.Users.FirstOrDefault(u => u.PhoneNumber == phone);
                }

                if (user is null)
                {
                    ModelState.AddModelError("", "Identifiant ou mot de passe incorrect.");
                    return View(model);
                }

                if (user.IsBlocked)
                {
                    ModelState.AddModelError("", "Votre compte est bloqué. " + user.BlockedReason);
                    return View(model);
                }

                if (user.LockoutEnd != null && user.LockoutEnd > DateTime.UtcNow)
                {
                    ModelState.AddModelError("", "Compte verrouillé temporairement. Réessayez plus tard.");
                    return View(model);
                }

                if (string.IsNullOrEmpty(user.PasswordHash))
                {
                    ModelState.AddModelError("", "Ce compte utilise une connexion Google ou GitHub.");
                    return View(model);
                }

                var check = _hasher.VerifyHashedPassword(user, user.PasswordHash, model.MotDePasse);
                if (check == PasswordVerificationResult.Failed)
                {
                    user.FailedLoginCount++;
                    if (user.FailedLoginCount >= 5)
                    {
                        user.LockoutEnd = DateTime.UtcNow.AddMinutes(15);
                        user.FailedLoginCount = 0;
                    }
                    _myDb.SaveChanges();

                    ModelState.AddModelError("", "Identifiant ou mot de passe incorrect.");
                    return View(model);
                }

                if (!user.EmailConfirmed)
                {
                    if (string.IsNullOrEmpty(user.Email))
                    {
                        ModelState.AddModelError("", "Aucune adresse e-mail associée à ce compte.");
                        return View(model);
                    }

                    bool lienExpireOuAbsent = string.IsNullOrEmpty(user.EmailVerificationToken)
                        || user.EmailVerificationTokenExpiresAt == null
                        || user.EmailVerificationTokenExpiresAt <= DateTime.UtcNow;

                    // Cas 1 : Le lien est encore valide -> on ne renvoie rien
                    if (!lienExpireOuAbsent)
                    {
                        ModelState.AddModelError("", "Votre compte n'est pas encore activé. Cliquez sur le lien déjà envoyé à " + user.Email + ".");
                        return View(model);
                    }

                    // Cas 2 : Le lien est expiré -> on génère un nouveau lien et on le renvoie
                    using var transaction = _myDb.Database.BeginTransaction();
                    try
                    {
                        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                        user.EmailVerificationToken = token;
                        user.EmailVerificationTokenExpiresAt = DateTime.UtcNow.AddHours(24);
                        _myDb.SaveChanges();

                        var lienActivation = Url.Action("VerifyEmail", "Auth", new { token = token }, protocol: Request.Scheme)!;
                        _emailService.EnvoyerLienVerification(user.Email, user.FullName, lienActivation);

                        transaction.Commit();

                        ModelState.AddModelError("", "Votre précédent lien d'activation avait expiré. Un nouveau lien vient d'être envoyé à " + user.Email + ".");
                        return View(model);
                    }
                    catch
                    {
                        transaction.Rollback();
                        ModelState.AddModelError("", "Votre lien d'activation a expiré, mais l'envoi du nouveau lien a échoué. Réessayez.");
                        return View(model);
                    }
                }

                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
                user.LastLoginAt = DateTime.UtcNow;
                _myDb.SaveChanges();

                ConnecterUtilisateur(user);
                return RedirectToAction("Index", "Test");
            }

            return View(model);
        }

        // ==================== INSCRIPTION ====================

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var email = model.Email.Trim().ToLower();
                var hasPhone = !string.IsNullOrWhiteSpace(model.PhoneNumber);
                var phone = hasPhone
                    ? NormalizePhone(model.PhoneNumber!)
                    : "NO_PHONE_" + Guid.NewGuid().ToString("N").Substring(0, 11);

                if (_myDb.Users.Any(u => u.Email != null && u.Email.ToLower() == email))
                {
                    ModelState.AddModelError("Email", "Cette adresse e-mail est déjà utilisée.");
                    return View(model);
                }

                if (hasPhone && _myDb.Users.Any(u => u.PhoneNumber == phone))
                {
                    ModelState.AddModelError("PhoneNumber", "Ce numéro de téléphone est déjà utilisé.");
                    return View(model);
                }

                using var transaction = _myDb.Database.BeginTransaction();
                try
                {
                    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

                    var user = new User
                    {
                        FullName = model.FullName.Trim(),
                        Email = email,
                        EmailConfirmed = false,
                        EmailVerificationToken = token,
                        EmailVerificationTokenExpiresAt = DateTime.UtcNow.AddHours(24),
                        PhoneNumber = phone,
                        PhoneConfirmed = false,
                        City = model.City?.Trim(),
                        Role = UserRole.User,
                        ConsentAcceptedAt = DateTime.UtcNow
                    };
                    user.PasswordHash = _hasher.HashPassword(user, model.MotDePasse);

                    _myDb.Users.Add(user);
                    _myDb.SaveChanges();

                    var lienActivation = Url.Action("VerifyEmail", "Auth", new { token = token }, protocol: Request.Scheme)!;
                    _emailService.EnvoyerLienVerification(email, user.FullName, lienActivation);

                    transaction.Commit();

                    TempData["Success"] = "Compte créé ! Un lien d'activation vient d'être envoyé à " + email + ".";
                    return RedirectToAction("Index");
                }
                catch
                {
                    transaction.Rollback();
                    ModelState.AddModelError("", "Une erreur est survenue lors de l'envoi de l'e-mail de vérification. Aucun compte n'a été créé.");
                    return View(model);
                }
            }

            return View(model);
        }

        // ==================== VERIFICATION LIEN E-MAIL ====================

        [HttpGet]
        public IActionResult VerifyEmail(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Lien d'activation invalide.";
                return RedirectToAction("Index");
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var user = _myDb.Users.FirstOrDefault(u => u.EmailVerificationToken == token);

                if (user == null)
                {
                    transaction.Rollback();
                    TempData["Error"] = "Ce lien d'activation est invalide ou a déjà été utilisé.";
                    return RedirectToAction("Index");
                }

                if (user.EmailVerificationTokenExpiresAt != null && user.EmailVerificationTokenExpiresAt < DateTime.UtcNow)
                {
                    transaction.Rollback();
                    TempData["Error"] = "Ce lien d'activation a expiré.";
                    return RedirectToAction("Index");
                }

                user.EmailConfirmed = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpiresAt = null;
                _myDb.SaveChanges();

                transaction.Commit();

                TempData["Success"] = "Votre compte Nbehni est activé ! Vous pouvez maintenant vous connecter.";
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                TempData["Error"] = "Erreur lors de l'activation du compte.";
                return RedirectToAction("Index");
            }
        }

        // ==================== GOOGLE & GITHUB ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ExternalLogin(string provider)
        {
            var redirectUrl = Url.Action("ExternalLoginCallback", "Auth");
            var properties = new AuthenticationProperties { RedirectUri = redirectUrl };
            return Challenge(properties, provider);
        }

        [HttpGet]
        public IActionResult ExternalLoginCallback()
        {
            var result = HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
            if (!result.Succeeded || result.Principal == null)
            {
                TempData["Error"] = "Échec de l'authentification externe.";
                return RedirectToAction("Index");
            }

            var email = result.Principal.FindFirstValue(ClaimTypes.Email)?.ToLower();
            var name = result.Principal.FindFirstValue(ClaimTypes.Name) ?? "Utilisateur";

            if (string.IsNullOrEmpty(email))
            {
                TempData["Error"] = "Impossible de récupérer votre adresse e-mail.";
                return RedirectToAction("Index");
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var user = _myDb.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);

                if (user == null)
                {
                    user = new User
                    {
                        FullName = name,
                        Email = email,
                        EmailConfirmed = true,
                        PhoneNumber = "OAUTH_" + Guid.NewGuid().ToString("N").Substring(0, 14),
                        PhoneConfirmed = false,
                        Role = UserRole.User,
                        ConsentAcceptedAt = DateTime.UtcNow,
                        LastLoginAt = DateTime.UtcNow
                    };

                    _myDb.Users.Add(user);
                }
                else
                {
                    if (user.IsBlocked)
                    {
                        transaction.Rollback();
                        HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
                        TempData["Error"] = "Votre compte est bloqué.";
                        return RedirectToAction("Index");
                    }
                    user.EmailConfirmed = true;
                    user.LastLoginAt = DateTime.UtcNow;
                }

                _myDb.SaveChanges();
                transaction.Commit();

                ConnecterUtilisateur(user);
                return RedirectToAction("Index", "Test");
            }
            catch
            {
                transaction.Rollback();
                TempData["Error"] = "Erreur lors de la connexion externe.";
                return RedirectToAction("Index");
            }
        }

        // ==================== DECONNEXION ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
            return RedirectToAction("Index");
        }

        // ==================== MOT DE PASSE OUBLIE ====================

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim().ToLower();
            var user = _myDb.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email);

            // Message neutre pour éviter l'énumération des comptes existants
            const string genericMessage = "Si un compte actif est associé à cette adresse e-mail, un lien de réinitialisation vient d'être envoyé.";

            if (user == null || user.IsBlocked)
            {
                TempData["Success"] = genericMessage;
                return RedirectToAction("Index");
            }

            // Compte créé uniquement via Google/GitHub sans mot de passe local
            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                ModelState.AddModelError("", "Ce compte utilise uniquement la connexion Google ou GitHub.");
                return View(model);
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                user.PasswordResetToken = token;
                user.PasswordResetTokenExpiresAt = DateTime.UtcNow.AddHours(1);
                _myDb.SaveChanges();

                var resetUrl = Url.Action("ResetPassword", "Auth", new { token = token }, protocol: Request.Scheme)!;
                _emailService.EnvoyerLienReinitialisationMotDePasse(user.Email!, user.FullName, resetUrl);

                transaction.Commit();

                TempData["Success"] = genericMessage;
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                ModelState.AddModelError("", "Impossible d'envoyer l'e-mail de réinitialisation pour le moment. Réessayez.");
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult ResetPassword(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Lien de réinitialisation invalide.";
                return RedirectToAction("Index");
            }

            var user = _myDb.Users.FirstOrDefault(u => u.PasswordResetToken == token);
            if (user == null || user.PasswordResetTokenExpiresAt == null || user.PasswordResetTokenExpiresAt <= DateTime.UtcNow)
            {
                TempData["Error"] = "Ce lien de réinitialisation est invalide ou a expiré.";
                return RedirectToAction("Index");
            }

            return View(new ResetPasswordViewModel { Token = token });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var user = _myDb.Users.FirstOrDefault(u => u.PasswordResetToken == model.Token);

                if (user == null || user.PasswordResetTokenExpiresAt == null || user.PasswordResetTokenExpiresAt <= DateTime.UtcNow)
                {
                    transaction.Rollback();
                    TempData["Error"] = "Ce lien de réinitialisation est invalide ou a expiré.";
                    return RedirectToAction("Index");
                }

                user.PasswordHash = _hasher.HashPassword(user, model.NouveauMotDePasse);
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpiresAt = null;
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
                // Si l'utilisateur prouve qu'il possède la boîte mail via ce lien, son e-mail est confirmé
                user.EmailConfirmed = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpiresAt = null;

                _myDb.SaveChanges();
                transaction.Commit();

                TempData["Success"] = "Votre mot de passe a été modifié avec succès. Vous pouvez maintenant vous connecter.";
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                ModelState.AddModelError("", "Une erreur est survenue lors de la mise à jour du mot de passe.");
                return View(model);
            }
        }
    }
}