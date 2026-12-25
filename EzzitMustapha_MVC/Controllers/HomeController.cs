using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace EzzitMustapha_MVC.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // ==================== PAGES D'ERREUR ====================

        // Exception non gérée (hors Development)
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            Response.StatusCode = 500;
            return View("ServerError", BuildError(500));
        }

        // Réponse vide 4xx/5xx (NotFound(), URL inconnue...) rejouée ici par UseStatusCodePagesWithReExecute
        [Route("erreur/{code:int}")]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult StatusCodePage(int code)
        {
            // Appels fetch / JSON / SignalR : réponse vide, pas de page HTML
            string accept = Request.Headers.Accept.ToString();
            string originalPath = "";
            var original = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodeReExecuteFeature>();
            if (original != null)
            {
                originalPath = original.OriginalPath;
            }

            if (!accept.Contains("text/html") || originalPath.StartsWith("/hubs", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(code);
            }

            if (code >= 400 && code <= 599)
            {
                Response.StatusCode = code;
            }

            if (code == 403)
            {
                return View("AccessDenied");
            }
            if (code >= 500)
            {
                return View("ServerError", BuildError(code));
            }
            return View("Error", BuildError(code));
        }

        private ErrorViewModel BuildError(int code)
        {
            var model = new ErrorViewModel();
            model.StatusCode = code;
            model.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

            switch (code)
            {
                case 404:
                    model.Title = "Page introuvable";
                    model.Message = "Cette page n'existe pas, a été déplacée ou n'est plus disponible.";
                    break;
                case 400:
                    model.Title = "Demande invalide";
                    model.Message = "La page a peut-être expiré. Rechargez-la puis réessayez.";
                    break;
                case 401:
                case 403:
                    model.Title = "Accès refusé";
                    model.Message = "Vous n'avez pas accès à cette page.";
                    break;
                case 405:
                    model.Title = "Action non autorisée";
                    model.Message = "Cette adresse ne s'ouvre pas de cette façon.";
                    break;
                case 429:
                    model.Title = "Trop de demandes";
                    model.Message = "Vous avez fait beaucoup de demandes en peu de temps. Patientez quelques minutes puis réessayez.";
                    break;
                default:
                    model.Title = "Une erreur est survenue";
                    model.Message = "Un problème technique nous empêche d'afficher cette page. Réessayez dans un instant.";
                    break;
            }
            return model;
        }
    }
}
