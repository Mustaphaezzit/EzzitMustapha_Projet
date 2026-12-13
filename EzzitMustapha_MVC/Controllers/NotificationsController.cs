using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Extensions;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Notifications du propriétaire. Toute requête filtre par UserId == utilisateur connecté (sinon 404).
    public class NotificationsController : OwnerBaseController
    {
        private const int PageSize = 20;

        private readonly ConversationService _conversations;

        public NotificationsController(MyDbContext myDb, ConversationService conversations) : base(myDb)
        {
            _conversations = conversations;
        }

        private IQueryable<Notification> MyNotifications(int userId) =>
            _myDb.Notifications.Where(n => n.UserId == userId && !n.IsDeleted);

        // ==================== LISTE ====================

        [HttpGet]
        public IActionResult Index(bool unread = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var all = MyNotifications(user.Id);
            var query = unread ? all.Where(n => !n.IsRead) : all;

            int totalCount = query.Count();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var items = query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(n => new NotificationItem
                {
                    Id = n.Id,
                    Type = n.Type,
                    Title = n.Title,
                    Body = n.Body,
                    IsRead = n.IsRead,
                    SentByEmail = n.Channel == NotificationChannel.Email,
                    HasTarget = n.ReferenceId != null && (n.ReferenceType == "Alert" || n.ReferenceType == "Vehicle" || n.ReferenceType == "Conversation"),
                    CreatedAt = n.CreatedAt
                })
                .ToList();

            return View(new NotificationListViewModel
            {
                UnreadOnly = unread,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                AllCount = all.Count(),
                UnreadCount = all.Count(n => !n.IsRead),
                Items = items
            });
        }

        // ==================== OUVRIR ====================

        // Marque comme lue puis redirige vers l'élément concerné (URL construite ici, jamais stockée)
        [HttpGet]
        public IActionResult Open(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var notification = MyNotifications(user.Id).FirstOrDefault(n => n.Id == id);
            if (notification is null) return NotFound();

            MarkAsRead(notification);
            _myDb.SaveChanges();

            return notification.ReferenceType switch
            {
                "Alert" when notification.ReferenceId.HasValue => RedirectToAction("Details", "Alerts", new { id = notification.ReferenceId }),
                "Vehicle" when notification.ReferenceId.HasValue => RedirectToAction("Details", "Vehicles", new { id = notification.ReferenceId }),
                "Conversation" when notification.ReferenceId.HasValue => RedirectToAction("Conversation", "Messages", new { id = notification.ReferenceId }),
                _ => RedirectToAction(nameof(Index))
            };
        }

        // ==================== ACTIONS ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkRead(int id, bool unread = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var notification = MyNotifications(user.Id).FirstOrDefault(n => n.Id == id);
            if (notification is null) return NotFound();

            MarkAsRead(notification);
            _myDb.SaveChanges();

            return RedirectToAction(nameof(Index), new { unread, page });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkAllRead()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var unreadList = MyNotifications(user.Id).Where(n => !n.IsRead).ToList();
            foreach (var n in unreadList) MarkAsRead(n);
            _myDb.SaveChanges();

            if (unreadList.Count > 0)
                this.ToastSuccess($"{unreadList.Count} notification(s) marquée(s) comme lue(s).");

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id, bool unread = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var notification = MyNotifications(user.Id).FirstOrDefault(n => n.Id == id);
            if (notification is null) return NotFound();

            notification.SoftDelete();
            _myDb.SaveChanges();

            this.ToastSuccess("Notification supprimée.");
            return RedirectToAction(nameof(Index), new { unread, page });
        }

        // ==================== COMPTEUR (cloche, interrogé toutes les 60 s) ====================

        [HttpGet]
        public IActionResult UnreadCount()
        {
            Response.Headers.CacheControl = "no-store";

            var user = GetCurrentUser();
            if (user is null) return Unauthorized();

            return Json(new
            {
                count = MyNotifications(user.Id).Count(n => !n.IsRead),
                messages = _conversations.UnreadCount(user.Id)
            });
        }

        private static void MarkAsRead(Notification n)
        {
            if (n.IsRead) return;
            n.IsRead = true;
            n.ReadAt = DateTime.UtcNow;
        }
    }
}
