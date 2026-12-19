using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    [Route("admin")]
    public class AdminDashboardController : AdminBaseController
    {
        public AdminDashboardController(MyDbContext myDb) : base(myDb) { }

        [HttpGet("")]
        public IActionResult Index()
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            bool isAdmin = staff.Role == UserRole.Admin;

            var activeVehicles = _myDb.Vehicles.Where(v => !v.IsDeleted);

            var oldestPending = activeVehicles
                .Where(v => v.VerificationStatus == VerificationStatus.Pending)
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
                .OrderBy(i => i.SubmittedAt).ThenBy(i => i.Id)
                .Take(5)
                .ToList();

            var viewModel = new AdminDashboardViewModel
            {
                FirstName = (staff.FullName ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
                IsAdmin = isAdmin,
                PendingCount = activeVehicles.Count(v => v.VerificationStatus == VerificationStatus.Pending),
                VerifiedCount = activeVehicles.Count(v => v.VerificationStatus == VerificationStatus.Verified),
                RejectedCount = activeVehicles.Count(v => v.VerificationStatus == VerificationStatus.Rejected),
                OldestPendingAt = oldestPending.FirstOrDefault()?.SubmittedAt,
                OpenReportCount = _myDb.Reports.Count(r => !r.IsDeleted && r.Status == ReportStatus.Open),
                OldestPending = oldestPending
            };

            // Chiffres sur les comptes : réservés à l'Admin
            if (isAdmin)
            {
                var users = _myDb.Users.Where(u => !u.IsDeleted);
                viewModel.UserCount = users.Count();
                viewModel.BlockedUserCount = users.Count(u => u.IsBlocked);
                viewModel.StaffCount = users.Count(u => u.Role == UserRole.Admin || u.Role == UserRole.Moderator);
            }

            return View(viewModel);
        }
    }
}
