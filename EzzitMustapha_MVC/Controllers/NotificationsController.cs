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

        // ==================== LISTE ====================

        [HttpGet]
        public IActionResult Index(bool unread = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            // Toujours : notifications de l'utilisateur connecté, non supprimées. unread = onglet « Non lues ».
            int allCount = _myDb.Notifications.Count(n => n.UserId == user.Id && !n.IsDeleted);
            int unreadCount = _myDb.Notifications.Count(n => n.UserId == user.Id && !n.IsDeleted && !n.IsRead);
            int totalCount = unread ? unreadCount : allCount;

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            var items = _myDb.Notifications
                .Where(n => n.UserId == user.Id && !n.IsDeleted && (!unread || !n.IsRead))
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
                    HasTarget = n.ReferenceType == NotificationReference.AdminReports
                                || (n.ReferenceId != null
                                    && (n.ReferenceType == NotificationReference.Alert
                                        || n.ReferenceType == NotificationReference.Vehicle
                                        || n.ReferenceType == NotificationReference.Conversation
                                        || n.ReferenceType == NotificationReference.Post
                                        || n.ReferenceType == NotificationReference.AdminVehicle)),
                    CreatedAt = n.CreatedAt
                })
                .ToList();

            return View(new NotificationListViewModel
            {
                UnreadOnly = unread,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                AllCount = allCount,
                UnreadCount = unreadCount,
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

            var notification = _myDb.Notifications.FirstOrDefault(n => n.Id == id && n.UserId == user.Id && !n.IsDeleted);
            if (notification is null) return NotFound();

            notification.MarkAsRead();
            _myDb.SaveChanges();

            // Notifications de l'équipe : l'accès à la page admin reste contrôlé par [Authorize] sur son contrôleur
            if (notification.ReferenceType == NotificationReference.AdminReports)
                return RedirectToAction("Index", "AdminModeration");

            int? targetId = notification.ReferenceId;
            if (targetId == null) return RedirectToAction(nameof(Index));

            if (notification.ReferenceType == NotificationReference.AdminVehicle)
                return RedirectToAction("Review", "AdminVehicles", new { id = targetId });

            if (notification.ReferenceType == NotificationReference.Alert)
                return RedirectToAction("Details", "Alerts", new { id = targetId });

            if (notification.ReferenceType == NotificationReference.Vehicle)
                return RedirectToAction("Details", "Vehicles", new { id = targetId });

            if (notification.ReferenceType == NotificationReference.Conversation)
                return RedirectToAction("Conversation", "Messages", new { id = targetId });

            if (notification.ReferenceType == NotificationReference.Post)
                return RedirectToAction("Details", "Community", new { id = targetId });

            return RedirectToAction(nameof(Index));
        }

        // ==================== ACTIONS ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkRead(int id, bool unread = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var notification = _myDb.Notifications.FirstOrDefault(n => n.Id == id && n.UserId == user.Id && !n.IsDeleted);
            if (notification is null) return NotFound();

            notification.MarkAsRead();
            _myDb.SaveChanges();

            return RedirectToAction(nameof(Index), new { unread, page });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkAllRead()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var unreadList = _myDb.Notifications.Where(n => n.UserId == user.Id && !n.IsDeleted && !n.IsRead).ToList();
            foreach (var n in unreadList) n.MarkAsRead();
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

            var notification = _myDb.Notifications.FirstOrDefault(n => n.Id == id && n.UserId == user.Id && !n.IsDeleted);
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
                count = _myDb.Notifications.Count(n => n.UserId == user.Id && !n.IsDeleted && !n.IsRead),
                messages = _conversations.UnreadCount(user.Id)
            });
        }
    }
}
