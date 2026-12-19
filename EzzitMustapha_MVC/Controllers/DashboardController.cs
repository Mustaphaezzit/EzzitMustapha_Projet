using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    public class DashboardController : OwnerBaseController
    {
        public DashboardController(MyDbContext myDb) : base(myDb)
        {
        }

        [HttpGet]
        public IActionResult Index()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var userVehicles = _myDb.Vehicles
                .Where(v => v.OwnerId == user.Id && !v.IsDeleted)
                .OrderByDescending(v => v.VerifiedAt ?? v.CreatedAt)
                .Select(v => new { v.Id, v.VerificationStatus })
                .ToList();

            var fullName = (user.FullName ?? User.Identity?.Name ?? "").Trim();
            var firstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? fullName;

            var firstVerifiedId = userVehicles
                .Where(v => v.VerificationStatus == VerificationStatus.Verified)
                .Select(v => (int?)v.Id)
                .FirstOrDefault();

            var viewModel = new DashboardViewModel
            {
                FullName = fullName,
                FirstName = firstName,
                Email = user.Email,
                VehicleCount = userVehicles.Count,
                PendingCount = userVehicles.Count(v => v.VerificationStatus == VerificationStatus.Pending),
                VerifiedCount = userVehicles.Count(v => v.VerificationStatus == VerificationStatus.Verified),
                RejectedCount = userVehicles.Count(v => v.VerificationStatus == VerificationStatus.Rejected),
                VerifiedVehicleId = firstVerifiedId
            };

            var visibleAlerts = _myDb.VehicleAlerts.Where(a => a.Vehicle.OwnerId == user.Id
                                                               && !a.Vehicle.IsDeleted && !a.IsDeleted
                                                               && (a.ModerationStatus == ModerationStatus.Visible || a.ModerationStatus == ModerationStatus.Flagged));
            viewModel.NewAlertCount = visibleAlerts.Count(a => a.Status == AlertStatus.New);
            viewModel.UnprocessedAlertCount = visibleAlerts.Count(a => a.Status == AlertStatus.New
                                                                       || a.Status == AlertStatus.Seen
                                                                       || a.Status == AlertStatus.Acknowledged);

            return View(viewModel);
        }
    }
}