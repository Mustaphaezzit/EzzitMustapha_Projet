using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Extensions;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Alertes reçues par le propriétaire. Toute requête filtre par Vehicle.OwnerId == utilisateur connecté.
    public class AlertsController : OwnerBaseController
    {
        private const int PageSize = 20;
        private const int ReportsBeforeBlacklist = 3;
        private static readonly TimeSpan BlacklistDuration = TimeSpan.FromDays(30);


        private static readonly AlertStatus[] Unprocessed = { AlertStatus.New, AlertStatus.Seen, AlertStatus.Acknowledged };

        private readonly ConversationService _conversations;
        private readonly StaffNotificationService _staff;

        public AlertsController(MyDbContext myDb, ConversationService conversations, StaffNotificationService staff) : base(myDb)
        {
            _conversations = conversations;
            _staff = staff;
        }

        // Alerte visible du propriétaire connecté (véhicule non supprimé, alerte non masquée par la modération), sinon null.
        // « Flagged » (signalée par l'IA) reste visible : le propriétaire lit la version reformulée.
        private VehicleAlert? FindMyAlert(int id, int userId)
        {
            return _myDb.VehicleAlerts.FirstOrDefault(a => a.Id == id
                                                           && a.Vehicle.OwnerId == userId
                                                           && !a.Vehicle.IsDeleted
                                                           && !a.IsDeleted
                                                           && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged));
        }

        // ==================== LISTE ====================

        [HttpGet]
        public IActionResult Index(int? vehicleId, AlertStatus? status, AlertUrgency? urgency, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            // Filtres véhicule et urgence : null = pas de filtre
            // Compteurs des onglets de statut (selon les filtres véhicule et urgence)
            var statusCounts = _myDb.VehicleAlerts
                .Where(a => a.Vehicle.OwnerId == user.Id && !a.Vehicle.IsDeleted && !a.IsDeleted
                            && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged)
                            && (vehicleId == null || a.VehicleId == vehicleId)
                            && (urgency == null || a.Urgency == urgency))
                .GroupBy(a => a.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionary(x => x.Status, x => x.Count);

            // Sans filtre de statut : tout sauf les abus signalés / bloqués
            int totalCount = _myDb.VehicleAlerts
                .Count(a => a.Vehicle.OwnerId == user.Id && !a.Vehicle.IsDeleted && !a.IsDeleted
                            && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged)
                            && (vehicleId == null || a.VehicleId == vehicleId)
                            && (urgency == null || a.Urgency == urgency)
                            && ((status == null && a.Status != AlertStatus.Spam && a.Status != AlertStatus.Blocked)
                                || (status != null && a.Status == status)));

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            // À traiter d'abord, puis Critique → Faible, puis les plus récentes
            var items = _myDb.VehicleAlerts
                .Where(a => a.Vehicle.OwnerId == user.Id && !a.Vehicle.IsDeleted && !a.IsDeleted
                            && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged)
                            && (vehicleId == null || a.VehicleId == vehicleId)
                            && (urgency == null || a.Urgency == urgency)
                            && ((status == null && a.Status != AlertStatus.Spam && a.Status != AlertStatus.Blocked)
                                || (status != null && a.Status == status)))
                .OrderBy(a => Unprocessed.Contains(a.Status) ? 0 : 1)
                .ThenByDescending(a => a.Urgency)
                .ThenByDescending(a => a.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(a => new AlertListItem
                {
                    Id = a.Id,
                    VehicleName = a.Vehicle.Brand + " " + a.Vehicle.Model,
                    Category = a.Category,
                    Urgency = a.Urgency,
                    Status = a.Status,
                    MessagePreview = a.AiProcessedMessage.Length > 90 ? a.AiProcessedMessage.Substring(0, 90) + "…" : a.AiProcessedMessage,
                    CreatedAt = a.CreatedAt
                })
                .ToList();

            // Badge « N nouveau(x) message(s) » de chaque alerte de la page
            var alertIds = items.Select(i => i.Id).ToList();
            var unreadByAlert = _conversations.UnreadByAlert(user.Id, alertIds);
            foreach (var item in items)
            {
                item.UnreadMessages = unreadByAlert.GetValueOrDefault(item.Id);
            }

            var viewModel = new AlertListViewModel
            {
                VehicleId = vehicleId,
                Status = status,
                Urgency = urgency,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                StatusCounts = statusCounts,
                UnprocessedCount = _myDb.VehicleAlerts.Count(a => a.Vehicle.OwnerId == user.Id && !a.Vehicle.IsDeleted && !a.IsDeleted
                                                                  && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged)
                                                                  && Unprocessed.Contains(a.Status)),
                Vehicles = _myDb.Vehicles
                    .Where(v => v.OwnerId == user.Id && !v.IsDeleted)
                    .OrderBy(v => v.Brand).ThenBy(v => v.Model)
                    .Select(v => new AlertVehicleOption { Id = v.Id, Name = v.Brand + " " + v.Model })
                    .ToList(),
                Items = items
            };

            return View(viewModel);
        }

        // ==================== DÉTAIL ====================

        [HttpGet]
        public IActionResult Details(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            // Première ouverture : Nouvelle → Vue
            if (alert.Status == AlertStatus.New)
            {
                alert.Status = AlertStatus.Seen;
                alert.SeenAt = DateTime.UtcNow;
                alert.UpdatedAt = DateTime.UtcNow;
                _myDb.SaveChanges();
            }

            // L'alerte est lue : ses notifications (cloche) le sont aussi
            if (NotificationHelper.MarkReadFor(_myDb, user.Id, NotificationReference.Alert, alert.Id))
            {
                _myDb.SaveChanges();
            }

            var vehicleName = _myDb.Vehicles
                .Where(v => v.Id == alert.VehicleId)
                .Select(v => v.Brand + " " + v.Model)
                .First();

            // Conversation anonyme : messages + marqués comme lus pour le propriétaire
            var conversation = FindConversation(alert.Id);
            var messages = conversation is null ? new List<ChatMessageItem>() : _conversations.LoadMessages(conversation.Id, user.Id);
            if (conversation is not null) _conversations.MarkRead(conversation.Id, user.Id, messages);

            return View(new AlertDetailsViewModel
            {
                HasConversation = conversation is not null,
                ConversationId = conversation?.Id,
                SenderName = conversation is null ? null : _conversations.ScannerUserName(conversation, user.Id),
                ConversationOpen = conversation is not null && ConversationService.IsOpen(conversation, alert.Status),
                ConversationClosedByOwner = conversation?.IsClosed ?? false,
                ConversationExpiresAt = conversation?.ExpiresAt,
                ConversationMessages = messages,

                Id = alert.Id,
                VehicleId = alert.VehicleId,
                VehicleName = vehicleName,
                Category = alert.Category,
                Urgency = alert.Urgency,
                Status = alert.Status,
                Message = alert.AiProcessedMessage,
                CreatedAt = alert.CreatedAt,
                SeenAt = alert.SeenAt,
                ResolvedAt = alert.ResolvedAt
            });
        }

        // ==================== CHANGER LE STATUT ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetStatus(int id, AlertStatus status)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            // Transitions autorisées (vers l'avant seulement) : Vue → Prise en compte → Résolue, ou Vue → Résolue
            bool allowed = false;
            if (alert.Status == AlertStatus.Seen && (status == AlertStatus.Acknowledged || status == AlertStatus.Resolved))
                allowed = true;
            if (alert.Status == AlertStatus.Acknowledged && status == AlertStatus.Resolved)
                allowed = true;

            if (!allowed)
            {
                this.ToastError("Ce changement de statut n'est pas possible.");
                return RedirectToAction("Details", new { id });
            }

            alert.Status = status;
            alert.UpdatedAt = DateTime.UtcNow;
            if (status == AlertStatus.Resolved) alert.ResolvedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            this.ToastSuccess(status == AlertStatus.Resolved ? "Alerte marquée comme résolue." : "Alerte prise en compte.");
            return RedirectToAction("Details", new { id });
        }

        // ==================== SIGNALER UN ABUS ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReportAbuse(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            if (alert.Status != AlertStatus.Seen && alert.Status != AlertStatus.Acknowledged)
            {
                this.ToastError("Cette alerte ne peut plus être signalée.");
                return RedirectToAction("Details", new { id });
            }

            if (reason == null || !ReportDisplay.Reasons.Contains(reason.Value))
            {
                this.ToastError("Choisissez le motif du signalement.");
                return RedirectToAction("Details", new { id });
            }

            details = (details ?? "").Trim();
            if (details.Length > ReportDisplay.MaxDetailsLength)
            {
                this.ToastError($"Le détail ne doit pas dépasser {ReportDisplay.MaxDetailsLength} caractères.");
                return RedirectToAction("Details", new { id });
            }

            // Signalement examiné ensuite par l'équipe (file de modération, étape 10)
            _myDb.Reports.Add(new Report
            {
                ReporterUserId = user.Id,
                TargetType = ReportTargetType.Alert,
                TargetId = alert.Id,
                Reason = reason.Value,
                Details = details.Length > 0 ? details : null,
                Status = ReportStatus.Open
            });

            alert.Status = AlertStatus.Spam;
            alert.UpdatedAt = DateTime.UtcNow;

            // La conversation anonyme est fermée aussi
            var abusiveConversation = FindConversation(alert.Id);
            if (abusiveConversation is not null)
            {
                abusiveConversation.IsClosed = true;
                abusiveConversation.UpdatedAt = DateTime.UtcNow;
            }

            // Le compteur d'abus est porté par la session anonyme du scanner
            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == alert.ScannerSessionId);
            if (session is not null)
            {
                session.AbuseReportCount++;
                if (session.AbuseReportCount >= ReportsBeforeBlacklist)
                {
                    session.IsBlacklisted = true;
                    session.BlacklistedUntil = DateTime.UtcNow.Add(BlacklistDuration);
                }
                session.UpdatedAt = DateTime.UtcNow;
            }

            _myDb.AuditLogs.Add(new AuditLog
            {
                UserId = user.Id,
                Action = "AlertReportedAsAbuse",
                EntityName = nameof(VehicleAlert),
                EntityId = alert.Id
            });

            _myDb.SaveChanges();
            _staff.NewReport("alerte");

            this.ToastSuccess("Merci, l'alerte a été signalée. Notre équipe va l'examiner ; les abus répétés sont bloqués automatiquement.");
            return RedirectToAction("Index");
        }

        // ==================== CONVERSATION (étape 09) ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reply(int id, string? message)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            var conversation = FindConversation(alert.Id);
            if (conversation is null || !ConversationService.IsOpen(conversation, alert.Status))
            {
                this.ToastError("Cette conversation est terminée : vous ne pouvez plus répondre.");
                return RedirectToAction("Details", new { id });
            }

            var error = _conversations.Send(conversation, user.Id, null, message, out bool masked);
            if (error is not null)
            {
                this.ToastError(error);
                return RedirectToAction("Details", new { id });
            }

            if (masked)
                this.ToastWarning("Message envoyé. Les numéros, e-mails ou liens ont été masqués pour préserver votre anonymat.");

            return Redirect(Url.Action("Details", new { id }) + "#conversation");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CloseConversation(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            var conversation = FindConversation(alert.Id);
            if (conversation is not null && !conversation.IsClosed)
            {
                _conversations.Close(conversation);
                this.ToastSuccess("Conversation fermée. La personne ne peut plus vous écrire.");
            }

            return RedirectToAction("Details", new { id });
        }

        // Signaler la conversation (étape 10b) : examinée ensuite par l'équipe, fermée tout de suite
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReportConversation(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            var conversation = FindConversation(alert.Id);
            if (conversation is null) return NotFound();

            var error = _conversations.Report(conversation, user.Id, reason, details);
            if (error != null)
            {
                this.ToastError(error);
                return Redirect(Url.Action("Details", new { id }) + "#conversation");
            }

            this.ToastSuccess("Merci, la conversation est fermée et notre équipe va l'examiner.");
            return Redirect(Url.Action("Details", new { id }) + "#conversation");
        }

        // Polling de la page Details (toutes les 10 s) : nouveaux messages après {after}
        [HttpGet]
        public IActionResult Messages(int id, int after = 0)
        {
            Response.Headers.CacheControl = "no-store";

            var user = GetCurrentUser();
            if (user is null) return Unauthorized();

            var alert = FindMyAlert(id, user.Id);
            if (alert is null) return NotFound();

            var conversation = FindConversation(alert.Id);
            if (conversation is null) return Json(new { open = false, messages = Array.Empty<ChatMessageItem>() });

            var messages = _conversations.LoadMessages(conversation.Id, user.Id, after);
            _conversations.MarkRead(conversation.Id, user.Id, messages);

            return Json(new { open = ConversationService.IsOpen(conversation, alert.Status), messages });
        }

        // Une alerte a au plus une conversation (anonyme ou avec un scanner inscrit)
        private Conversation? FindConversation(int alertId)
        {
            return _myDb.Conversations.FirstOrDefault(c => c.AlertId == alertId && !c.IsDeleted);
        }
    }
}
