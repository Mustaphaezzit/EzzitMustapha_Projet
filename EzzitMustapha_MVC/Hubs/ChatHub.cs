using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.SignalR;

namespace EzzitMustapha_MVC.Hubs
{
    // Canal temps réel de la page publique du scanner (/c/{token}), qui n'a pas de compte.
    // Le navigateur appelle Join(token) ; si le lien est valide, il rejoint le groupe de SA conversation.
    // Le serveur n'envoie ensuite qu'un signal vide « chat » : la page va alors chercher les nouveaux messages
    // par l'adresse habituelle (/c/{token}/messages), qui applique toutes les règles. Aucun contenu ne passe ici.
    public class ChatHub : Hub
    {
        private readonly MyDbContext _myDb;

        public ChatHub(MyDbContext myDb)
        {
            _myDb = myDb;
        }

        public static string GroupName(int conversationId)
        {
            return "conversation-" + conversationId;
        }

        // Méthode synchrone ; seul l'ajout au groupe n'existe qu'en async (attente synchrone, comme NotificationPushService)
        public bool Join(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > ConversationToken.MaxLength) return false;

            var hash = ConversationToken.Hash(token);
            var now = DateTime.UtcNow;
            int conversationId = _myDb.Conversations
                .Where(c => c.AccessTokenHash == hash
                            && c.Type == ConversationType.AlertAnonymous
                            && !c.IsDeleted && !c.IsClosed && c.ExpiresAt > now)
                .Select(c => c.Id)
                .FirstOrDefault();
            if (conversationId == 0) return false;   // lien inconnu ou expiré : même réponse, rien n'est révélé

            Groups.AddToGroupAsync(Context.ConnectionId, GroupName(conversationId)).GetAwaiter().GetResult();
            return true;
        }
    }
}
