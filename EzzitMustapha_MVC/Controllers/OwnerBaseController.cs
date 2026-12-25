using System.Security.Claims;
using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Base de tous les contrôleurs de l'espace propriétaire (Dashboard, Vehicles, ...).
    [Authorize]
    public abstract class OwnerBaseController : Controller
    {
        protected readonly MyDbContext _myDb;

        protected OwnerBaseController(MyDbContext myDb)
        {
            _myDb = myDb;
        }

        protected int? CurrentUserId
        {
            get
            {
                int id;
                if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id)) return id;
                return null;
            }
        }

        protected User? GetCurrentUser()
        {
            if (CurrentUserId is not int userId)
            {
                HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
                return null;
            }

            var user = _myDb.Users.FirstOrDefault(u => u.Id == userId && !u.IsDeleted);

            if (user is null || user.IsBlocked)
            {
                HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
                TempData["Error"] = user is null
                    ? "Votre session a expiré. Veuillez vous reconnecter."
                    : "Votre compte est bloqué.";
                return null;
            }

            // Verrouillé par l'équipe (6b) : déconnecté tout de suite, comme un compte désactivé
            var now = DateTime.UtcNow;
            if (user.LockedByAdmin && user.LockoutEnd != null && user.LockoutEnd > now)
            {
                HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
                TempData["Error"] = "Votre compte est verrouillé jusqu'au " + user.LockoutEnd.Value.ToLocalTime().ToString("dd/MM/yyyy à HH:mm") + ".";
                return null;
            }

            // Verrouillage de l'équipe terminé (la personne a pu se reconnecter) : on efface le motif
            if (user.LockedByAdmin)
            {
                user.LockedByAdmin = false;
                user.LockReason = null;
                _myDb.SaveChanges();
            }

            return user;
        }
    }
}