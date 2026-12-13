using System.ComponentModel.DataAnnotations;
using EzzitMustapha_MVC.Entities.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace EzzitMustapha_MVC.Models
{
    // Page publique de scan : UNIQUEMENT marque, modèle, couleur (jamais plaque, nom, id...)
    public class ScanViewModel
    {
        [BindNever, ValidateNever] public string Token { get; set; } = "";
        [BindNever, ValidateNever] public string Brand { get; set; } = "";
        [BindNever, ValidateNever] public string Model { get; set; } = "";
        [BindNever, ValidateNever] public string Color { get; set; } = "";

        [Required(ErrorMessage = "Choisissez le type de problème.")]
        public AlertCategory? Category { get; set; }

        [Required(ErrorMessage = "Choisissez l'urgence.")]
        public AlertUrgency? Urgency { get; set; } = AlertUrgency.Medium;

        [StringLength(300, ErrorMessage = "Le message ne doit pas dépasser 300 caractères.")]
        public string? Message { get; set; }

        // Personne connectée : peut choisir d'envoyer avec son compte (le conducteur verra son nom, rien d'autre)
        [BindNever, ValidateNever] public bool CanIdentify { get; set; }
        [BindNever, ValidateNever] public string IdentifyAsName { get; set; } = "";
        public bool SendWithAccount { get; set; }

        // Piège à robots : champ masqué, doit rester vide
        public string? Website { get; set; }
    }
}
