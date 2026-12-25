using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Libellés et icônes des signalements (même principe que AlertDisplay : icône + texte, jamais la couleur seule).
    public static class ReportDisplay
    {
        public const int MaxDetailsLength = 500;

        // Signalement créé par l'IA (étape 10c) : pas de ReporterUserId, cible = une alerte
        public const string AutomaticDetails = "Signalé automatiquement : contenu jugé offensant à l'envoi.";

        public static bool IsAutomatic(int? reporterUserId, ReportTargetType targetType)
        {
            return reporterUserId == null && targetType == ReportTargetType.Alert;
        }

        // Motifs proposés dans les formulaires de signalement, dans l'ordre d'affichage
        public static readonly ReportReason[] Reasons =
        {
            ReportReason.Spam, ReportReason.Harassment, ReportReason.Inappropriate, ReportReason.Other
        };

        // Annonces de la marketplace : l'arnaque en premier
        public static readonly ReportReason[] ListingReasons =
        {
            ReportReason.Fraud, ReportReason.Spam, ReportReason.Inappropriate, ReportReason.Other
        };

        public static string Reason(ReportReason reason)
        {
            switch (reason)
            {
                case ReportReason.Spam: return "Fausse alerte ou spam";
                case ReportReason.Harassment: return "Harcèlement ou menace";
                case ReportReason.Inappropriate: return "Contenu inapproprié";
                case ReportReason.Fraud: return "Tentative d'arnaque";
                default: return "Autre";
            }
        }

        public static (string Label, string Icon, string Classes) Status(ReportStatus status)
        {
            switch (status)
            {
                case ReportStatus.Open: return ("À examiner", "clock", "bg-amber-50 text-amber-700 border-amber-200");
                case ReportStatus.Actioned: return ("Abus confirmé", "shield-check", "bg-[#fef3f2] text-[#d92d20] border-[#fecdca]");
                case ReportStatus.Dismissed: return ("Classé sans suite", "circle-slash", "bg-neutral-100 text-neutral-600 border-neutral-200");
                default: return ("Examiné", "check", "bg-neutral-100 text-neutral-600 border-neutral-200");
            }
        }
    }
}
