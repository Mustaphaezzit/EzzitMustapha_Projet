using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    [Route("admin")]
    public class AdminDashboardController : AdminBaseController
    {
        private readonly DataRetentionService _retention;

        public AdminDashboardController(MyDbContext myDb, DataRetentionService retention) : base(myDb)
        {
            _retention = retention;
        }

        // ==================== TABLEAU DE BORD ====================

        [HttpGet("")]
        public IActionResult Index()
        {
            var staff = GetCurrentStaff();
            if (staff == null) return RedirectToAction("Index", "Auth");

            bool isAdmin = staff.Role == UserRole.Admin;
            var now = DateTime.UtcNow;
            var weekAgo = now.AddDays(-7);

            // Les 5 demandes qui attendent depuis le plus longtemps
            var oldestPending = _myDb.Vehicles
                .Where(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Pending)
                .Select(v => new AdminVehicleListItem
                {
                    Id = v.Id,
                    Brand = v.Brand,
                    Model = v.Model,
                    Color = v.Color,
                    Year = v.Year,
                    LicensePlate = v.LicensePlate,
                    OwnerName = v.Owner.FullName,
                    SubmittedAt = v.Documents.Max(d => (DateTime?)d.CreatedAt)
                })
                .OrderBy(i => i.SubmittedAt)
                .ThenBy(i => i.Id)
                .Take(5)
                .ToList();

            var viewModel = new AdminDashboardViewModel();
            viewModel.FirstName = FirstNameOf(staff.FullName);
            viewModel.IsAdmin = isAdmin;
            viewModel.OldestPending = oldestPending;
            if (oldestPending.Count > 0)
            {
                viewModel.OldestPendingAt = oldestPending[0].SubmittedAt;
            }

            // Véhicules et modération
            viewModel.PendingCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Pending);
            viewModel.VerifiedCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Verified);
            viewModel.RejectedCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Rejected);
            viewModel.OpenReportCount = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Open);

            // Activité des 7 derniers jours
            viewModel.AlertsThisWeek = _myDb.VehicleAlerts.Count(a => !a.IsDeleted && a.CreatedAt >= weekAgo);
            viewModel.ConversationsThisWeek = _myDb.Conversations.Count(c => !c.IsDeleted && c.CreatedAt >= weekAgo);
            viewModel.PostsThisWeek = _myDb.Posts.Count(p => !p.IsDeleted && p.CreatedAt >= weekAgo);
            viewModel.ListingsThisWeek = _myDb.Listings.Count(l => !l.IsDeleted && l.CreatedAt >= weekAgo);
            viewModel.ReportsThisWeek = _myDb.Reports.Count(r => !r.IsDeleted && r.CreatedAt >= weekAgo);
            viewModel.BannedScannerCount = _myDb.ScannerSessions.Count(s => !s.IsDeleted && s.IsBlacklisted
                                                                         && (s.BlacklistedUntil == null || s.BlacklistedUntil > now));

            // Chiffres sur les comptes : réservés à l'Admin
            if (isAdmin)
            {
                viewModel.UserCount = _myDb.Users.Count(u => !u.IsDeleted);
                viewModel.BlockedUserCount = _myDb.Users.Count(u => !u.IsDeleted && u.IsBlocked);
                viewModel.StaffCount = _myDb.Users.Count(u => !u.IsDeleted && (u.Role == UserRole.Admin || u.Role == UserRole.Moderator));
                viewModel.NewUsersThisWeek = _myDb.Users.Count(u => !u.IsDeleted && u.CreatedAt >= weekAgo);
            }

            return View(viewModel);
        }

        // ==================== DURÉES DE CONSERVATION ====================

        // Admin seulement, rôle revérifié en base
        [HttpPost("purger")]
        [ValidateAntiForgeryToken]
        public IActionResult Purge()
        {
            var staff = GetCurrentStaff();
            if (staff == null) return RedirectToAction("Index", "Auth");
            if (staff.Role != UserRole.Admin) return NotFound();

            var result = _retention.Purge(staff.Id);
            if (result.Total() == 0)
            {
                TempData["Success"] = "Rien à effacer : aucune donnée n'a dépassé sa durée de conservation.";
            }
            else
            {
                TempData["Success"] = "Données anciennes effacées : " + result.Describe() + ".";
            }
            return RedirectToAction("Index");
        }

        // « Mustapha Ezzit » → « Mustapha »
        private static string FirstNameOf(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "";
            string[] parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts[0];
        }
    }
}
