namespace EzzitMustapha_MVC.Models
{
    // Formulaire de signalement réutilisable (Views/Shared/_ReportForm.cshtml) : alerte ou conversation.
    public class ReportFormViewModel
    {
        public string ActionUrl { get; set; } = "";       // URL du POST (construite avec Url.Action)
        public string IdPrefix { get; set; } = "report";  // ids HTML uniques si plusieurs formulaires sur la page
        public string ButtonLabel { get; set; } = "Signaler";
        public string ConfirmTitle { get; set; } = "Envoyer ce signalement ?";
        public string ConfirmText { get; set; } = "";
        public string? AnchorId { get; set; }             // id de l'élément (pour un lien #signaler)
    }
}
