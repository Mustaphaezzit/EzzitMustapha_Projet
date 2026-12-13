using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;

namespace EzzitMustapha_MVC.Services
{
    // Logique commune des conversations liées à une alerte (étape 09) :
    //  - AlertAnonymous : le scanner sans compte (ou qui reste anonyme) écrit par /c/{jeton}, 48 h ;
    //  - Private : le scanner connecté a choisi d'envoyer avec son compte ; il est participant, sans limite de durée.
    // Le propriétaire reste toujours « Conducteur » pour l'autre personne. Le scanner inscrit n'est montré que par son nom.
    public class ConversationService
    {
        public const int MaxLength = AlertMessageSanitizer.MaxLength;
        private const int MaxAnonymousMessagesPerWindow = 5;
        private const int MaxUserMessagesPerWindow = 10;
        private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(10);

        private readonly MyDbContext _myDb;
        private readonly NotificationPushService _push;
        private readonly ILogger<ConversationService> _logger;

        public ConversationService(MyDbContext myDb, NotificationPushService push, ILogger<ConversationService> logger)
        {
            _myDb = myDb;
            _push = push;
            _logger = logger;
        }

        // ==================== LECTURE ====================

        // Conversations d'un utilisateur inscrit (propriétaire ou scanner identifié), alerte encore visible
        public IQueryable<Conversation> ForParticipant(int userId) =>
            _myDb.Conversations.Where(c => !c.IsDeleted
                && c.Participants.Any(p => p.UserId == userId)
                && c.Alert != null
                && !c.Alert.IsDeleted
                && c.Alert.ModerationStatus == ModerationStatus.Visible
                && !c.Alert.Vehicle.IsDeleted);

        public static bool IsOpen(Conversation c, AlertStatus alertStatus) =>
            !c.IsClosed
            && (c.ExpiresAt == null || c.ExpiresAt > DateTime.UtcNow)
            && alertStatus != AlertStatus.Spam
            && alertStatus != AlertStatus.Blocked;

        public AlertStatus AlertStatusOf(Conversation c) =>
            _myDb.VehicleAlerts.Where(a => a.Id == c.AlertId).Select(a => a.Status).FirstOrDefault();

        // viewerUserId : utilisateur qui lit (Mine = ses messages) ; null = scanner anonyme (Mine = messages de la session)
        public List<ChatMessageItem> LoadMessages(int conversationId, int? viewerUserId, int afterId = 0)
        {
            return _myDb.Messages
                .Where(m => m.ConversationId == conversationId && !m.IsDeleted
                            && m.ModerationStatus == ModerationStatus.Visible && m.Id > afterId)
                .OrderBy(m => m.Id)
                .Take(200)
                .Select(m => new
                {
                    m.Id,
                    Mine = viewerUserId != null ? m.SenderUserId == viewerUserId : m.SenderUserId == null,
                    m.Content,
                    m.SentAt
                })
                .AsEnumerable()
                .Select(m => new ChatMessageItem
                {
                    Id = m.Id,
                    Mine = m.Mine,
                    Content = m.Content,
                    Time = m.SentAt.ToLocalTime().ToString("dd/MM HH:mm")
                })
                .ToList();
        }

        // Nom du scanner inscrit (conversation Private), sinon null => « Personne anonyme »
        public string? ScannerUserName(Conversation c, int ownerId) =>
            c.Type != ConversationType.Private
                ? null
                : _myDb.ConversationParticipants
                    .Where(p => p.ConversationId == c.Id && p.UserId != ownerId)
                    .Select(p => p.User.FullName)
                    .FirstOrDefault();

        // Marque comme lus les messages affichés + les notifications « Nouveau message » de cette conversation
        public void MarkRead(int conversationId, int userId, List<ChatMessageItem> messages)
        {
            bool changed = false;

            if (messages.Count > 0)
            {
                int maxId = messages.Max(m => m.Id);
                var participant = _myDb.ConversationParticipants.FirstOrDefault(p => p.ConversationId == conversationId && p.UserId == userId);
                if (participant is not null && (participant.LastReadMessageId ?? 0) < maxId)
                {
                    participant.LastReadMessageId = maxId;
                    changed = true;
                }
            }

            var notifications = _myDb.Notifications
                .Where(n => n.UserId == userId && !n.IsRead && !n.IsDeleted
                            && n.ReferenceType == "Conversation" && n.ReferenceId == conversationId)
                .ToList();
            foreach (var n in notifications)
            {
                n.IsRead = true;
                n.ReadAt = DateTime.UtcNow;
                changed = true;
            }

            if (changed) _myDb.SaveChanges();
        }

        // Messages reçus non lus, toutes conversations confondues (icône Messages)
        public int UnreadCount(int userId) =>
            _myDb.ConversationParticipants
                .Where(p => p.UserId == userId
                            && !p.Conversation.IsDeleted
                            && p.Conversation.Alert != null
                            && !p.Conversation.Alert.IsDeleted
                            && p.Conversation.Alert.ModerationStatus == ModerationStatus.Visible
                            && p.Conversation.Alert.Status != AlertStatus.Spam
                            && !p.Conversation.Alert.Vehicle.IsDeleted)
                .Sum(p => p.Conversation.Messages.Count(m => !m.IsDeleted
                                                             && m.ModerationStatus == ModerationStatus.Visible
                                                             && (m.SenderUserId == null || m.SenderUserId != userId)
                                                             && m.Id > (p.LastReadMessageId ?? 0)));

        // ==================== ÉCRITURE ====================

        // Envoie un message. senderUserId (inscrit) OU senderScannerSessionId (anonyme). Renvoie un message d'erreur, ou null si envoyé.
        public string? Send(Conversation c, int? senderUserId, int? senderScannerSessionId, string? text, out bool masked)
        {
            masked = false;

            if (text is not null && text.Length > MaxLength)
                return "Le message ne doit pas dépasser 300 caractères.";

            // Même nettoyage dans les deux sens : pas de coordonnées ni de liens
            var content = AlertMessageSanitizer.Clean(text, out masked);
            if (string.IsNullOrWhiteSpace(content))
                return "Écrivez un message.";

            var since = DateTime.UtcNow - RateWindow;
            int recent = senderUserId is int uid
                ? _myDb.Messages.Count(m => m.ConversationId == c.Id && m.SenderUserId == uid && m.SentAt > since)
                : _myDb.Messages.Count(m => m.ConversationId == c.Id && m.SenderUserId == null && m.SentAt > since);
            int max = senderUserId is null ? MaxAnonymousMessagesPerWindow : MaxUserMessagesPerWindow;
            if (recent >= max)
                return "Vous avez envoyé plusieurs messages d'affilée. Attendez quelques minutes avant d'écrire à nouveau.";

            var message = new Message
            {
                ConversationId = c.Id,
                SenderUserId = senderUserId,
                SenderScannerSessionId = senderUserId is null ? senderScannerSessionId : null,
                Content = content
            };
            _myDb.Messages.Add(message);
            c.LastMessageAt = DateTime.UtcNow;
            c.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            _logger.LogInformation("Message {MessageId} dans la conversation {ConversationId}", message.Id, c.Id);

            NotifyRecipients(c, senderUserId);
            return null;
        }

        public void Close(Conversation c)
        {
            if (c.IsClosed) return;
            c.IsClosed = true;
            c.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();
        }

        // Notification « Nouveau message » (une seule non lue par conversation) + push temps réel de la cloche et de l'icône Messages
        private void NotifyRecipients(Conversation c, int? senderUserId)
        {
            try
            {
                var info = _myDb.VehicleAlerts
                    .Where(a => a.Id == c.AlertId)
                    .Select(a => new { a.Category, a.Vehicle.Brand, a.Vehicle.Model, OwnerId = a.Vehicle.OwnerId })
                    .First();

                var recipients = _myDb.ConversationParticipants
                    .Where(p => p.ConversationId == c.Id && (senderUserId == null || p.UserId != senderUserId))
                    .Select(p => p.UserId)
                    .ToList();

                var category = AlertDisplay.Category(info.Category).Label;

                foreach (var userId in recipients)
                {
                    bool alreadyUnread = _myDb.Notifications.Any(n => n.UserId == userId
                        && n.Type == NotificationType.NewMessage
                        && n.ReferenceType == "Conversation" && n.ReferenceId == c.Id
                        && !n.IsRead && !n.IsDeleted);

                    if (!alreadyUnread)
                    {
                        bool isOwner = userId == info.OwnerId;
                        _myDb.Notifications.Add(new Notification
                        {
                            UserId = userId,
                            Type = NotificationType.NewMessage,
                            Channel = NotificationChannel.InApp,
                            Title = "Nouveau message",
                            Body = isOwner
                                ? $"La personne qui vous a alerté (« {category} », {info.Brand} {info.Model}) vous a écrit."
                                : $"Le conducteur de la {info.Brand} {info.Model} vous a répondu.",
                            ReferenceType = "Conversation",
                            ReferenceId = c.Id
                        });
                        _myDb.SaveChanges();
                        _push.PushNew(userId, "Nouveau message");
                    }

                    _push.PushMessages(userId, UnreadCount(userId));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Notification de message incomplète pour la conversation {ConversationId} ({Error})", c.Id, ex.GetType().Name);
            }
        }
    }
}
