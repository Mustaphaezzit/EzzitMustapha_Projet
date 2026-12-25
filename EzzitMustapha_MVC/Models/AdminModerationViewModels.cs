using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // File de modération (étape 10). Jamais de nom, d'e-mail ni de plaque : seulement ce qu'il faut pour décider.

    public class ModerationListViewModel
    {
        public bool ShowClosed { get; set; }          // false = « À examiner », true = « Traités »
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int OpenCount { get; set; }
        public int ClosedCount { get; set; }
        public List<ModerationListItem> Items { get; set; } = new();
    }

    public class ModerationListItem
    {
        public int Id { get; set; }
        public ReportTargetType TargetType { get; set; }   // Alert, Message (conversation), Post ou Comment (forum)
        public ReportReason Reason { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public AlertCategory? Category { get; set; }
        public string VehicleName { get; set; } = "";
        public string MessagePreview { get; set; } = "";
        public string? ForumTitle { get; set; }            // forum : titre de la publication concernée
        public string? ListingTitle { get; set; }          // marketplace : annonce signalée, ou annonce de la conversation signalée
        public bool IsForum
        {
            get { return TargetType == ReportTargetType.Post || TargetType == ReportTargetType.Comment; }
        }
    }

    public class ModerationReviewViewModel
    {
        // Le signalement
        public int Id { get; set; }
        public ReportReason Reason { get; set; }
        public string? Details { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }      // membre de l'équipe qui a décidé
        public string? DecisionComment { get; set; }
        public bool IsOpen
        {
            get { return Status == ReportStatus.Open; }
        }

        // Ce qui est signalé : l'alerte elle-même, ou les messages d'une conversation
        public ReportTargetType TargetType { get; set; }
        public bool IsMessageReport
        {
            get { return TargetType == ReportTargetType.Message; }
        }
        public string ReporterLabel { get; set; } = "";      // rôle de la personne qui signale (jamais son nom)
        public bool ReportedPartyIsScanner { get; set; }     // la personne signalée est l'expéditeur de l'alerte
        public bool CanBan
        {
            get { return ReportedPartyIsScanner && !SessionBanned; }
        }

        // L'alerte signalée
        public bool AlertFound { get; set; }
        public AlertCategory Category { get; set; }
        public AlertUrgency Urgency { get; set; }
        public AlertStatus AlertStatus { get; set; }
        public ModerationStatus AlertModeration { get; set; }
        public string OriginalMessage { get; set; } = "";
        public string AiProcessedMessage { get; set; } = "";   // version reformulée, vue par le propriétaire
        public string? AiModel { get; set; }                   // null = pas de reformulation par l'IA
        public DateTime AlertCreatedAt { get; set; }
        public string VehicleName { get; set; } = "";
        public List<ModerationMessageItem> Messages { get; set; } = new();

        // La session anonyme du scanner (jamais l'IP : seulement des compteurs)
        public int AlertCountFromSession { get; set; }
        public int AbuseReportCount { get; set; }
        public bool SessionBanned { get; set; }
        public DateTime? BannedUntil { get; set; }
        public List<ModerationSessionAlertItem> RecentAlertsFromSession { get; set; } = new();
    }

    public class ModerationMessageItem
    {
        public bool FromScanner { get; set; }
        public bool IsReported { get; set; }          // le message ciblé par le signalement
        public string Content { get; set; } = "";
        public DateTime SentAt { get; set; }
        public bool Hidden { get; set; }
        public int Id { get; set; }
    }

    // Signalement d'un contenu du forum (étape 11b). L'auteur n'est connu que par son pseudo (public dans la communauté).
    public class ModerationForumReviewViewModel
    {
        // Le signalement
        public int Id { get; set; }
        public ReportTargetType TargetType { get; set; }   // Post ou Comment
        public bool IsComment
        {
            get { return TargetType == ReportTargetType.Comment; }
        }
        public ReportReason Reason { get; set; }
        public string? Details { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }
        public string? DecisionComment { get; set; }
        public bool IsOpen
        {
            get { return Status == ReportStatus.Open; }
        }
        public int OtherOpenReports { get; set; }          // autres signalements en attente sur le même contenu

        // Le contenu
        public bool Found { get; set; }
        public int PostId { get; set; }
        public int? CommentId { get; set; }                // commentaire signalé (lien « Voir dans la communauté »)
        public PostCategory PostCategory { get; set; }
        public string PostTitle { get; set; } = "";
        public string PostContent { get; set; } = "";      // publication entière, ou extrait si c'est un commentaire qui est signalé
        public string? ParentComment { get; set; }         // commentaire auquel répond le commentaire signalé
        public string Content { get; set; } = "";          // le texte signalé (publication ou commentaire)
        public DateTime ContentCreatedAt { get; set; }
        public bool DeletedByAuthor { get; set; }
        public bool HiddenByModeration { get; set; }
        public bool PostStillVisible { get; set; }         // lien « Voir dans la communauté »

        // L'auteur : pseudo et historique, jamais son nom, son e-mail ni son téléphone
        public string AuthorPseudo { get; set; } = "";
        public int AuthorPostCount { get; set; }
        public int AuthorCommentCount { get; set; }
        public int AuthorConfirmedReports { get; set; }    // abus déjà confirmés sur ses contenus
    }

    // Marketplace (étape 11c-2) : une annonce signalée, ou une conversation acheteur ↔ vendeur signalée.
    // Les personnes ne sont connues que par leur pseudo (public dans la marketplace).
    public class ModerationListingReviewViewModel
    {
        // Le signalement
        public int Id { get; set; }
        public bool IsConversation { get; set; }           // false = l'annonce elle-même ; true = des messages
        public ReportReason Reason { get; set; }
        public string? Details { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewerName { get; set; }
        public string? DecisionComment { get; set; }
        public bool IsOpen
        {
            get { return Status == ReportStatus.Open; }
        }
        public int OtherOpenReports { get; set; }
        public string ReporterLabel { get; set; } = "";

        // L'annonce
        public bool Found { get; set; }
        public int ListingId { get; set; }
        public ListingCategory Category { get; set; }
        public ListingCondition? Condition { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal? Price { get; set; }
        public string City { get; set; } = "";
        public DateTime ListingCreatedAt { get; set; }
        public bool IsSold { get; set; }
        public bool DeletedBySeller { get; set; }
        public bool HiddenByModeration { get; set; }

        // Le vendeur : pseudo et compteurs seulement
        public string SellerPseudo { get; set; } = "";
        public int SellerActiveCount { get; set; }
        public int SellerConfirmedReports { get; set; }

        // La conversation (signalement d'une conversation)
        public List<ModerationListingMessageItem> Messages { get; set; } = new();
    }

    public class ModerationListingMessageItem
    {
        public string AuthorLabel { get; set; } = "";      // « Vendeur @x » / « Acheteur @y »
        public bool FromSeller { get; set; }
        public bool IsReported { get; set; }
        public string Content { get; set; } = "";
        public DateTime SentAt { get; set; }
        public bool Hidden { get; set; }
    }

    public class ModerationSessionAlertItem
    {
        public DateTime CreatedAt { get; set; }
        public AlertCategory Category { get; set; }
        public AlertStatus Status { get; set; }
        public string VehicleName { get; set; } = "";
        public bool IsThisAlert { get; set; }
    }
}
