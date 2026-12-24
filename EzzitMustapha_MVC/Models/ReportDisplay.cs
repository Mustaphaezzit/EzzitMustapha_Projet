using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Libellés et icônes des signalements (même principe que AlertDisplay : icône + texte, jamais la couleur seule).
    public static class ReportDisplay
    {
        public const int MaxDetailsLength = 500;

        // Signalement créé par l'IA (étape 10c) : pas de ReporterUserId, cible = une alerte
        public const string AutomaticDetails = "Signalé automatiquement : contenu jugé offensant à l'envoi.";

        public static bool IsAutomatic(int? reporterUserId, ReportTargetType targetType) =>
            reporterUserId == null && targetType == ReportTargetType.Alert;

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

        public static string Reason(ReportReason reason) => reason switch
        {
            ReportReason.Spam => "Fausse alerte ou spam",
            ReportReason.Harassment => "Harcèlement ou menace",
            ReportReason.Inappropriate => "Contenu inapproprié",
            ReportReason.Fraud => "Tentative d'arnaque",
            _ => "Autre"
        };

        public static (string Label, string Icon, string Classes) Status(ReportStatus status) => status switch
        {
            ReportStatus.Open => ("À examiner", "clock", "bg-amber-50 text-amber-700 border-amber-200"),
            ReportStatus.Actioned => ("Abus confirmé", "shield-check", "bg-[#fef3f2] text-[#d92d20] border-[#fecdca]"),
            ReportStatus.Dismissed => ("Classé sans suite", "circle-slash", "bg-neutral-100 text-neutral-600 border-neutral-200"),
            _ => ("Examiné", "check", "bg-neutral-100 text-neutral-600 border-neutral-200")
        };
    }
}
