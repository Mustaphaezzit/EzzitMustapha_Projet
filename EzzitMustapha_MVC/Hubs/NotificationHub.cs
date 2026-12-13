using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EzzitMustapha_MVC.Hubs
{
    // Canal temps réel de la cloche. Le navigateur ne fait qu'écouter : aucune méthode appelable par le client.
    // Les messages sont envoyés à Clients.User(id), où id = claim NameIdentifier (fournisseur par défaut de SignalR) :
    // un utilisateur ne reçoit donc que ses propres notifications.
    [Authorize]
    public class NotificationHub : Hub
    {
    }
}
