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
    // Étape 11c-2 : conversations de la marketplace (Listing) entre un acheteur et le vendeur, chacun montré par son pseudo.
    public class ConversationService
    {
        public const int MaxLength = AlertMessageSanitizer.MaxLength;
        private const int MaxAnonymousMessagesPerWindow = 5;
        private const int MaxUserMessagesPerWindow = 10;
        private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(10);

        private readonly MyDbContext _myDb;
        private readonly NotificationPushService _push;
        private readonly StaffNotificationService _staff;

        public ConversationService(MyDbContext myDb, NotificationPushService push, StaffNotificationService staff)
        {
            _myDb = myDb;
            _push = push;
            _staff = staff;
        }

        // ==================== LECTURE ====================

        // Conversation d'un utilisateur inscrit, sinon null : il y participe, et l'alerte est encore visible
        // ou l'annonce n'est pas supprimée (marketplace). Même condition dans MessagesController.CountInbox.
        public Conversation? FindForParticipant(int id, int userId)
        {
            return _myDb.Conversations.FirstOrDefault(c => c.Id == id
                       && !c.IsDeleted
                       && c.Participants.Any(p => p.UserId == userId)
                       && ((c.Alert != null
                            && !c.Alert.IsDeleted
                            && (c.Alert.ModerationStatus == ModerationStatus.Visible || c.Alert.ModerationStatus == ModerationStatus.Flagged)
                            && !c.Alert.Vehicle.IsDeleted)
                           || (c.Listing != null && !c.Listing.IsDeleted)));
        }

        // Peut-on encore écrire ? Alerte : règles de l'étape 09. Annonce : conversation non fermée et annonce non retirée.
        public bool IsOpenNow(Conversation c)
        {
            if (c.ListingId != null)
            {
                return !c.IsClosed && _myDb.Listings.Any(l => l.Id == c.ListingId && !l.IsDeleted
                                                              && l.ModerationStatus != ModerationStatus.Hidden
                                                              && l.ModerationStatus != ModerationStatus.Removed);
            }
            return IsOpen(c, AlertStatusOf(c));
        }

        // Conversation d'un acheteur pour une annonce (une seule par acheteur et par annonce)
        public Conversation? FindListingConversation(int listingId, int buyerId)
        {
            return _myDb.Conversations.FirstOrDefault(c => c.Type == ConversationType.Listing && c.ListingId == listingId
                                                           && !c.IsDeleted && c.Participants.Any(p => p.UserId == buyerId));
        }

        // Ouvre (ou retrouve) la conversation acheteur ↔ vendeur. Pas d'expiration ; chacun peut la fermer.
        public Conversation StartListing(int listingId, int sellerId, int buyerId)
        {
            var existing = FindListingConversation(listingId, buyerId);
            if (existing != null) return existing;

            var conversation = new Conversation { Type = ConversationType.Listing, ListingId = listingId };
            conversation.Participants.Add(new ConversationParticipant { UserId = sellerId });
            conversation.Participants.Add(new ConversationParticipant { UserId = buyerId });
            _myDb.Conversations.Add(conversation);
            _myDb.SaveChanges();

            return conversation;
        }

        public static bool IsOpen(Conversation c, AlertStatus alertStatus)
        {
            return !c.IsClosed
                   && (c.ExpiresAt == null || c.ExpiresAt > DateTime.UtcNow)
                   && alertStatus != AlertStatus.Spam
                   && alertStatus != AlertStatus.Blocked;
        }

        public AlertStatus AlertStatusOf(Conversation c)
        {
            return _myDb.VehicleAlerts.Where(a => a.Id == c.AlertId).Select(a => a.Status).FirstOrDefault();
        }

        // viewerUserId : utilisateur qui lit (Mine = ses messages) ; null = scanner anonyme (Mine = messages de la session)
        public List<ChatMessageItem> LoadMessages(int conversationId, int? viewerUserId, int afterId = 0)
        {
            return _myDb.Messages
                .Where(m => m.ConversationId == conversationId && !m.IsDeleted
                            && m.ModerationStatus == ModerationStatus.Visible && m.Id > afterId)
                .OrderBy(m => m.Id)
                .Take(200)
                .Select(m => new ChatMessageItem
                {
                    Id = m.Id,
                    // Scanner anonyme (viewerUserId null) : ses messages sont ceux sans SenderUserId
                    Mine = m.SenderUserId == viewerUserId,
                    Content = m.Content,
                    Time = m.SentAt.ToLocalTime().ToString("dd/MM HH:mm"),
                    Day = m.SentAt.ToLocalTime().ToString("yyyy-MM-dd"),
                    Clock = m.SentAt.ToLocalTime().ToString("HH:mm")
                })
                .ToList();
        }

        // Nom du scanner inscrit (conversation Private), sinon null → « Personne anonyme »
        public string? ScannerUserName(Conversation c, int ownerId)
        {
            if (c.Type != ConversationType.Private) return null;
            return _myDb.ConversationParticipants
                .Where(p => p.ConversationId == c.Id && p.UserId != ownerId)
                .Select(p => p.User.FullName)
                .FirstOrDefault();
        }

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

            if (NotificationHelper.MarkReadFor(_myDb, userId, NotificationReference.Conversation, conversationId))
            {
                changed = true;
            }

            if (changed)
            {
                _myDb.SaveChanges();
                // Les icônes Messages et Notifications de cette personne se mettent à jour (sans toast)
                _push.PushMessages(userId, UnreadCount(userId), fresh: false);
                _push.PushCount(userId);
            }
        }

        // Message non lu (dans les 3 méthodes ci-dessous) : visible, reçu par userId (envoyé par quelqu'un d'autre)
        // et plus récent que son dernier message lu

        // Messages reçus non lus, toutes conversations confondues (icône Messages)
        public int UnreadCount(int userId)
        {
            return _myDb.Messages.Count(m => !m.IsDeleted
                        && m.ModerationStatus == ModerationStatus.Visible
                        && m.SenderUserId != userId
                        && m.Conversation.Participants.Any(p => p.UserId == userId && m.Id > (p.LastReadMessageId ?? 0))
                && !m.Conversation.IsDeleted
                && ((m.Conversation.Alert != null
                     && !m.Conversation.Alert.IsDeleted
                     && (m.Conversation.Alert.ModerationStatus == ModerationStatus.Visible || m.Conversation.Alert.ModerationStatus == ModerationStatus.Flagged)
                     && m.Conversation.Alert.Status != AlertStatus.Spam
                     && !m.Conversation.Alert.Vehicle.IsDeleted)
                    || (m.Conversation.Listing != null && !m.Conversation.Listing.IsDeleted)));
        }

        // Nombre de messages non lus par conversation (clé = id de la conversation)
        public Dictionary<int, int> UnreadByConversation(int userId, List<int> conversationIds)
        {
            return _myDb.Messages
                .Where(m => !m.IsDeleted
                        && m.ModerationStatus == ModerationStatus.Visible
                        && m.SenderUserId != userId
                        && m.Conversation.Participants.Any(p => p.UserId == userId && m.Id > (p.LastReadMessageId ?? 0))
                        && conversationIds.Contains(m.ConversationId))
                .GroupBy(m => m.ConversationId)
                .Select(g => new { ConversationId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ConversationId, x => x.Count);
        }

        // Nombre de messages non lus par alerte (clé = id de l'alerte)
        public Dictionary<int, int> UnreadByAlert(int userId, List<int> alertIds)
        {
            return _myDb.Messages
                .Where(m => !m.IsDeleted
                        && m.ModerationStatus == ModerationStatus.Visible
                        && m.SenderUserId != userId
                        && m.Conversation.Participants.Any(p => p.UserId == userId && m.Id > (p.LastReadMessageId ?? 0))
                            && !m.Conversation.IsDeleted
                            && m.Conversation.AlertId != null
                            && alertIds.Contains(m.Conversation.AlertId.Value))
                .GroupBy(m => m.Conversation.AlertId ?? 0)   // jamais 0 : les AlertId null sont exclus juste au-dessus
                .Select(g => new { AlertId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.AlertId, x => x.Count);
        }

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
            // senderUserId null = scanner anonyme : on compte alors les messages sans SenderUserId
            int recent = _myDb.Messages.Count(m => m.ConversationId == c.Id && m.SenderUserId == senderUserId && m.SentAt > since);
            int max = senderUserId == null ? MaxAnonymousMessagesPerWindow : MaxUserMessagesPerWindow;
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


            NotifyRecipients(c, senderUserId);
            if (senderUserId != null && c.Type == ConversationType.AlertAnonymous)
                _push.PingConversation(c.Id);   // le propriétaire a écrit : la page du scanner se met à jour
            return null;
        }

        // Signalement d'une conversation par l'un des participants (étape 10b).
        // reporterUserId : utilisateur inscrit qui signale ; null = scanner anonyme (/c/).
        // Cible : le dernier message visible de l'AUTRE personne. La conversation est fermée tout de suite pour protéger
        // la personne qui signale ; l'équipe décide ensuite dans la file de modération.
        // Renvoie un message d'erreur, ou null si le signalement est enregistré.
        public string? Report(Conversation c, int? reporterUserId, ReportReason? reason, string? details)
        {
            if (reason == null || !ReportDisplay.Reasons.Contains(reason.Value))
                return "Choisissez le motif du signalement.";

            details = (details ?? "").Trim();
            if (details.Length > ReportDisplay.MaxDetailsLength)
                return $"Les précisions ne doivent pas dépasser {ReportDisplay.MaxDetailsLength} caractères.";

            // Dernier message de l'autre personne (scanner anonyme : reporterUserId null → messages avec un SenderUserId)
            int? lastOtherMessageId = _myDb.Messages
                .Where(m => m.ConversationId == c.Id
                            && !m.IsDeleted
                            && m.ModerationStatus == ModerationStatus.Visible
                            && m.SenderUserId != reporterUserId)
                .OrderByDescending(m => m.Id)
                .Select(m => (int?)m.Id)
                .FirstOrDefault();

            if (lastOtherMessageId == null)
                return "L'autre personne n'a encore envoyé aucun message : il n'y a rien à signaler.";

            // Une seule fois par personne et par conversation
            var messageIds = _myDb.Messages.Where(m => m.ConversationId == c.Id).Select(m => m.Id);
            bool alreadyReported = _myDb.Reports.Any(r => r.TargetType == ReportTargetType.Message
                                                          && r.ReporterUserId == reporterUserId
                                                          && messageIds.Contains(r.TargetId));
            if (alreadyReported)
                return "Vous avez déjà signalé cette conversation : notre équipe l'examine.";

            _myDb.Reports.Add(new Report
            {
                ReporterUserId = reporterUserId,
                TargetType = ReportTargetType.Message,
                TargetId = lastOtherMessageId.Value,
                Reason = reason.Value,
                Details = details.Length > 0 ? details : null,
                Status = ReportStatus.Open
            });

            c.IsClosed = true;
            c.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();
            _staff.NewReport("conversation");

            return null;
        }

        public void Close(Conversation c)
        {
            if (c.IsClosed) return;
            c.IsClosed = true;
            c.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();
            _push.PingConversation(c.Id);   // la page du scanner affiche aussitôt « conversation terminée »
        }

        // Notification « Nouveau message » (une seule non lue par conversation) + push temps réel de la cloche et de l'icône Messages
        private void NotifyRecipients(Conversation c, int? senderUserId)
        {
            try
            {
                var recipients = _myDb.ConversationParticipants
                    .Where(p => p.ConversationId == c.Id && (senderUserId == null || p.UserId != senderUserId))
                    .Select(p => p.UserId)
                    .ToList();

                // Texte de la notification selon le type de conversation (jamais de nom réel, de plaque ni de coordonnées).
                // mainUserId = vendeur (annonce) ou propriétaire du véhicule (alerte) : il reçoit textForMain, l'autre textForOther.
                int mainUserId;
                string textForMain;
                string textForOther;
                if (c.ListingId != null)
                {
                    var listing = _myDb.Listings.Where(l => l.Id == c.ListingId).Select(l => new { l.Title, l.SellerId }).First();
                    string title = listing.Title;
                    if (title.Length > 60) title = title.Substring(0, 60) + "…";
                    string? pseudo = _myDb.Users.Where(u => u.Id == senderUserId).Select(u => u.Pseudo).FirstOrDefault();
                    if (pseudo == null) pseudo = "Membre";
                    mainUserId = listing.SellerId;
                    textForMain = "@" + pseudo + " vous a écrit à propos de votre annonce « " + title + " ».";
                    textForOther = "Le vendeur @" + pseudo + " vous a répondu à propos de « " + title + " ».";
                }
                else
                {
                    var info = _myDb.VehicleAlerts
                        .Where(a => a.Id == c.AlertId)
                        .Select(a => new { a.Category, a.Vehicle.Brand, a.Vehicle.Model, OwnerId = a.Vehicle.OwnerId })
                        .First();
                    string category = AlertDisplay.Category(info.Category).Label;
                    mainUserId = info.OwnerId;
                    textForMain = "La personne qui vous a alerté (« " + category + " », " + info.Brand + " " + info.Model + ") vous a écrit.";
                    textForOther = "Le conducteur de la " + info.Brand + " " + info.Model + " vous a répondu.";
                }

                foreach (var userId in recipients)
                {
                    bool alreadyUnread = _myDb.Notifications.Any(n => n.UserId == userId
                        && n.Type == NotificationType.NewMessage
                        && n.ReferenceType == NotificationReference.Conversation && n.ReferenceId == c.Id
                        && !n.IsRead && !n.IsDeleted);

                    if (!alreadyUnread)
                    {
                        _myDb.Notifications.Add(new Notification
                        {
                            UserId = userId,
                            Type = NotificationType.NewMessage,
                            Channel = NotificationChannel.InApp,
                            Title = "Nouveau message",
                            Body = userId == mainUserId ? textForMain : textForOther,
                            ReferenceType = NotificationReference.Conversation,
                            ReferenceId = c.Id
                        });
                        _myDb.SaveChanges();
                        _push.PushNew(userId, "Nouveau message");
                    }

                    _push.PushMessages(userId, UnreadCount(userId));
                }
            }
            catch (Exception)
            {
                // La notification est un plus : le message est déjà enregistré, on ne l'annule pas
            }
        }
    }
}
