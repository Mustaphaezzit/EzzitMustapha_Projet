namespace EzzitMustapha_MVC.Models
{
    // Messagerie de l'espace connecté. Le propriétaire reste toujours « Conducteur » pour l'autre personne ;
    // le scanner n'est nommé que s'il a choisi d'envoyer avec son compte (nom seulement).

    // Libellés et petits calculs d'affichage de la messagerie
    public static class MessageDisplay
    {
        // Filtres du volet gauche (clé dans l'URL : ?filter=…)
        public static readonly string[] Filters = { "all", "unread", "open", "alerts", "listings" };

        public static string FilterLabel(string filter)
        {
            switch (filter)
            {
                case "unread": return "Non lues";
                case "open": return "Ouvertes";
                case "alerts": return "Alertes";
                case "listings": return "Annonces";
                default: return "Toutes";
            }
        }

        // Heure de la liste : aujourd'hui → 14:05 · hier → Hier · cette semaine → lun. · sinon → 03/12/2026
        public static string When(DateTime utc)
        {
            var local = utc.ToLocalTime();
            var today = DateTime.Now.Date;
            if (local.Date == today) return local.ToString("HH:mm");
            if (local.Date == today.AddDays(-1)) return "Hier";
            if (local.Date > today.AddDays(-7)) return local.ToString("ddd", new System.Globalization.CultureInfo("fr-FR"));
            return local.ToString("dd/MM/yyyy");
        }

        // Séparateur de jour dans le fil : « Aujourd'hui », « Hier » ou « mardi 22 décembre 2026 » (day : yyyy-MM-dd)
        public static string DayLabel(string day)
        {
            DateTime d;
            if (!DateTime.TryParse(day, out d)) return day;
            var today = DateTime.Now.Date;
            if (d.Date == today) return "Aujourd'hui";
            if (d.Date == today.AddDays(-1)) return "Hier";
            return d.ToString("dddd d MMMM yyyy", new System.Globalization.CultureInfo("fr-FR"));
        }
    }

    public class MessageInboxViewModel
    {
        public string Filter { get; set; } = "all";      // all | unread | open | alerts | listings
        public string? Search { get; set; }               // texte cherché (null = pas de recherche)
        public int? ActiveId { get; set; }                // conversation ouverte à droite (surlignée dans la liste)
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int AllCount { get; set; }
        public int UnreadCount { get; set; }
        public int OpenCount { get; set; }
        public int AlertCount { get; set; }
        public int ListingCount { get; set; }
        public List<ConversationListItem> Items { get; set; } = new List<ConversationListItem>();

        // Nombre affiché à côté d'un filtre
        public int CountFor(string filter)
        {
            switch (filter)
            {
                case "unread": return UnreadCount;
                case "open": return OpenCount;
                case "alerts": return AlertCount;
                case "listings": return ListingCount;
                default: return AllCount;
            }
        }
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

        // Liste des conversations affichée à gauche (messagerie en deux volets)
        public MessageInboxViewModel Inbox { get; set; } = new MessageInboxViewModel();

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
