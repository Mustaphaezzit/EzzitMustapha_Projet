using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Liste noire des scanners (Admin et Modérateur).
    // Un scanner est anonyme : on agit sur sa session (empreinte hachée de l'IP), jamais sur une IP en clair.
    // Une session bloquée ne peut plus envoyer d'alerte (ScanController) ni écrire dans le chat (ChatController).
    [Route("admin/scanners")]
    public class AdminScannersController : AdminBaseController
    {
        private const int PageSize = 20;

        public AdminScannersController(MyDbContext myDb) : base(myDb) { }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(string filter = "blocked", int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff == null) return RedirectToAction("Index", "Auth");

            var now = DateTime.UtcNow;

            if (filter != "suspect" && filter != "all")
            {
                filter = "blocked";
            }

            // Compteurs des trois onglets
            int blockedCount = _myDb.ScannerSessions
                .Where(s => !s.IsDeleted && s.IsBlacklisted && (s.BlacklistedUntil == null || s.BlacklistedUntil > now))
                .Count();
            // À surveiller : au moins un signalement d'abus, et pas (ou plus) bloquée
            int suspectCount = _myDb.ScannerSessions
                .Where(s => !s.IsDeleted && s.AbuseReportCount > 0
                            && (!s.IsBlacklisted || (s.BlacklistedUntil != null && s.BlacklistedUntil <= now)))
                .Count();
            int allCount = _myDb.ScannerSessions
                .Where(s => !s.IsDeleted)
                .Count();

            int totalCount = blockedCount;
            if (filter == "suspect") totalCount = suspectCount;
            if (filter == "all") totalCount = allCount;

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;
            int skip = (page - 1) * PageSize;

            // La page demandée, selon l'onglet
            List<ScannerSession> sessions;
            if (filter == "suspect")
            {
                sessions = _myDb.ScannerSessions
                    .Where(s => !s.IsDeleted && s.AbuseReportCount > 0
                                && (!s.IsBlacklisted || (s.BlacklistedUntil != null && s.BlacklistedUntil <= now)))
                    .OrderByDescending(s => s.AbuseReportCount)
                    .ThenByDescending(s => s.LastSeenAt)
                    .Skip(skip)
                    .Take(PageSize)
                    .ToList();
            }
            else if (filter == "all")
            {
                sessions = _myDb.ScannerSessions
                    .Where(s => !s.IsDeleted)
                    .OrderByDescending(s => s.LastSeenAt)
                    .Skip(skip)
                    .Take(PageSize)
                    .ToList();
            }
            else
            {
                sessions = _myDb.ScannerSessions
                    .Where(s => !s.IsDeleted && s.IsBlacklisted && (s.BlacklistedUntil == null || s.BlacklistedUntil > now))
                    .OrderByDescending(s => s.UpdatedAt)
                    .Skip(skip)
                    .Take(PageSize)
                    .ToList();
            }

            var items = new List<AdminScannerItem>();
            foreach (var s in sessions)
            {
                // Alertes envoyées par cette session
                var alertIds = _myDb.VehicleAlerts
                    .Where(a => a.ScannerSessionId == s.Id)
                    .Select(a => a.Id)
                    .ToList();

                int vehicleCount = _myDb.VehicleAlerts
                    .Where(a => a.ScannerSessionId == s.Id)
                    .Select(a => a.VehicleId)
                    .Distinct()
                    .Count();

                int confirmedAbuseCount = _myDb.Reports
                    .Where(r => !r.IsDeleted && r.Status == ReportStatus.Actioned
                                && r.TargetType == ReportTargetType.Alert && alertIds.Contains(r.TargetId))
                    .Count();

                var item = new AdminScannerItem();
                item.Id = s.Id;
                item.ShortHash = ShortHash(s.IpHash);
                item.AlertCount = s.AlertCount;
                item.VehicleCount = vehicleCount;
                item.AbuseReportCount = s.AbuseReportCount;
                item.ConfirmedAbuseCount = confirmedAbuseCount;
                item.FirstSeenAt = s.FirstSeenAt;
                item.LastSeenAt = s.LastSeenAt;
                item.IsBanned = s.IsBlacklisted && (s.BlacklistedUntil == null || s.BlacklistedUntil > now);
                item.BannedUntil = s.BlacklistedUntil;
                items.Add(item);
            }

            ViewBag.Filter = filter;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;
            ViewBag.BlockedCount = blockedCount;
            ViewBag.SuspectCount = suspectCount;
            ViewBag.AllCount = allCount;
            return View(items);
        }

        // ==================== ACTIONS ====================

        // Bloquer, ou changer la durée d'un blocage en cours (days = 0 : sans fin)
        [HttpPost("{id:int}/bloquer")]
        [ValidateAntiForgeryToken]
        public IActionResult Ban(int id, int days, string? filter, int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff == null) return RedirectToAction("Index", "Auth");

            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == id && !s.IsDeleted);
            if (session == null) return NotFound();

            if (days != 7 && days != 30 && days != 90 && days != 0)
            {
                TempData["Error"] = "Choisissez une durée de blocage.";
                return RedirectToAction("Index", new { filter, page });
            }

            session.IsBlacklisted = true;
            session.UpdatedAt = DateTime.UtcNow;
            if (days == 0)
            {
                session.BlacklistedUntil = null;
                AddAudit(staff.Id, "ScannerSessionBanned", session.Id, "sans fin");
                TempData["Success"] = "Session #" + session.Id + " bloquée sans limite de durée.";
            }
            else
            {
                session.BlacklistedUntil = DateTime.UtcNow.AddDays(days);
                AddAudit(staff.Id, "ScannerSessionBanned", session.Id, days + " jours");
                TempData["Success"] = "Session #" + session.Id + " bloquée pour " + days + " jours.";
            }
            _myDb.SaveChanges();

            return RedirectToAction("Index", new { filter, page });
        }

        [HttpPost("{id:int}/debloquer")]
        [ValidateAntiForgeryToken]
        public IActionResult Unban(int id, string? filter, int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff == null) return RedirectToAction("Index", "Auth");

            var session = _myDb.ScannerSessions.FirstOrDefault(s => s.Id == id && !s.IsDeleted);
            if (session == null) return NotFound();

            if (session.IsBlacklisted)
            {
                session.IsBlacklisted = false;
                session.BlacklistedUntil = null;
                session.UpdatedAt = DateTime.UtcNow;
                AddAudit(staff.Id, "ScannerSessionUnbanned", session.Id, null);
                _myDb.SaveChanges();
            }

            TempData["Success"] = "Session #" + session.Id + " débloquée : elle peut de nouveau envoyer des alertes.";
            return RedirectToAction("Index", new { filter, page });
        }

        // ==================== OUTILS ====================

        // Les 10 premiers caractères de l'empreinte suffisent pour reconnaître une session
        private static string ShortHash(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return "—";
            if (hash.Length <= 10) return hash;
            return hash.Substring(0, 10);
        }

        // Identifiants et durée seulement : jamais l'empreinte, ni de donnée personnelle
        private void AddAudit(int staffId, string action, int sessionId, string? details)
        {
            var log = new AuditLog();
            log.UserId = staffId;
            log.Action = action;
            log.EntityName = nameof(ScannerSession);
            log.EntityId = sessionId;
            log.Details = details ?? "";
            _myDb.AuditLogs.Add(log);
        }
    }
}
