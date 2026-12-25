using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Filters;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Conversation anonyme côté scanner (sans compte), accessible par /c/{jeton} pendant 48 h.
    // Règle absolue : jamais de nom, téléphone, e-mail, plaque ni identifiant dans la page ou le JSON.
    [AllowAnonymous]
    [PrivateScanHeaders]
    [Route("c")]
    public class ChatController : Controller
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromHours(48);

        private readonly MyDbContext _myDb;
        private readonly ConversationService _conversations;

        public ChatController(MyDbContext myDb, ConversationService conversations)
        {
            _myDb = myDb;
            _conversations = conversations;
        }

        // ==================== PAGE ====================

        [HttpGet("{token}")]
        public IActionResult Index(string token)
        {
            var conversation = FindOpen(token);
            if (conversation is null) return Ended();

            var info = _myDb.VehicleAlerts
                .Where(a => a.Id == conversation.AlertId)
                .Select(a => new { a.Category, a.Vehicle.Brand, a.Vehicle.Model, a.Vehicle.Color })
                .First();
            var category = AlertDisplay.Category(info.Category);

            var vm = new ChatViewModel();
            vm.JustSent = TempData["ChatJustSent"] is true;
            vm.Token = token;
            vm.Brand = info.Brand;
            vm.Model = info.Model;
            vm.Color = info.Color;
            vm.CategoryLabel = category.Label;
            vm.CategoryIcon = category.Icon;
            vm.ExpiresAt = conversation.ExpiresAt ?? DateTime.UtcNow;
            vm.Messages = _conversations.LoadMessages(conversation.Id, null);

            // Envoi refusé (voir le POST) : le message d'erreur et le texte tapé reviennent par TempData
            ViewBag.Error = TempData["ChatError"];
            vm.Message = TempData["ChatMessage"] as string;

            return View("Index", vm);
        }

        // ==================== ENVOI D'UN MESSAGE ====================

        [HttpPost("{token}")]
        [ValidateAntiForgeryToken]
        public IActionResult Index(string token, ChatViewModel vm)
        {
            var conversation = FindOpen(token);
            if (conversation is null) return Ended();

            // Session bannie : on n'enregistre rien et on ne le dit pas
            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == conversation.ScannerSessionId);
            if (session is not null && session.IsBlacklisted
                && (session.BlacklistedUntil is null || session.BlacklistedUntil > DateTime.UtcNow))
                return RedirectToAction(nameof(Index), new { token });

            // ModelState.IsValid : règles [Required] et [StringLength(300)] de ChatViewModel.Message
            string? error = null;
            if (!ModelState.IsValid)
                error = "Écrivez un message de 300 caractères au maximum.";
            else
                // Nettoyage, limite (5 messages / 10 min), enregistrement et notification du propriétaire
                error = _conversations.Send(conversation, null, conversation.ScannerSessionId, vm.Message, out _);

            // Erreur : retour à la page (Post/Redirect/Get) avec le message d'erreur et le texte tapé
            if (error != null)
            {
                TempData["ChatError"] = error;
                TempData["ChatMessage"] = vm.Message;
                return Redirect(Url.Action(nameof(Index), new { token }) + "#chatForm");
            }

            if (session is not null)
            {
                session.LastSeenAt = DateTime.UtcNow;
                _myDb.SaveChanges();
            }

            return Redirect(Url.Action(nameof(Index), new { token }) + "#fil");
        }

        // ==================== SIGNALER LA CONVERSATION (étape 10b) ====================

        // Le scanner anonyme signale les messages du conducteur. La conversation est fermée tout de suite ;
        // la page de confirmation ne dit rien sur le conducteur.
        [HttpPost("{token}/report")]
        [ValidateAntiForgeryToken]
        public IActionResult Report(string token, ReportReason? reason, string? details)
        {
            var conversation = FindOpen(token);
            if (conversation is null) return Ended();

            var error = _conversations.Report(conversation, null, reason, details);
            if (error != null)
            {
                TempData["Error"] = error;
                return Redirect(Url.Action(nameof(Index), new { token }) + "#signaler");
            }

            return View("Reported");
        }

        // ==================== POLLING (toutes les 10 s) ====================

        [HttpGet("{token}/messages")]
        public IActionResult Messages(string token, int after = 0)
        {
            var conversation = FindOpen(token);
            if (conversation is null) return Json(new { ended = true, messages = Array.Empty<ChatMessageItem>() });

            return Json(new { ended = false, messages = _conversations.LoadMessages(conversation.Id, null, after) });
        }

        // ==================== OUTILS ====================

        // Conversation ouverte : non fermée, non expirée, alerte visible (pas signalée comme abus), véhicule non supprimé.
        // Sinon null → même page neutre pour tous les cas.
        private Conversation? FindOpen(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > ConversationToken.MaxLength) return null;

            var hash = ConversationToken.Hash(token);
            var now = DateTime.UtcNow;

            return _myDb.Conversations.FirstOrDefault(c =>
                c.AccessTokenHash == hash
                && c.Type == ConversationType.AlertAnonymous
                && !c.IsDeleted
                && !c.IsClosed
                && c.ExpiresAt > now
                && c.Alert != null
                && !c.Alert.IsDeleted
                && (c.Alert.ModerationStatus == ModerationStatus.Visible || c.Alert.ModerationStatus == ModerationStatus.Flagged)
                && c.Alert.Status != AlertStatus.Spam
                && c.Alert.Status != AlertStatus.Blocked
                && !c.Alert.Vehicle.IsDeleted);
        }

        // Même vue, même code HTTP, même texte pour tous les cas invalides
        private IActionResult Ended()
        {
            return View("Ended");
        }
    }
}
