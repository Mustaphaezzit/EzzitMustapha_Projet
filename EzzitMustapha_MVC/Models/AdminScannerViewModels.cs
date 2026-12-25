namespace EzzitMustapha_MVC.Models
{
    // Une ligne de la liste noire des scanners.
    // Un scanner n'a pas de compte : on montre seulement le numéro de session et le début de l'empreinte, jamais l'IP.
    public class AdminScannerItem
    {
        public int Id { get; set; }
        public string ShortHash { get; set; } = "";
        public int AlertCount { get; set; }
        public int VehicleCount { get; set; }          // véhicules différents alertés
        public int AbuseReportCount { get; set; }
        public int ConfirmedAbuseCount { get; set; }    // signalements confirmés par l'équipe
        public DateTime FirstSeenAt { get; set; }
        public DateTime LastSeenAt { get; set; }
        public bool IsBanned { get; set; }
        public DateTime? BannedUntil { get; set; }      // null + IsBanned = sans fin
    }
}
