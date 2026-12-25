using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // File de modération (étapes 10 et 11b) : Admin et Moderator.
    // Signalements possibles : une alerte (TargetType = Alert, TargetId = id de l'alerte),
    // une conversation (TargetType = Message, TargetId = id du dernier message de la personne signalée),
    // une publication du forum (Post) ou un commentaire (Comment).
    // Le modérateur voit le contenu nécessaire à la décision, jamais l'identité des personnes (ni nom, ni e-mail, ni plaque).
    [Route("admin/moderation")]
    public class AdminModerationController : AdminBaseController
    {
        private const int PageSize = 20;
        private const int MaxCommentLength = 500;
        private static readonly TimeSpan BanDuration = TimeSpan.FromDays(30);

        private readonly NotificationPushService _push;

        public AdminModerationController(MyDbContext myDb, NotificationPushService push)
            : base(myDb)
        {
            _push = push;
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(bool closed = false, int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            // Signalements traités par cette page : alertes, messages, forum et annonces (non supprimés)
            int openCount = _myDb.Reports.Count(r => r.Status == ReportStatus.Open
                            && !r.IsDeleted
                            && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message
                                || r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment
                                || r.TargetType == ReportTargetType.Listing));
            int closedCount = _myDb.Reports.Count(r => r.Status != ReportStatus.Open
                            && !r.IsDeleted
                            && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message
                                || r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment
                                || r.TargetType == ReportTargetType.Listing));

            int totalCount = closed ? closedCount : openCount;
            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            // À examiner : les plus anciens d'abord (file d'attente). Traités : les plus récents d'abord.
            List<ReportRow> reports;
            if (closed)
            {
                reports = _myDb.Reports
                    .Where(r => r.Status != ReportStatus.Open
                            && !r.IsDeleted
                            && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message
                                || r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment
                                || r.TargetType == ReportTargetType.Listing))
                    .OrderByDescending(r => r.ReviewedAt)
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize)
                    .Select(r => new ReportRow { Id = r.Id, TargetType = r.TargetType, Reason = r.Reason, Status = r.Status,
                                                 CreatedAt = r.CreatedAt, ReviewedAt = r.ReviewedAt, TargetId = r.TargetId })
                    .ToList();
            }
            else
            {
                reports = _myDb.Reports
                    .Where(r => r.Status == ReportStatus.Open
                            && !r.IsDeleted
                            && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message
                                || r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment
                                || r.TargetType == ReportTargetType.Listing))
                    .OrderBy(r => r.CreatedAt)
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize)
                    .Select(r => new ReportRow { Id = r.Id, TargetType = r.TargetType, Reason = r.Reason, Status = r.Status,
                                                 CreatedAt = r.CreatedAt, ReviewedAt = r.ReviewedAt, TargetId = r.TargetId })
                    .ToList();
            }

            // Messages signalés de cette page (une requête) : leur texte et leur alerte
            var messageIds = reports.Where(r => r.TargetType == ReportTargetType.Message).Select(r => r.TargetId).ToList();
            var messages = _myDb.Messages
                .Where(m => messageIds.Contains(m.Id))
                .Select(m => new
                {
                    m.Id,
                    m.Content,
                    AlertId = m.Conversation.AlertId ?? 0,
                    ListingTitle = m.Conversation.Listing != null ? m.Conversation.Listing.Title : null
                })
                .ToList();

            // Annonces signalées de cette page (une requête)
            var listingIds = reports.Where(r => r.TargetType == ReportTargetType.Listing).Select(r => r.TargetId).ToList();
            var listings = _myDb.Listings
                .Where(l => listingIds.Contains(l.Id))
                .Select(l => new { l.Id, l.Title, l.Description })
                .ToList();

            // Alertes concernées (une requête) : celles signalées directement + celles des conversations
            var alertIds = reports.Where(r => r.TargetType == ReportTargetType.Alert).Select(r => r.TargetId).ToList();
            alertIds.AddRange(messages.Select(m => m.AlertId));
            var alerts = _myDb.VehicleAlerts
                .Where(a => alertIds.Contains(a.Id))
                .Select(a => new
                {
                    a.Id,
                    a.Category,
                    a.OriginalMessage,
                    VehicleName = a.Vehicle.Brand + " " + a.Vehicle.Model
                })
                .ToList();

            // Contenus du forum de cette page (deux requêtes) : texte + titre de la publication
            var postIds = reports.Where(r => r.TargetType == ReportTargetType.Post).Select(r => r.TargetId).ToList();
            var posts = _myDb.Posts
                .Where(p => postIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Title, p.Content })
                .ToList();
            var commentIds = reports.Where(r => r.TargetType == ReportTargetType.Comment).Select(r => r.TargetId).ToList();
            var comments = _myDb.PostComments
                .Where(c => commentIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Content, PostTitle = c.Post.Title })
                .ToList();

            var items = new List<ModerationListItem>();
            foreach (var r in reports)
            {
                // Marketplace : annonce signalée, ou message d'une conversation d'annonce
                var listingMessage = r.TargetType == ReportTargetType.Message
                    ? messages.FirstOrDefault(m => m.Id == r.TargetId && m.ListingTitle != null)
                    : null;
                if (r.TargetType == ReportTargetType.Listing || listingMessage != null)
                {
                    var listing = listings.FirstOrDefault(l => l.Id == r.TargetId);
                    string listingText = listingMessage?.Content ?? listing?.Description ?? "";
                    items.Add(new ModerationListItem
                    {
                        Id = r.Id,
                        TargetType = r.TargetType,
                        Reason = r.Reason,
                        Status = r.Status,
                        CreatedAt = r.CreatedAt,
                        ReviewedAt = r.ReviewedAt,
                        ListingTitle = listingMessage?.ListingTitle ?? listing?.Title ?? "Annonce introuvable",
                        MessagePreview = listingText.Length > 90 ? listingText.Substring(0, 90) + "…" : listingText
                    });
                    continue;
                }

                if (r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment)
                {
                    string forumText, forumTitle;
                    if (r.TargetType == ReportTargetType.Post)
                    {
                        var post = posts.FirstOrDefault(p => p.Id == r.TargetId);
                        forumTitle = post?.Title ?? "Publication introuvable";
                        forumText = post?.Content ?? "";
                    }
                    else
                    {
                        var comment = comments.FirstOrDefault(c => c.Id == r.TargetId);
                        forumTitle = comment?.PostTitle ?? "Commentaire introuvable";
                        forumText = comment?.Content ?? "";
                    }

                    items.Add(new ModerationListItem
                    {
                        Id = r.Id,
                        TargetType = r.TargetType,
                        Reason = r.Reason,
                        Status = r.Status,
                        CreatedAt = r.CreatedAt,
                        ReviewedAt = r.ReviewedAt,
                        ForumTitle = forumTitle,
                        MessagePreview = forumText.Length > 90 ? forumText.Substring(0, 90) + "…" : forumText
                    });
                    continue;
                }

                int alertId = r.TargetId;
                string text = "";

                if (r.TargetType == ReportTargetType.Message)
                {
                    var message = messages.FirstOrDefault(m => m.Id == r.TargetId);
                    alertId = message?.AlertId ?? 0;
                    text = message?.Content ?? "";
                }

                var alert = alerts.FirstOrDefault(a => a.Id == alertId);
                if (r.TargetType == ReportTargetType.Alert)
                {
                    text = alert?.OriginalMessage ?? "";
                }

                items.Add(new ModerationListItem
                {
                    Id = r.Id,
                    TargetType = r.TargetType,
                    Reason = r.Reason,
                    Status = r.Status,
                    CreatedAt = r.CreatedAt,
                    ReviewedAt = r.ReviewedAt,
                    Category = alert?.Category,
                    VehicleName = alert?.VehicleName ?? "Alerte introuvable",
                    MessagePreview = text.Length > 90 ? text.Substring(0, 90) + "…" : text
                });
            }

            return View(new ModerationListViewModel
            {
                ShowClosed = closed,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                OpenCount = openCount,
                ClosedCount = closedCount,
                Items = items
            });
        }

        // ==================== EXAMEN D'UN SIGNALEMENT ====================

        [HttpGet("{id:int}")]
        public IActionResult Review(int id)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var report = FindReport(id);
            if (report is null) return NotFound();

            var viewModel = new ModerationReviewViewModel
            {
                Id = report.Id,
                TargetType = report.TargetType,
                Reason = report.Reason,
                Details = report.Details,
                Status = report.Status,
                CreatedAt = report.CreatedAt,
                ReviewedAt = report.ReviewedAt,
                DecisionComment = report.DecisionComment,
                ReviewerName = report.ReviewedByUserId == null
                    ? null
                    : _myDb.Users.Where(u => u.Id == report.ReviewedByUserId).Select(u => u.FullName).FirstOrDefault()
            };

            if (report.TargetType == ReportTargetType.Post || report.TargetType == ReportTargetType.Comment)
                return View("ReviewForum", BuildForumReview(report, viewModel.ReviewerName));

            if (report.TargetType == ReportTargetType.Listing)
                return View("ReviewListing", BuildListingReview(report, viewModel.ReviewerName, report.TargetId, null));

            if (report.TargetType == ReportTargetType.Message)
            {
                // Conversation de la marketplace : même page que les annonces, avec les messages
                var listingConversation = _myDb.Messages
                    .Where(m => m.Id == report.TargetId && m.Conversation.ListingId != null)
                    .Select(m => new { m.Id, ListingId = m.Conversation.ListingId!.Value })
                    .FirstOrDefault();
                if (listingConversation != null)
                    return View("ReviewListing", BuildListingReview(report, viewModel.ReviewerName, listingConversation.ListingId, listingConversation.Id));
            }

            // Retrouver l'alerte concernée (et, pour une conversation, le message signalé)
            int alertId = report.TargetId;
            int? reportedMessageId = null;
            int? reportedSenderUserId = null;

            if (report.TargetType == ReportTargetType.Message)
            {
                var reportedMessage = _myDb.Messages
                    .Where(m => m.Id == report.TargetId)
                    .Select(m => new { m.Id, m.SenderUserId, AlertId = m.Conversation.AlertId ?? 0 })
                    .FirstOrDefault();
                if (reportedMessage is null) return View(viewModel);   // AlertFound = false

                alertId = reportedMessage.AlertId;
                reportedMessageId = reportedMessage.Id;
                reportedSenderUserId = reportedMessage.SenderUserId;
            }

            // Alerte : marque et modèle seulement, jamais la plaque ni le propriétaire
            var alert = _myDb.VehicleAlerts
                .Where(a => a.Id == alertId)
                .Select(a => new
                {
                    a.Id,
                    a.Category,
                    a.Urgency,
                    a.Status,
                    a.ModerationStatus,
                    a.OriginalMessage,
                    a.AiProcessedMessage,
                    a.AiModel,
                    a.CreatedAt,
                    a.ScannerSessionId,
                    OwnerId = a.Vehicle.OwnerId,
                    VehicleName = a.Vehicle.Brand + " " + a.Vehicle.Model
                })
                .FirstOrDefault();

            if (alert is null) return View(viewModel);   // AlertFound = false : la vue l'indique

            viewModel.AlertFound = true;
            viewModel.Category = alert.Category;
            viewModel.Urgency = alert.Urgency;
            viewModel.AlertStatus = alert.Status;
            viewModel.AlertModeration = alert.ModerationStatus;
            viewModel.OriginalMessage = alert.OriginalMessage;
            viewModel.AiProcessedMessage = alert.AiProcessedMessage;
            viewModel.AiModel = alert.AiModel;
            viewModel.AlertCreatedAt = alert.CreatedAt;
            viewModel.VehicleName = alert.VehicleName;

            // Qui signale, qui est signalé : des rôles, jamais des noms
            if (ReportDisplay.IsAutomatic(report.ReporterUserId, report.TargetType))
                viewModel.ReporterLabel = "l'IA (signalement automatique)";
            else if (report.ReporterUserId == null)
                viewModel.ReporterLabel = "la personne qui a scanné (anonyme)";
            else if (report.ReporterUserId == alert.OwnerId)
                viewModel.ReporterLabel = "le propriétaire du véhicule";
            else
                viewModel.ReporterLabel = "la personne qui a scanné (avec son compte)";

            // Une alerte est toujours envoyée par le scanner ; un message, par le scanner ou par le propriétaire
            viewModel.ReportedPartyIsScanner = report.TargetType == ReportTargetType.Alert
                                               || reportedSenderUserId != alert.OwnerId;

            // Conversation liée à l'alerte (s'il y en a une)
            viewModel.Messages = _myDb.Messages
                .Where(m => m.Conversation.AlertId == alert.Id && !m.IsDeleted)
                .OrderBy(m => m.Id)
                .Select(m => new ModerationMessageItem
                {
                    Id = m.Id,
                    FromScanner = m.SenderUserId != alert.OwnerId,
                    IsReported = m.Id == reportedMessageId,
                    Content = m.Content,
                    SentAt = m.SentAt,
                    Hidden = m.ModerationStatus != ModerationStatus.Visible
                })
                .ToList();

            // Historique de la session du scanner : des compteurs, jamais l'IP
            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == alert.ScannerSessionId);
            if (session != null)
            {
                viewModel.AlertCountFromSession = session.AlertCount;
                viewModel.AbuseReportCount = session.AbuseReportCount;
                viewModel.SessionBanned = session.IsBlacklisted
                                          && (session.BlacklistedUntil == null || session.BlacklistedUntil > DateTime.UtcNow);
                viewModel.BannedUntil = session.BlacklistedUntil;
            }

            viewModel.RecentAlertsFromSession = _myDb.VehicleAlerts
                .Where(a => a.ScannerSessionId == alert.ScannerSessionId)
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .Select(a => new ModerationSessionAlertItem
                {
                    CreatedAt = a.CreatedAt,
                    Category = a.Category,
                    Status = a.Status,
                    VehicleName = a.Vehicle.Brand + " " + a.Vehicle.Model,
                    IsThisAlert = a.Id == alert.Id
                })
                .ToList();

            return View(viewModel);
        }

        // ==================== DÉCISION : CLASSER SANS SUITE ====================

        [HttpPost("{id:int}/dismiss")]
        [ValidateAntiForgeryToken]
        public IActionResult Dismiss(int id, string? comment)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var report = FindReport(id);
            if (report is null) return NotFound();

            var error = CheckDecision(report, comment);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Review", new { id });
            }

            // Rien d'autre ne change : l'alerte ou la conversation reste dans l'état où la personne l'a laissée.
            // Seule exception : une alerte signalée par l'IA (Flagged) redevient normale.
            if (report.TargetType == ReportTargetType.Alert)
            {
                var flaggedAlert = _myDb.VehicleAlerts.FirstOrDefault(a => a.Id == report.TargetId
                                                                           && a.ModerationStatus == ModerationStatus.Flagged);
                if (flaggedAlert != null)
                {
                    flaggedAlert.ModerationStatus = ModerationStatus.Visible;
                    flaggedAlert.UpdatedAt = DateTime.UtcNow;
                }
            }

            CloseReport(report, ReportStatus.Dismissed, staff.Id, comment);
            AddAudit(staff.Id, "ReportDismissed", nameof(Report), report.Id);
            NotifyReporter(report, actioned: false);
            var duplicates = CloseDuplicateForumReports(report, ReportStatus.Dismissed, staff.Id, comment);

            _myDb.SaveChanges();
            PushToReporters(duplicates);

            if (report.ReporterUserId != null) _push.PushNew(report.ReporterUserId.Value, "Signalement examiné");

            TempData["Success"] = "Signalement classé sans suite.";
            return RedirectToAction("Index");
        }

        // ==================== DÉCISION : CONFIRMER L'ABUS ====================

        [HttpPost("{id:int}/confirm")]
        [ValidateAntiForgeryToken]
        public IActionResult Confirm(int id, string? comment, bool banSession = false)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var report = FindReport(id);
            if (report is null) return NotFound();

            var error = CheckDecision(report, comment);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Review", new { id });
            }

            bool banned = false;
            int? forumAuthorId = null;   // auteur du contenu masqué (forum ou annonce), à prévenir en temps réel
            bool isForum = report.TargetType == ReportTargetType.Post || report.TargetType == ReportTargetType.Comment;
            if (report.TargetType == ReportTargetType.Alert)
                banned = HideAlert(report.TargetId, banSession, staff.Id);
            else if (report.TargetType == ReportTargetType.Message)
                banned = HideReportedMessages(report.TargetId, banSession, staff.Id);
            else if (report.TargetType == ReportTargetType.Listing)
                forumAuthorId = HideListing(report);
            else
                forumAuthorId = HideForumContent(report);

            CloseReport(report, ReportStatus.Actioned, staff.Id, comment);
            AddAudit(staff.Id, "ReportActioned", nameof(Report), report.Id);
            NotifyReporter(report, actioned: true);
            var duplicates = CloseDuplicateForumReports(report, ReportStatus.Actioned, staff.Id, comment);

            _myDb.SaveChanges();
            if (forumAuthorId != null) duplicates.Add(forumAuthorId.Value);
            PushToReporters(duplicates);

            if (report.ReporterUserId != null) _push.PushNew(report.ReporterUserId.Value, "Signalement examiné");

            if (report.TargetType == ReportTargetType.Listing)
            {
                TempData["Success"] = "Abus confirmé : l'annonce est retirée de la marketplace.";
                return RedirectToAction("Index");
            }

            if (isForum)
            {
                TempData["Success"] = report.TargetType == ReportTargetType.Post
                    ? "Abus confirmé : la publication est masquée pour tous les membres."
                    : "Abus confirmé : le commentaire est masqué pour tous les membres.";
                return RedirectToAction("Index");
            }

            string what = report.TargetType == ReportTargetType.Alert ? "l'alerte est masquée" : "les messages signalés sont masqués";
            TempData["Success"] = banned
                ? $"Abus confirmé : {what} et l'expéditeur ne peut plus envoyer d'alerte pendant 30 jours."
                : $"Abus confirmé : {what}.";
            return RedirectToAction("Index");
        }

        // ==================== OUTILS ====================

        // Ligne de la liste des signalements (lue en base, avant mise en forme pour la vue)
        private class ReportRow
        {
            public int Id { get; set; }
            public ReportTargetType TargetType { get; set; }
            public ReportReason Reason { get; set; }
            public ReportStatus Status { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime? ReviewedAt { get; set; }
            public int TargetId { get; set; }
        }

        // Signalement traité par cette page (alerte, message, forum, annonce), sinon null
        private Report? FindReport(int id)
        {
            return _myDb.Reports.FirstOrDefault(r => r.Id == id
                                                     && !r.IsDeleted
                                                     && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message
                                                         || r.TargetType == ReportTargetType.Post || r.TargetType == ReportTargetType.Comment
                                                         || r.TargetType == ReportTargetType.Listing));
        }

        // Renvoie un message d'erreur, ou null si la décision peut être prise
        private static string? CheckDecision(Report report, string? comment)
        {
            if (report.Status != ReportStatus.Open)
                return "Ce signalement a déjà été traité.";

            if ((comment ?? "").Trim().Length > MaxCommentLength)
                return $"Le commentaire ne doit pas dépasser {MaxCommentLength} caractères.";

            return null;
        }

        // Alerte confirmée comme abus : masquée chez le propriétaire. Renvoie true si l'expéditeur a été bloqué.
        private bool HideAlert(int alertId, bool banSession, int staffId)
        {
            var alert = _myDb.VehicleAlerts.FirstOrDefault(a => a.Id == alertId);
            if (alert == null) return false;

            alert.ModerationStatus = ModerationStatus.Hidden;
            alert.UpdatedAt = DateTime.UtcNow;

            return banSession && BanSession(alert.ScannerSessionId, staffId);
        }

        // Conversation confirmée comme abus : tous les messages de la personne signalée sont masqués
        // et la conversation est fermée. Seul l'expéditeur de l'alerte (le scanner) peut être bloqué ici ;
        // bloquer un compte relève de la gestion des utilisateurs (étape 12).
        private bool HideReportedMessages(int messageId, bool banSession, int staffId)
        {
            var reported = _myDb.Messages.FirstOrDefault(m => m.Id == messageId);
            if (reported == null) return false;

            // Même expéditeur : même SenderUserId (null = scanner anonyme)
            var messagesToHide = _myDb.Messages
                .Where(m => m.ConversationId == reported.ConversationId && m.SenderUserId == reported.SenderUserId)
                .ToList();
            foreach (var message in messagesToHide)
            {
                message.ModerationStatus = ModerationStatus.Hidden;
                message.UpdatedAt = DateTime.UtcNow;
            }

            var conversation = _myDb.Conversations.FirstOrDefault(c => c.Id == reported.ConversationId);
            if (conversation == null) return false;

            conversation.IsClosed = true;
            conversation.UpdatedAt = DateTime.UtcNow;

            int ownerId = _myDb.VehicleAlerts
                .Where(a => a.Id == conversation.AlertId)
                .Select(a => a.Vehicle.OwnerId)
                .FirstOrDefault();

            bool reportedIsScanner = reported.SenderUserId != ownerId;
            if (!banSession || !reportedIsScanner || conversation.ScannerSessionId == null) return false;

            return BanSession(conversation.ScannerSessionId.Value, staffId);
        }

        // ---------- Marketplace (étape 11c-2) ----------

        // reportedMessageId null = l'annonce est signalée ; sinon un message d'une conversation de cette annonce
        private ModerationListingReviewViewModel BuildListingReview(Report report, string? reviewerName, int listingId, int? reportedMessageId)
        {
            var vm = new ModerationListingReviewViewModel
            {
                Id = report.Id,
                IsConversation = reportedMessageId != null,
                Reason = report.Reason,
                Details = report.Details,
                Status = report.Status,
                CreatedAt = report.CreatedAt,
                ReviewedAt = report.ReviewedAt,
                ReviewerName = reviewerName,
                DecisionComment = report.DecisionComment,
                OtherOpenReports = reportedMessageId != null ? 0
                    : _myDb.Reports.Count(r => r.Id != report.Id && !r.IsDeleted && r.Status == ReportStatus.Open
                                               && r.TargetType == ReportTargetType.Listing && r.TargetId == listingId)
            };

            var listing = _myDb.Listings
                .Where(l => l.Id == listingId)
                .Select(l => new
                {
                    l.Id, l.Category, l.Condition, l.Title, l.Description, l.Price, l.City, l.CreatedAt, l.Status, l.IsDeleted,
                    l.ModerationStatus, l.SellerId, Pseudo = l.Seller.Pseudo
                })
                .FirstOrDefault();
            if (listing is null) return vm;   // Found = false

            vm.Found = true;
            vm.ListingId = listing.Id;
            vm.Category = listing.Category;
            vm.Condition = listing.Condition;
            vm.Title = listing.Title;
            vm.Description = listing.Description;
            vm.Price = listing.Price;
            vm.City = listing.City;
            vm.ListingCreatedAt = listing.CreatedAt;
            vm.IsSold = listing.Status == ListingStatus.Sold;
            vm.DeletedBySeller = listing.IsDeleted;
            vm.HiddenByModeration = listing.ModerationStatus == ModerationStatus.Hidden || listing.ModerationStatus == ModerationStatus.Removed;
            vm.SellerPseudo = listing.Pseudo ?? "Membre";

            // Historique du vendeur : des compteurs seulement
            var now = DateTime.UtcNow;
            int sellerId = listing.SellerId;
            vm.SellerActiveCount = _myDb.Listings.Count(l => l.SellerId == sellerId && !l.IsDeleted && l.Status == ListingStatus.Active
                                                             && l.ExpiresAt > now && l.ModerationStatus == ModerationStatus.Visible);
            vm.SellerConfirmedReports = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Actioned
                && r.TargetType == ReportTargetType.Listing && _myDb.Listings.Any(l => l.Id == r.TargetId && l.SellerId == sellerId));

            // Qui signale : un rôle et un pseudo, jamais un nom
            var reporterPseudo = _myDb.Users.Where(u => u.Id == report.ReporterUserId).Select(u => u.Pseudo).FirstOrDefault() ?? "Membre";
            vm.ReporterLabel = report.ReporterUserId == sellerId ? $"le vendeur @{reporterPseudo}"
                : reportedMessageId != null ? $"l'acheteur @{reporterPseudo}"
                : $"un membre (@{reporterPseudo})";

            if (reportedMessageId != null)
            {
                int conversationId = _myDb.Messages.Where(m => m.Id == reportedMessageId).Select(m => m.ConversationId).First();
                vm.Messages = _myDb.Messages
                    .Where(m => m.ConversationId == conversationId && !m.IsDeleted)
                    .OrderBy(m => m.Id)
                    .Select(m => new ModerationListingMessageItem
                    {
                        FromSeller = m.SenderUserId == sellerId,
                        AuthorLabel = (m.SenderUserId == sellerId ? "Vendeur @" : "Acheteur @") + (m.SenderUser!.Pseudo ?? "Membre"),
                        IsReported = m.Id == reportedMessageId,
                        Content = m.Content,
                        SentAt = m.SentAt,
                        Hidden = m.ModerationStatus != ModerationStatus.Visible
                    })
                    .ToList();
            }
            return vm;
        }

        // Annonce confirmée comme abus : retirée de la marketplace (les conversations ne peuvent plus recevoir de message),
        // le vendeur est prévenu par une notification neutre. Renvoie l'identifiant du vendeur.
        private int? HideListing(Report report)
        {
            var listing = _myDb.Listings.FirstOrDefault(l => l.Id == report.TargetId);
            if (listing == null) return null;

            listing.ModerationStatus = ModerationStatus.Hidden;
            listing.UpdatedAt = DateTime.UtcNow;

            var title = listing.Title.Length > 60 ? listing.Title.Substring(0, 60) + "…" : listing.Title;
            _myDb.Notifications.Add(new Notification
            {
                UserId = listing.SellerId,
                Type = NotificationType.ModerationDecision,
                Channel = NotificationChannel.InApp,
                Title = "Annonce retirée par la modération",
                Body = $"Votre annonce « {title} » a été retirée car elle ne respecte pas les règles de la marketplace (arnaque, objet interdit, contenu inapproprié)."
            });
            return listing.SellerId;
        }

        // ---------- Forum (étape 11b) ----------

        private ModerationForumReviewViewModel BuildForumReview(Report report, string? reviewerName)
        {
            var vm = new ModerationForumReviewViewModel
            {
                Id = report.Id,
                TargetType = report.TargetType,
                Reason = report.Reason,
                Details = report.Details,
                Status = report.Status,
                CreatedAt = report.CreatedAt,
                ReviewedAt = report.ReviewedAt,
                ReviewerName = reviewerName,
                DecisionComment = report.DecisionComment,
                OtherOpenReports = _myDb.Reports.Count(r => r.Id != report.Id && !r.IsDeleted && r.Status == ReportStatus.Open
                                                            && r.TargetType == report.TargetType && r.TargetId == report.TargetId)
            };

            int authorId;
            if (report.TargetType == ReportTargetType.Post)
            {
                var post = _myDb.Posts
                    .Where(p => p.Id == report.TargetId)
                    .Select(p => new { p.Id, p.Category, p.Title, p.Content, p.CreatedAt, p.IsDeleted, p.ModerationStatus, p.AuthorId, Pseudo = p.Author.Pseudo })
                    .FirstOrDefault();
                if (post is null) return vm;   // Found = false

                authorId = post.AuthorId;
                vm.PostId = post.Id;
                vm.PostCategory = post.Category;
                vm.PostTitle = post.Title;
                vm.PostContent = post.Content;
                vm.Content = post.Content;
                vm.ContentCreatedAt = post.CreatedAt;
                vm.DeletedByAuthor = post.IsDeleted;
                vm.HiddenByModeration = post.ModerationStatus == ModerationStatus.Hidden || post.ModerationStatus == ModerationStatus.Removed;
                vm.PostStillVisible = !vm.DeletedByAuthor && !vm.HiddenByModeration;
                vm.AuthorPseudo = post.Pseudo ?? "Membre";
            }
            else
            {
                var comment = _myDb.PostComments
                    .Where(c => c.Id == report.TargetId)
                    .Select(c => new
                    {
                        c.Content, c.CreatedAt, c.IsDeleted, c.ModerationStatus, c.AuthorId, Pseudo = c.Author.Pseudo,
                        ParentContent = c.ParentComment != null ? c.ParentComment.Content : null,
                        c.PostId, PostCategory = c.Post.Category, PostTitle = c.Post.Title, PostContent = c.Post.Content,
                        PostVisible = !c.Post.IsDeleted && c.Post.ModerationStatus != ModerationStatus.Hidden
                                      && c.Post.ModerationStatus != ModerationStatus.Removed
                    })
                    .FirstOrDefault();
                if (comment is null) return vm;

                authorId = comment.AuthorId;
                vm.PostId = comment.PostId;
                vm.CommentId = report.TargetId;
                vm.PostCategory = comment.PostCategory;
                vm.PostTitle = comment.PostTitle;
                vm.PostContent = comment.PostContent.Length > 400 ? comment.PostContent.Substring(0, 400) + "…" : comment.PostContent;
                vm.ParentComment = comment.ParentContent;
                vm.Content = comment.Content;
                vm.ContentCreatedAt = comment.CreatedAt;
                vm.DeletedByAuthor = comment.IsDeleted;
                vm.HiddenByModeration = comment.ModerationStatus == ModerationStatus.Hidden || comment.ModerationStatus == ModerationStatus.Removed;
                vm.PostStillVisible = comment.PostVisible;
                vm.AuthorPseudo = comment.Pseudo ?? "Membre";
            }

            vm.Found = true;

            // Historique de l'auteur : des compteurs seulement
            vm.AuthorPostCount = _myDb.Posts.Count(p => p.AuthorId == authorId && !p.IsDeleted);
            vm.AuthorCommentCount = _myDb.PostComments.Count(c => c.AuthorId == authorId && !c.IsDeleted);
            vm.AuthorConfirmedReports = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Actioned
                && ((r.TargetType == ReportTargetType.Post && _myDb.Posts.Any(p => p.Id == r.TargetId && p.AuthorId == authorId))
                    || (r.TargetType == ReportTargetType.Comment && _myDb.PostComments.Any(c => c.Id == r.TargetId && c.AuthorId == authorId))));
            return vm;
        }

        // Publication ou commentaire confirmé comme abus : masqué pour tous, l'auteur est prévenu (notification neutre, sans lien).
        // Renvoie l'identifiant de l'auteur (null si le contenu n'existe plus).
        private int? HideForumContent(Report report)
        {
            int authorId;
            string what;
            if (report.TargetType == ReportTargetType.Post)
            {
                var post = _myDb.Posts.FirstOrDefault(p => p.Id == report.TargetId);
                if (post == null) return null;
                post.ModerationStatus = ModerationStatus.Hidden;
                post.UpdatedAt = DateTime.UtcNow;
                authorId = post.AuthorId;
                what = "Une de vos publications a été masquée";
            }
            else
            {
                var comment = _myDb.PostComments.FirstOrDefault(c => c.Id == report.TargetId);
                if (comment == null) return null;
                comment.ModerationStatus = ModerationStatus.Hidden;
                comment.UpdatedAt = DateTime.UtcNow;
                authorId = comment.AuthorId;
                what = "Un de vos commentaires a été masqué";

                // Compteur de la publication (commentaires visibles seulement ; celui-ci n'est pas encore enregistré)
                var post = _myDb.Posts.FirstOrDefault(p => p.Id == comment.PostId);
                if (post != null)
                {
                    post.CommentsCount = _myDb.PostComments.Count(c => c.PostId == post.Id && c.Id != comment.Id && !c.IsDeleted
                                                                       && c.ModerationStatus != ModerationStatus.Hidden
                                                                       && c.ModerationStatus != ModerationStatus.Removed);
                }
            }

            _myDb.Notifications.Add(new Notification
            {
                UserId = authorId,
                Type = NotificationType.ModerationDecision,
                Channel = NotificationChannel.InApp,
                Title = "Contenu retiré par la modération",
                Body = what + " car il ne respecte pas les règles de la communauté (respect, pas de données personnelles, pas de publicité)."
            });
            return authorId;
        }

        // Plusieurs membres peuvent signaler le même contenu : une seule décision les traite tous.
        // Renvoie les personnes à prévenir en temps réel (après SaveChanges).
        private List<int> CloseDuplicateForumReports(Report report, ReportStatus status, int staffId, string? comment)
        {
            var toPush = new List<int>();
            if (report.TargetType != ReportTargetType.Post && report.TargetType != ReportTargetType.Comment
                && report.TargetType != ReportTargetType.Listing) return toPush;

            var others = _myDb.Reports
                .Where(r => r.Id != report.Id && !r.IsDeleted && r.Status == ReportStatus.Open
                            && r.TargetType == report.TargetType && r.TargetId == report.TargetId)
                .ToList();
            foreach (var other in others)
            {
                CloseReport(other, status, staffId, comment);
                AddAudit(staffId, status == ReportStatus.Actioned ? "ReportActioned" : "ReportDismissed", nameof(Report), other.Id);
                NotifyReporter(other, actioned: status == ReportStatus.Actioned);
                if (other.ReporterUserId != null) toPush.Add(other.ReporterUserId.Value);
            }
            return toPush;
        }

        private void PushToReporters(List<int> userIds)
        {
            foreach (var userId in userIds.Distinct()) _push.PushNew(userId, "Notification de la modération");
        }

        private bool BanSession(int sessionId, int staffId)
        {
            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == sessionId);
            if (session == null) return false;

            session.IsBlacklisted = true;
            session.BlacklistedUntil = DateTime.UtcNow.Add(BanDuration);
            session.UpdatedAt = DateTime.UtcNow;
            AddAudit(staffId, "ScannerSessionBanned", nameof(ScannerSession), session.Id);
            return true;
        }

        private static void CloseReport(Report report, ReportStatus status, int staffId, string? comment)
        {
            comment = (comment ?? "").Trim();

            report.Status = status;
            report.ReviewedByUserId = staffId;
            report.ReviewedAt = DateTime.UtcNow;
            report.DecisionComment = comment.Length > 0 ? comment : null;
            report.UpdatedAt = DateTime.UtcNow;
        }

        // Notification neutre : la personne apprend que son signalement a été examiné, sans détail sur l'autre personne.
        // Pas de lien : le contenu confirmé comme abus est masqué. Un scanner anonyme n'a pas de compte : rien à envoyer.
        private void NotifyReporter(Report report, bool actioned)
        {
            if (report.ReporterUserId == null) return;

            _myDb.Notifications.Add(new Notification
            {
                UserId = report.ReporterUserId.Value,
                Type = NotificationType.ModerationDecision,
                Channel = NotificationChannel.InApp,
                Title = "Signalement examiné",
                Body = actioned
                    ? "Notre équipe a examiné votre signalement et a pris des mesures. Merci de nous aider à garder Nbehni sûr."
                    : "Notre équipe a examiné votre signalement. Aucune mesure supplémentaire n'a été nécessaire."
            });
        }

        // Identifiants seulement : ni motif, ni commentaire (texte libre) dans l'audit
        private void AddAudit(int staffId, string action, string entityName, int entityId)
        {
            _myDb.AuditLogs.Add(new AuditLog
            {
                UserId = staffId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId
            });
        }
    }
}
