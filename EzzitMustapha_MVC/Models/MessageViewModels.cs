namespace EzzitMustapha_MVC.Models
{
    // Messagerie de l'espace connecté. Le propriétaire reste toujours « Conducteur » pour l'autre personne ;
    // le scanner n'est nommé que s'il a choisi d'envoyer avec son compte (nom seulement).

    public class MessageInboxViewModel
    {
        public string Filter { get; set; } = "all";      // all | unread | open
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int AllCount { get; set; }
        public int UnreadCount { get; set; }
        public int OpenCount { get; set; }
        public List<ConversationListItem> Items { get; set; } = new();
    }

    public class ConversationListItem
    {
        public int Id { get; set; }
        public bool IsListing { get; set; }            // marketplace : VehicleName = titre de l'annonce, AmOwner = je suis le vendeur
        public bool AmOwner { get; set; }
        public string CounterpartName { get; set; } = "";
        public bool CounterpartAnonymous { get; set; }
        public string VehicleName { get; set; } = "";
        public string CategoryLabel { get; set; } = "";
        public string CategoryIcon { get; set; } = "";
        public string Preview { get; set; } = "";
        public bool PreviewMine { get; set; }
        public DateTime LastActivity { get; set; }
        public int Unread { get; set; }
        public bool IsOpen { get; set; }
    }

    public class ConversationPageViewModel
    {
        public int Id { get; set; }
        public int AlertId { get; set; }
        public bool AmOwner { get; set; }
        public string CounterpartName { get; set; } = "";
        public bool CounterpartAnonymous { get; set; }
        public string VehicleName { get; set; } = "";
        public string VehicleColor { get; set; } = "";
        public string CategoryLabel { get; set; } = "";
        public string CategoryIcon { get; set; } = "";
        public string AlertMessage { get; set; } = "";
        public DateTime AlertCreatedAt { get; set; }
        public bool IsOpen { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public bool JustSent { get; set; }
        public List<ChatMessageItem> Messages { get; set; } = new();

        // Marketplace (étape 11c-2) ; AmOwner = je suis le vendeur
        public bool IsListing { get; set; }
        public int ListingId { get; set; }
        public string ListingTitle { get; set; } = "";
        public string ListingPrice { get; set; } = "";
        public string ListingCity { get; set; } = "";
        public string? ListingState { get; set; }      // « Vendue », « Expirée », « Retirée… » ; null = en ligne
        public bool ListingVisible { get; set; }
    }
}
