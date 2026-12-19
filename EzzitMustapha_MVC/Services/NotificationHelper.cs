using EzzitMustapha_MVC.Data;

namespace EzzitMustapha_MVC.Services
{
    public static class NotificationHelper
    {
        // Marque comme lues les notifications non lues d'un utilisateur qui mènent à un élément
        // (ex. NotificationReference.Alert + id de l'alerte). Ne fait pas SaveChanges : c'est à l'appelant.
        // Renvoie true si au moins une notification a changé.
        public static bool MarkReadFor(MyDbContext myDb, int userId, string referenceType, int referenceId)
        {
            var unread = myDb.Notifications
                .Where(n => n.UserId == userId
                            && !n.IsRead
                            && !n.IsDeleted
                            && n.ReferenceType == referenceType
                            && n.ReferenceId == referenceId)
                .ToList();

            foreach (var notification in unread)
            {
                notification.MarkAsRead();
            }

            return unread.Count > 0;
        }
    }
}
