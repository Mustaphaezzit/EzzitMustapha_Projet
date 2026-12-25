using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Libellés, icônes Lucide et couleurs des alertes (interface en français).
    // Un statut s'affiche toujours avec une icône ET un texte, jamais par la couleur seule.
    public static class AlertDisplay
    {
        public static (string Label, string Icon) Category(AlertCategory category)
        {
            switch (category)
            {
                case AlertCategory.BadParking: return ("Stationnement gênant", "circle-parking");
                case AlertCategory.LightsOn: return ("Phares allumés", "lightbulb");
                case AlertCategory.WindowOpen: return ("Vitre ouverte", "app-window");
                case AlertCategory.Damage: return ("Dommage", "car-front");
                case AlertCategory.TowingRisk: return ("Risque de fourrière", "truck");
                case AlertCategory.TheftSuspicion: return ("Suspicion de vol", "shield-alert");
                default: return ("Autre", "message-circle");
            }
        }

        public static (string Label, string Icon, string Classes) Urgency(AlertUrgency urgency)
        {
            switch (urgency)
            {
                case AlertUrgency.Low: return ("Faible", "info", "bg-neutral-100 text-neutral-700 border-neutral-200");
                case AlertUrgency.Medium: return ("Moyenne", "clock", "bg-amber-50 text-amber-700 border-amber-200");
                case AlertUrgency.High: return ("Élevée", "alert-triangle", "bg-orange-50 text-orange-700 border-orange-200");
                case AlertUrgency.Critical: return ("Critique", "siren", "bg-[#fef3f2] text-[#d92d20] border-[#fecdca]");
                default: return ("—", "help-circle", "bg-neutral-100 text-neutral-700 border-neutral-200");
            }
        }

        public static (string Label, string Icon, string Classes) Status(AlertStatus status)
        {
            switch (status)
            {
                case AlertStatus.New: return ("Nouvelle", "sparkles", "bg-[#0a0a0a] text-white border-[#0a0a0a]");
                case AlertStatus.Seen: return ("Vue", "eye", "bg-neutral-100 text-neutral-700 border-neutral-200");
                case AlertStatus.Acknowledged: return ("Prise en compte", "thumbs-up", "bg-blue-50 text-blue-700 border-blue-200");
                case AlertStatus.Resolved: return ("Résolue", "check-circle", "bg-emerald-50 text-emerald-700 border-emerald-200");
                case AlertStatus.Spam: return ("Signalée comme abus", "flag", "bg-neutral-100 text-neutral-500 border-neutral-200");
                case AlertStatus.Blocked: return ("Bloquée", "ban", "bg-neutral-100 text-neutral-500 border-neutral-200");
                default: return ("—", "help-circle", "bg-neutral-100 text-neutral-700 border-neutral-200");
            }
        }
    }
}
