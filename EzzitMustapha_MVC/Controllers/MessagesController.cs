using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Extensions;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Messagerie de l'espace connecté : conversations où l'utilisateur est participant
    // (propriétaire du véhicule, ou scanner qui a choisi d'envoyer avec son compte). Sinon 404.
    public class MessagesController : OwnerBaseController
    {
        private const int PageSize = 20;
        private const string Anonymous = "Personne anonyme";
        private const string Driver = "Conducteur";

        private readonly ConversationService _conversations;

        public MessagesController(MyDbContext myDb, ConversationService conversations) : base(myDb)
        {
            _conversations = conversations;
        }

        // ==================== BOÎTE DE RÉCEPTION ====================

        [HttpGet]
        public IActionResult Index(string filter = "all", int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");
            int me = user.Id;
            var now = DateTime.UtcNow;

            // Pour le propriétaire, une conversation sans aucun message n'est qu'une alerte : on ne la liste pas
            var all = _conversations.ForParticipant(me)
                .Where(c => c.Alert!.Vehicle.OwnerId != me || c.Messages.Any(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible));

            var unreadMessages = _conversations.UnreadMessagesFor(me);
            var unread = all.Where(c => unreadMessages.Any(m => m.ConversationId == c.Id));

            var open = all.Where(c => !c.IsClosed && (c.ExpiresAt == null || c.ExpiresAt > now)
                && c.Alert!.Status != AlertStatus.Spam && c.Alert.Status != AlertStatus.Blocked);

            var query = all;
            if (filter == "unread") query = unread;
            else if (filter == "open") query = open;
            else filter = "all";

            int totalCount = query.Count();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var rows = query
                .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(c => new
                {
                    c.Id,
                    c.Type,
                    c.IsClosed,
                    c.ExpiresAt,
                    Activity = c.LastMessageAt ?? c.CreatedAt,
                    AlertStatus = c.Alert!.Status,
                    c.Alert.Category,
                    c.Alert.AiProcessedMessage,
                    c.Alert.Vehicle.Brand,
                    c.Alert.Vehicle.Model,
                    OwnerId = c.Alert.Vehicle.OwnerId,
                    ScannerName = c.Type == ConversationType.Private
                        ? c.Participants.Where(p => p.UserId != c.Alert.Vehicle.OwnerId).Select(p => p.User.FullName).FirstOrDefault()
                        : null,
                    Last = c.Messages
                        .Where(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible)
                        .OrderByDescending(m => m.Id)
                        .Select(m => new { m.Content, m.SenderUserId })
                        .FirstOrDefault()
                })
                .ToList();

            var unreadByConversation = _conversations.UnreadByConversation(me, rows.Select(r => r.Id).ToList());

            var items = rows.Select(r =>
            {
                bool amOwner = r.OwnerId == me;
                var category = AlertDisplay.Category(r.Category);
                var preview = r.Last?.Content ?? r.AiProcessedMessage;
                return new ConversationListItem
                {
                    Id = r.Id,
                    AmOwner = amOwner,
                    CounterpartName = amOwner ? (r.ScannerName ?? Anonymous) : Driver,
                    CounterpartAnonymous = amOwner && r.ScannerName is null,
                    VehicleName = $"{r.Brand} {r.Model}",
                    CategoryLabel = category.Label,
                    CategoryIcon = category.Icon,
                    Preview = preview.Length > 90 ? preview.Substring(0, 90) + "…" : preview,
                    PreviewMine = r.Last is not null && r.Last.SenderUserId == me,
                    LastActivity = r.Activity,
                    Unread = unreadByConversation.GetValueOrDefault(r.Id),
                    IsOpen = !r.IsClosed && (r.ExpiresAt is null || r.ExpiresAt > now)
                             && r.AlertStatus != AlertStatus.Spam && r.AlertStatus != AlertStatus.Blocked
                };
            }).ToList();

            return View(new MessageInboxViewModel
            {
                Filter = filter,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                AllCount = all.Count(),
                UnreadCount = unread.Count(),
                OpenCount = open.Count(),
                Items = items
            });
        }

        // ==================== UNE CONVERSATION ====================

        [HttpGet]
        public IActionResult Conversation(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.ForParticipant(user.Id).FirstOrDefault(c => c.Id == id);
            if (conversation is null) return NotFound();

            var info = _myDb.VehicleAlerts
                .Where(a => a.Id == conversation.AlertId)
                .Select(a => new { a.Id, a.Status, a.Category, a.AiProcessedMessage, a.CreatedAt, a.Vehicle.Brand, a.Vehicle.Model, a.Vehicle.Color, a.Vehicle.OwnerId })
                .First();

            bool amOwner = info.OwnerId == user.Id;
            var scannerName = amOwner ? _conversations.ScannerUserName(conversation, info.OwnerId) : null;
            var category = AlertDisplay.Category(info.Category);

            var messages = _conversations.LoadMessages(conversation.Id, user.Id);
            _conversations.MarkRead(conversation.Id, user.Id, messages);

            return View(new ConversationPageViewModel
            {
                Id = conversation.Id,
                AlertId = info.Id,
                AmOwner = amOwner,
                CounterpartName = amOwner ? (scannerName ?? Anonymous) : Driver,
                CounterpartAnonymous = amOwner && scannerName is null,
                VehicleName = $"{info.Brand} {info.Model}",
                VehicleColor = info.Color,
                CategoryLabel = category.Label,
                CategoryIcon = category.Icon,
                AlertMessage = info.AiProcessedMessage,
                AlertCreatedAt = info.CreatedAt,
                IsOpen = ConversationService.IsOpen(conversation, info.Status),
                ExpiresAt = conversation.ExpiresAt,
                JustSent = TempData["ChatJustSent"] is true,
                Messages = messages
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reply(int id, string? message)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.ForParticipant(user.Id).FirstOrDefault(c => c.Id == id);
            if (conversation is null) return NotFound();

            if (!ConversationService.IsOpen(conversation, _conversations.AlertStatusOf(conversation)))
            {
                this.ToastError("Cette conversation est terminée : vous ne pouvez plus répondre.");
                return RedirectToAction(nameof(Conversation), new { id });
            }

            var error = _conversations.Send(conversation, user.Id, null, message, out bool masked);
            if (error is not null)
                this.ToastError(error);
            else if (masked)
                this.ToastWarning("Message envoyé. Les numéros, e-mails ou liens ont été masqués.");

            return Redirect(Url.Action(nameof(Conversation), new { id }) + "#fil");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Close(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.ForParticipant(user.Id).FirstOrDefault(c => c.Id == id);
            if (conversation is null) return NotFound();

            if (!conversation.IsClosed)
            {
                _conversations.Close(conversation);
                this.ToastSuccess("Conversation fermée. Plus aucun message ne peut être envoyé.");
            }

            return RedirectToAction(nameof(Conversation), new { id });
        }

        // Signaler la conversation (étape 10b) : propriétaire ou scanner inscrit. Examinée par l'équipe, fermée tout de suite.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Report(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.ForParticipant(user.Id).FirstOrDefault(c => c.Id == id);
            if (conversation is null) return NotFound();

            var error = _conversations.Report(conversation, user.Id, reason, details);
            if (error != null)
                this.ToastError(error);
            else
                this.ToastSuccess("Merci, la conversation est fermée et notre équipe va l'examiner.");

            return RedirectToAction(nameof(Conversation), new { id });
        }

        // Polling de la page (toutes les 10 s)
        [HttpGet]
        public IActionResult Poll(int id, int after = 0)
        {
            Response.Headers.CacheControl = "no-store";

            var user = GetCurrentUser();
            if (user is null) return Unauthorized();

            var conversation = _conversations.ForParticipant(user.Id).FirstOrDefault(c => c.Id == id);
            if (conversation is null) return NotFound();

            var messages = _conversations.LoadMessages(conversation.Id, user.Id, after);
            _conversations.MarkRead(conversation.Id, user.Id, messages);

            return Json(new { open = ConversationService.IsOpen(conversation, _conversations.AlertStatusOf(conversation)), messages });
        }
    }
}
