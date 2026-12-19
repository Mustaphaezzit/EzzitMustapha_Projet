using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // File de modération (étape 10) : Admin et Moderator.
    // Deux sortes de signalements : une alerte (TargetType = Alert, TargetId = id de l'alerte)
    // et une conversation (TargetType = Message, TargetId = id du dernier message de la personne signalée).
    // Le modérateur voit le contenu nécessaire à la décision, jamais l'identité des personnes (ni nom, ni e-mail, ni plaque).
    [Route("admin/moderation")]
    public class AdminModerationController : AdminBaseController
    {
        private const int PageSize = 20;
        private const int MaxCommentLength = 500;
        private static readonly TimeSpan BanDuration = TimeSpan.FromDays(30);

        private readonly NotificationPushService _push;
        private readonly ILogger<AdminModerationController> _logger;

        public AdminModerationController(MyDbContext myDb, NotificationPushService push, ILogger<AdminModerationController> logger)
            : base(myDb)
        {
            _push = push;
            _logger = logger;
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(bool closed = false, int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var query = ModeratedReports();
            int openCount = query.Count(r => r.Status == ReportStatus.Open);
            int closedCount = query.Count(r => r.Status != ReportStatus.Open);

            // À examiner : les plus anciens d'abord (file d'attente). Traités : les plus récents d'abord.
            if (closed)
                query = query.Where(r => r.Status != ReportStatus.Open).OrderByDescending(r => r.ReviewedAt);
            else
                query = query.Where(r => r.Status == ReportStatus.Open).OrderBy(r => r.CreatedAt);

            int totalCount = closed ? closedCount : openCount;
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var reports = query
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(r => new { r.Id, r.TargetType, r.Reason, r.Status, r.CreatedAt, r.ReviewedAt, r.TargetId })
                .ToList();

            // Messages signalés de cette page (une requête) : leur texte et leur alerte
            var messageIds = reports.Where(r => r.TargetType == ReportTargetType.Message).Select(r => r.TargetId).ToList();
            var messages = _myDb.Messages
                .Where(m => messageIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Content, AlertId = m.Conversation.AlertId ?? 0 })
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

            var items = new List<ModerationListItem>();
            foreach (var r in reports)
            {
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

            _myDb.SaveChanges();

            _logger.LogInformation("Signalement {ReportId} classé sans suite par l'utilisateur {StaffId}", report.Id, staff.Id);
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

            bool banned;
            if (report.TargetType == ReportTargetType.Alert)
                banned = HideAlert(report.TargetId, banSession, staff.Id);
            else
                banned = HideReportedMessages(report.TargetId, banSession, staff.Id);

            CloseReport(report, ReportStatus.Actioned, staff.Id, comment);
            AddAudit(staff.Id, "ReportActioned", nameof(Report), report.Id);
            NotifyReporter(report, actioned: true);

            _myDb.SaveChanges();

            _logger.LogInformation("Signalement {ReportId} confirmé par l'utilisateur {StaffId}", report.Id, staff.Id);
            if (report.ReporterUserId != null) _push.PushNew(report.ReporterUserId.Value, "Signalement examiné");

            string what = report.TargetType == ReportTargetType.Alert ? "l'alerte est masquée" : "les messages signalés sont masqués";
            TempData["Success"] = banned
                ? $"Abus confirmé : {what} et l'expéditeur ne peut plus envoyer d'alerte pendant 30 jours."
                : $"Abus confirmé : {what}.";
            return RedirectToAction("Index");
        }

        // ==================== OUTILS ====================

        private IQueryable<Report> ModeratedReports()
        {
            return _myDb.Reports.Where(r => !r.IsDeleted
                                            && (r.TargetType == ReportTargetType.Alert || r.TargetType == ReportTargetType.Message));
        }

        private Report? FindReport(int id)
        {
            return ModeratedReports().FirstOrDefault(r => r.Id == id);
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
