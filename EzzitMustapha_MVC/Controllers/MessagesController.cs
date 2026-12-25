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
    // (propriétaire du véhicule, scanner qui a choisi d'envoyer avec son compte, acheteur ou vendeur d'une annonce). Sinon 404.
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

            if (filter != "unread" && filter != "open") filter = "all";
            bool onlyUnread = filter == "unread";
            bool onlyOpen = filter == "open";

            int allCount = CountInbox(me, now, false, false);
            int unreadCount = CountInbox(me, now, true, false);
            int openCount = CountInbox(me, now, false, true);
            int totalCount = CountInbox(me, now, onlyUnread, onlyOpen);

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            // Même condition que CountInbox (voir ses commentaires)
            var rows = _myDb.Conversations
                .Where(c => !c.IsDeleted
                    && c.Participants.Any(p => p.UserId == me)
                    && ((c.Alert != null
                         && !c.Alert.IsDeleted
                         && (c.Alert.ModerationStatus == ModerationStatus.Visible || c.Alert.ModerationStatus == ModerationStatus.Flagged)
                         && !c.Alert.Vehicle.IsDeleted)
                        || (c.Listing != null && !c.Listing.IsDeleted))
                    && (c.Messages.Any(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible)
                        || (c.Alert != null && c.Alert.Vehicle.OwnerId != me))
                    && (!onlyUnread
                        || c.Messages.Any(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible && m.SenderUserId != me
                                               && c.Participants.Any(p => p.UserId == me && m.Id > (p.LastReadMessageId ?? 0))))
                    && (!onlyOpen
                        || (!c.IsClosed && (c.ExpiresAt == null || c.ExpiresAt > now)
                            && (c.ListingId != null
                                ? c.Listing!.ModerationStatus != ModerationStatus.Hidden && c.Listing.ModerationStatus != ModerationStatus.Removed
                                : c.Alert!.Status != AlertStatus.Spam && c.Alert.Status != AlertStatus.Blocked))))
                .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                // Champs nullables : une conversation d'annonce n'a pas d'alerte, et inversement
                .Select(c => new
                {
                    c.Id,
                    c.Type,
                    c.IsClosed,
                    c.ExpiresAt,
                    Activity = c.LastMessageAt ?? c.CreatedAt,
                    AlertStatus = c.Alert != null ? (AlertStatus?)c.Alert.Status : null,
                    Category = c.Alert != null ? (AlertCategory?)c.Alert.Category : null,
                    AiProcessedMessage = c.Alert != null ? c.Alert.AiProcessedMessage : null,
                    Brand = c.Alert != null ? c.Alert.Vehicle.Brand : null,
                    Model = c.Alert != null ? c.Alert.Vehicle.Model : null,
                    OwnerId = c.Alert != null ? (int?)c.Alert.Vehicle.OwnerId : null,
                    ScannerName = c.Type == ConversationType.Private && c.Alert != null
                        ? c.Participants.Where(p => p.UserId != c.Alert.Vehicle.OwnerId).Select(p => p.User.FullName).FirstOrDefault()
                        : null,
                    c.ListingId,
                    ListingTitle = c.Listing != null ? c.Listing.Title : null,
                    SellerId = c.Listing != null ? (int?)c.Listing.SellerId : null,
                    ListingRemoved = c.Listing != null
                        && (c.Listing.ModerationStatus == ModerationStatus.Hidden || c.Listing.ModerationStatus == ModerationStatus.Removed),
                    OtherPseudo = c.Participants.Where(p => p.UserId != me).Select(p => p.User.Pseudo).FirstOrDefault(),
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
                // Marketplace : chacun voit l'autre par son pseudo ; « AmOwner » = je suis le vendeur
                if (r.ListingId != null)
                {
                    var listingPreview = r.Last?.Content ?? "";
                    return new ConversationListItem
                    {
                        Id = r.Id,
                        IsListing = true,
                        AmOwner = r.SellerId == me,
                        CounterpartName = "@" + (r.OtherPseudo ?? "Membre"),
                        VehicleName = r.ListingTitle ?? "",
                        CategoryLabel = r.SellerId == me ? "Votre annonce" : "Annonce",
                        CategoryIcon = "store",
                        Preview = listingPreview.Length > 90 ? listingPreview.Substring(0, 90) + "…" : listingPreview,
                        PreviewMine = r.Last is not null && r.Last.SenderUserId == me,
                        LastActivity = r.Activity,
                        Unread = unreadByConversation.GetValueOrDefault(r.Id),
                        IsOpen = !r.IsClosed && !r.ListingRemoved
                    };
                }

                bool amOwner = r.OwnerId == me;
                var category = AlertDisplay.Category(r.Category ?? AlertCategory.Other);
                var preview = r.Last?.Content ?? r.AiProcessedMessage ?? "";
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
                AllCount = allCount,
                UnreadCount = unreadCount,
                OpenCount = openCount,
                Items = items
            });
        }

        // Nombre de conversations de la boîte de réception (onlyUnread : avec message non lu ; onlyOpen : où l'on peut encore écrire)
        private int CountInbox(int me, DateTime now, bool onlyUnread, bool onlyOpen)
        {
            return _myDb.Conversations.Count(c => !c.IsDeleted
                // J'y participe, et l'alerte est encore visible ou l'annonce n'est pas supprimée
                && c.Participants.Any(p => p.UserId == me)
                && ((c.Alert != null
                     && !c.Alert.IsDeleted
                     && (c.Alert.ModerationStatus == ModerationStatus.Visible || c.Alert.ModerationStatus == ModerationStatus.Flagged)
                     && !c.Alert.Vehicle.IsDeleted)
                    || (c.Listing != null && !c.Listing.IsDeleted))
                // Une conversation sans aucun message n'est listée que pour le scanner (pour le propriétaire ce n'est qu'une alerte,
                // et une conversation d'annonce n'existe vraiment qu'à partir du premier message)
                && (c.Messages.Any(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible)
                    || (c.Alert != null && c.Alert.Vehicle.OwnerId != me))
                // Non lue : un message visible reçu, plus récent que mon dernier message lu
                && (!onlyUnread
                    || c.Messages.Any(m => !m.IsDeleted && m.ModerationStatus == ModerationStatus.Visible && m.SenderUserId != me
                                           && c.Participants.Any(p => p.UserId == me && m.Id > (p.LastReadMessageId ?? 0))))
                // Ouverte : non fermée, non expirée, annonce non retirée / alerte non classée abus
                && (!onlyOpen
                    || (!c.IsClosed && (c.ExpiresAt == null || c.ExpiresAt > now)
                        && (c.ListingId != null
                            ? c.Listing!.ModerationStatus != ModerationStatus.Hidden && c.Listing.ModerationStatus != ModerationStatus.Removed
                            : c.Alert!.Status != AlertStatus.Spam && c.Alert.Status != AlertStatus.Blocked))));
        }

        // ==================== UNE CONVERSATION ====================

        [HttpGet]
        public IActionResult Conversation(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.FindForParticipant(id, user.Id);
            if (conversation is null) return NotFound();

            if (conversation.ListingId != null) return ListingConversation(conversation, user.Id);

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

        // Conversation de la marketplace : l'annonce à droite, l'autre personne par son pseudo
        private IActionResult ListingConversation(Conversation conversation, int me)
        {
            var listing = _myDb.Listings
                .Where(l => l.Id == conversation.ListingId)
                .Select(l => new
                {
                    l.Id, l.Title, l.Price, l.City, l.Category, l.SellerId, l.Status, l.ExpiresAt, l.IsDeleted,
                    Removed = l.ModerationStatus == ModerationStatus.Hidden || l.ModerationStatus == ModerationStatus.Removed
                })
                .First();

            var otherPseudo = _myDb.ConversationParticipants
                .Where(p => p.ConversationId == conversation.Id && p.UserId != me)
                .Select(p => p.User.Pseudo)
                .FirstOrDefault() ?? "Membre";

            string? state = listing.Removed ? "Retirée par la modération"
                : listing.Status == ListingStatus.Sold ? "Vendue"
                : listing.ExpiresAt <= DateTime.UtcNow ? "Expirée"
                : null;

            var messages = _conversations.LoadMessages(conversation.Id, me);
            _conversations.MarkRead(conversation.Id, me, messages);

            var category = MarketplaceDisplay.Category(listing.Category);
            return View(new ConversationPageViewModel
            {
                Id = conversation.Id,
                IsListing = true,
                AmOwner = listing.SellerId == me,
                CounterpartName = "@" + otherPseudo,
                CategoryLabel = category.Label,
                CategoryIcon = category.Icon,
                ListingId = listing.Id,
                ListingTitle = listing.Title,
                ListingPrice = MarketplaceDisplay.Price(listing.Price),
                ListingCity = listing.City,
                ListingState = state,
                ListingVisible = state == null,
                IsOpen = _conversations.IsOpenNow(conversation),
                Messages = messages
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reply(int id, string? message)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var conversation = _conversations.FindForParticipant(id, user.Id);
            if (conversation is null) return NotFound();

            if (!_conversations.IsOpenNow(conversation))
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

            var conversation = _conversations.FindForParticipant(id, user.Id);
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

            var conversation = _conversations.FindForParticipant(id, user.Id);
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

            var conversation = _conversations.FindForParticipant(id, user.Id);
            if (conversation is null) return NotFound();

            var messages = _conversations.LoadMessages(conversation.Id, user.Id, after);
            _conversations.MarkRead(conversation.Id, user.Id, messages);

            return Json(new { open = _conversations.IsOpenNow(conversation), messages });
        }
    }
}
