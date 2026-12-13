using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Libellés, icônes Lucide et couleurs des alertes (interface en français).
    // Un statut s'affiche toujours avec une icône ET un texte, jamais par la couleur seule.
    public static class AlertDisplay
    {
        public static (string Label, string Icon) Category(AlertCategory category) => category switch
        {
            AlertCategory.BadParking => ("Stationnement gênant", "circle-parking"),
            AlertCategory.LightsOn => ("Phares allumés", "lightbulb"),
            AlertCategory.WindowOpen => ("Vitre ouverte", "app-window"),
            AlertCategory.Damage => ("Dommage", "car-front"),
            AlertCategory.TowingRisk => ("Risque de fourrière", "truck"),
            AlertCategory.TheftSuspicion => ("Suspicion de vol", "shield-alert"),
            _ => ("Autre", "message-circle")
        };

        public static (string Label, string Icon, string Classes) Urgency(AlertUrgency urgency) => urgency switch
        {
            AlertUrgency.Low => ("Faible", "info", "bg-neutral-100 text-neutral-700 border-neutral-200"),
            AlertUrgency.Medium => ("Moyenne", "clock", "bg-amber-50 text-amber-700 border-amber-200"),
            AlertUrgency.High => ("Élevée", "alert-triangle", "bg-orange-50 text-orange-700 border-orange-200"),
            AlertUrgency.Critical => ("Critique", "siren", "bg-[#fef3f2] text-[#d92d20] border-[#fecdca]"),
            _ => ("—", "help-circle", "bg-neutral-100 text-neutral-700 border-neutral-200")
        };

        public static (string Label, string Icon, string Classes) Status(AlertStatus status) => status switch
        {
            AlertStatus.New => ("Nouvelle", "sparkles", "bg-[#0a0a0a] text-white border-[#0a0a0a]"),
            AlertStatus.Seen => ("Vue", "eye", "bg-neutral-100 text-neutral-700 border-neutral-200"),
            AlertStatus.Acknowledged => ("Prise en compte", "thumbs-up", "bg-blue-50 text-blue-700 border-blue-200"),
            AlertStatus.Resolved => ("Résolue", "check-circle", "bg-emerald-50 text-emerald-700 border-emerald-200"),
            AlertStatus.Spam => ("Signalée comme abus", "flag", "bg-neutral-100 text-neutral-500 border-neutral-200"),
            AlertStatus.Blocked => ("Bloquée", "ban", "bg-neutral-100 text-neutral-500 border-neutral-200"),
            _ => ("—", "help-circle", "bg-neutral-100 text-neutral-700 border-neutral-200")
        };
    }
}
