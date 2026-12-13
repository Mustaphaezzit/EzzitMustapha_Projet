using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace EzzitMustapha_MVC.Controllers
{
    // Base des contrôleurs de l'espace d'administration.
    // Le rôle du cookie donne l'accès ; GetCurrentStaff() revérifie le rôle en base
    // (un modérateur rétrogradé perd l'accès sans attendre l'expiration de son cookie).
    [Authorize(Roles = "Admin,Moderator")]
    public abstract class AdminBaseController : OwnerBaseController
    {
        protected AdminBaseController(MyDbContext myDb) : base(myDb) { }

        protected User? GetCurrentStaff()
        {
            var user = GetCurrentUser();   // gère déjà session expirée et compte bloqué
            if (user is null) return null;

            if (user.Role != UserRole.Admin && user.Role != UserRole.Moderator)
            {
                HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).GetAwaiter().GetResult();
                TempData["Error"] = "Vos droits ont changé. Veuillez vous reconnecter.";
                return null;
            }

            return user;
        }
    }
}
