using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Extensions;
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

            if (!string.IsNullOrEmpty(user.PhoneNumber) && !user.PhoneNumber.StartsWith("NO_PHONE_") && !user.PhoneNumber.StartsWith("OAUTH_"))
            {
                claims.Add(new Claim(ClaimTypes.MobilePhone, user.PhoneNumber));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal).GetAwaiter().GetResult();
        }

        private IActionResult RedirigerSelonRole(UserRole role)
        {
            return role switch
            {
                UserRole.Admin => RedirectToAction("Index", "AdminDashboard"),
                UserRole.Moderator => RedirectToAction("Index", "AdminDashboard"),
                _ => RedirectToAction("Index", "Dashboard")
            };
        }

        private IActionResult? RedirigerSiDejaConnecte()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var roleClaim = User.FindFirstValue(ClaimTypes.Role);
                if (Enum.TryParse<UserRole>(roleClaim, out var role))
                {
                    return RedirigerSelonRole(role);
                }
                return RedirectToAction("Index", "Dashboard");
            }
            return null;
        }

        // ==================== CONNEXION ====================

        [HttpGet]
        public IActionResult Index()
        {
            var redirect = RedirigerSiDejaConnecte();
            if (redirect != null) return redirect;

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
                    user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == email);
                }
                else
                {
                    var phone = NormalizePhone(input);
                    user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.PhoneNumber == phone);
                }

                if (user is null)
                {
                    const string msg = "Identifiant ou mot de passe incorrect.";
                    ModelState.AddModelError("", msg);
                    this.ToastError(msg);
                    return View(model);
                }

                if (user.IsBlocked)
                {
                    var msg = "Votre compte est bloqué. " + user.BlockedReason;
                    ModelState.AddModelError("", msg);
                    this.ToastError(msg);
                    return View(model);
                }

                if (user.LockoutEnd != null && user.LockoutEnd > DateTime.UtcNow)
                {
                    const string msg = "Compte verrouillé temporairement. Réessayez plus tard.";
                    ModelState.AddModelError("", msg);
                    this.ToastWarning(msg);
                    return View(model);
                }

                if (string.IsNullOrEmpty(user.PasswordHash))
                {
                    const string msg = "Ce compte utilise une connexion Google ou GitHub.";
                    ModelState.AddModelError("", msg);
                    this.ToastInfo(msg);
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

                    const string msg = "Identifiant ou mot de passe incorrect.";
                    ModelState.AddModelError("", msg);
                    this.ToastError(msg);
                    return View(model);
                }

                if (!user.EmailConfirmed)
                {
                    if (string.IsNullOrEmpty(user.Email))
                    {
                        const string msg = "Aucune adresse e-mail associée à ce compte.";
                        ModelState.AddModelError("", msg);
                        this.ToastError(msg);
                        return View(model);
                    }

                    bool lienExpireOuAbsent = string.IsNullOrEmpty(user.EmailVerificationToken)
                        || user.EmailVerificationTokenExpiresAt == null
                        || user.EmailVerificationTokenExpiresAt <= DateTime.UtcNow;

                    if (!lienExpireOuAbsent)
                    {
                        var msg = "Votre compte n'est pas encore activé. Cliquez sur le lien déjà envoyé à " + user.Email + ".";
                        ModelState.AddModelError("", msg);
                        this.ToastWarning(msg);
                        return View(model);
                    }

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

                        var msg = "Votre précédent lien d'activation avait expiré. Un nouveau lien vient d'être envoyé à " + user.Email + ".";
                        ModelState.AddModelError("", msg);
                        this.ToastInfo(msg);
                        return View(model);
                    }
                    catch
                    {
                        transaction.Rollback();
                        const string msg = "Votre lien d'activation a expiré, mais l'envoi du nouveau lien a échoué. Réessayez.";
                        ModelState.AddModelError("", msg);
                        this.ToastError(msg);
                        return View(model);
                    }
                }

                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
                user.LastLoginAt = DateTime.UtcNow;
                _myDb.SaveChanges();

                ConnecterUtilisateur(user);
                var firstName = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? user.FullName;
                this.ToastSuccess($"Bienvenue {firstName} !");
                return RedirigerSelonRole(user.Role);
            }

            return View(model);
        }

        // ==================== INSCRIPTION ====================

        [HttpGet]
        public IActionResult Register()
        {
            var redirect = RedirigerSiDejaConnecte();
            if (redirect != null) return redirect;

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

                if (_myDb.Users.Any(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == email))
                {
                    const string msg = "Cette adresse e-mail est déjà utilisée.";
                    ModelState.AddModelError("Email", msg);
                    this.ToastError(msg);
                    return View(model);
                }

                if (hasPhone && _myDb.Users.Any(u => !u.IsDeleted && u.PhoneNumber == phone))
                {
                    const string msg = "Ce numéro de téléphone est déjà utilisé.";
                    ModelState.AddModelError("PhoneNumber", msg);
                    this.ToastError(msg);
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

                    this.ToastSuccess("Compte créé ! Un lien d'activation vient d'être envoyé à " + email + ".");
                    return RedirectToAction("Index");
                }
                catch
                {
                    transaction.Rollback();
                    const string msg = "Une erreur est survenue lors de l'envoi de l'e-mail de vérification. Aucun compte n'a été créé.";
                    ModelState.AddModelError("", msg);
                    this.ToastError(msg);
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
                this.ToastError("Lien d'activation invalide.");
                return RedirectToAction("Index");
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.EmailVerificationToken == token);

                if (user == null)
                {
                    transaction.Rollback();
                    this.ToastError("Ce lien d'activation est invalide ou a déjà été utilisé.");
                    return RedirectToAction("Index");
                }

                if (user.EmailVerificationTokenExpiresAt != null && user.EmailVerificationTokenExpiresAt < DateTime.UtcNow)
                {
                    transaction.Rollback();
                    this.ToastWarning("Ce lien d'activation a expiré.");
                    return RedirectToAction("Index");
                }

                user.EmailConfirmed = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpiresAt = null;
                _myDb.SaveChanges();

                transaction.Commit();

                this.ToastSuccess("Votre compte Nbehni est activé ! Vous pouvez maintenant vous connecter.");
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                this.ToastError("Erreur lors de l'activation du compte.");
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
                this.ToastError("Échec de l'authentification externe.");
                return RedirectToAction("Index");
            }

            var email = result.Principal.FindFirstValue(ClaimTypes.Email)?.ToLower();
            var name = result.Principal.FindFirstValue(ClaimTypes.Name) ?? "Utilisateur";

            if (string.IsNullOrEmpty(email))
            {
                this.ToastError("Impossible de récupérer votre adresse e-mail.");
                return RedirectToAction("Index");
            }

            using var transaction = _myDb.Database.BeginTransaction();
            try
            {
                var user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == email);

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
                        this.ToastError("Votre compte est bloqué.");
                        return RedirectToAction("Index");
                    }
                    user.EmailConfirmed = true;
                    user.LastLoginAt = DateTime.UtcNow;
                }

                _myDb.SaveChanges();
                transaction.Commit();

                ConnecterUtilisateur(user);
                var firstName = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? user.FullName;
                this.ToastSuccess($"Bienvenue {firstName} !");
                return RedirigerSelonRole(user.Role);
            }
            catch
            {
                transaction.Rollback();
                this.ToastError("Erreur lors de la connexion externe.");
                return RedirectToAction("Index");
            }
        }

        // ==================== DECONNEXION ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
            this.ToastInfo("Vous avez été déconnecté.");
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
            var user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == email);

            const string genericMessage = "Si un compte actif est associé à cette adresse e-mail, un lien de réinitialisation vient d'être envoyé.";

            if (user == null || user.IsBlocked)
            {
                this.ToastSuccess(genericMessage);
                return RedirectToAction("Index");
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                const string msg = "Ce compte utilise uniquement la connexion Google ou GitHub.";
                ModelState.AddModelError("", msg);
                this.ToastInfo(msg);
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

                this.ToastSuccess(genericMessage);
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                const string msg = "Impossible d'envoyer l'e-mail de réinitialisation pour le moment. Réessayez.";
                ModelState.AddModelError("", msg);
                this.ToastError(msg);
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult ResetPassword(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                this.ToastError("Lien de réinitialisation invalide.");
                return RedirectToAction("Index");
            }

            var user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.PasswordResetToken == token);
            if (user == null || user.PasswordResetTokenExpiresAt == null || user.PasswordResetTokenExpiresAt <= DateTime.UtcNow)
            {
                this.ToastWarning("Ce lien de réinitialisation est invalide ou a expiré.");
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
                var user = _myDb.Users.FirstOrDefault(u => !u.IsDeleted && u.PasswordResetToken == model.Token);

                if (user == null || user.PasswordResetTokenExpiresAt == null || user.PasswordResetTokenExpiresAt <= DateTime.UtcNow)
                {
                    transaction.Rollback();
                    this.ToastWarning("Ce lien de réinitialisation est invalide ou a expiré.");
                    return RedirectToAction("Index");
                }

                user.PasswordHash = _hasher.HashPassword(user, model.NouveauMotDePasse);
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpiresAt = null;
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
                user.EmailConfirmed = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpiresAt = null;

                _myDb.SaveChanges();
                transaction.Commit();

                this.ToastSuccess("Votre mot de passe a été modifié avec succès. Vous pouvez maintenant vous connecter.");
                return RedirectToAction("Index");
            }
            catch
            {
                transaction.Rollback();
                const string msg = "Une erreur est survenue lors de la mise à jour du mot de passe.";
                ModelState.AddModelError("", msg);
                this.ToastError(msg);
                return View(model);
            }
        }

        // ==================== ACCES REFUSE (403) ====================

        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View();
        }
    }
}