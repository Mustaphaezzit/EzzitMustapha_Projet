using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace EzzitMustapha_MVC.Services
{
    // Pousse en temps réel (SignalR) le nouveau compteur de la cloche à un utilisateur.
    // À appeler APRÈS le SaveChanges. Une panne ici n'empêche rien : la cloche se resynchronise toute seule.
    public class NotificationPushService
    {
        private readonly MyDbContext _myDb;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly IHubContext<ChatHub> _chatHub;

        public NotificationPushService(MyDbContext myDb, IHubContext<NotificationHub> hub, IHubContext<ChatHub> chatHub)
        {
            _myDb = myDb;
            _hub = hub;
            _chatHub = chatHub;
        }

        public void PushNew(int userId, string title)
        {
            try
            {
                int unread = _myDb.Notifications.Count(n => n.UserId == userId && !n.IsDeleted && !n.IsRead);

                // Seul appel asynchrone du projet : l'API SignalR n'existe qu'en version async.
                // Attente synchrone, comme SignOutAsync dans OwnerBaseController.
                _hub.Clients.User(userId.ToString())
                    .SendAsync("notification", new { count = unread, title })
                    .GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Temps réel indisponible : la page se mettra à jour au prochain rafraîchissement (secours toutes les 60 s)
            }
        }

        // Cloche : nouveau compteur seulement (des notifications viennent d'être lues ailleurs) ; pas de toast
        public void PushCount(int userId)
        {
            try
            {
                int unread = _myDb.Notifications.Count(n => n.UserId == userId && !n.IsDeleted && !n.IsRead);
                _hub.Clients.User(userId.ToString())
                    .SendAsync("notification", new { count = unread })
                    .GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Temps réel indisponible : la page se mettra à jour au prochain rafraîchissement (secours toutes les 60 s)
            }
        }

        // Page publique du scanner : signal vide « il y a du nouveau » (nouveau message ou conversation fermée)
        public void PingConversation(int conversationId)
        {
            try
            {
                _chatHub.Clients.Group(ChatHub.GroupName(conversationId))
                    .SendAsync("chat")
                    .GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Temps réel indisponible : la page se mettra à jour au prochain rafraîchissement (secours toutes les 60 s)
            }
        }

        // Icône Messages : nouveau nombre de messages non lus.
        // fresh = true : un message vient d'arriver (la conversation ouverte va le chercher) ; false : simple mise à jour après lecture.
        public void PushMessages(int userId, int unreadMessages, bool fresh = true)
        {
            try
            {
                _hub.Clients.User(userId.ToString())
                    .SendAsync("messages", new { count = unreadMessages, fresh })
                    .GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Temps réel indisponible : la page se mettra à jour au prochain rafraîchissement (secours toutes les 60 s)
            }
        }
    }
}
