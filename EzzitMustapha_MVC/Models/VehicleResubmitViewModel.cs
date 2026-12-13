using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace EzzitMustapha_MVC.Models
{
    // Renvoi d'une carte grise après un refus (étape 05d)
    public class VehicleResubmitViewModel
    {
        public int Id { get; set; }

        // Affichage seulement : rechargés depuis la base, jamais lus dans le formulaire
        [BindNever, ValidateNever] public string Brand { get; set; } = "";
        [BindNever, ValidateNever] public string Model { get; set; } = "";
        [BindNever, ValidateNever] public string? RejectionReason { get; set; }

        // Modifiable : le refus peut venir d'une plaque mal saisie
        [Required(ErrorMessage = "La plaque d'immatriculation est obligatoire.")]
        [StringLength(20, MinimumLength = 2, ErrorMessage = "La plaque doit contenir entre 2 et 20 caractères.")]
        public string LicensePlate { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sélectionnez votre nouvelle carte grise.")]
        public IFormFile? RegistrationDocument { get; set; }

        [Range(typeof(bool), "true", "true", ErrorMessage = "Vous devez accepter l'examen de votre document.")]
        public bool AcceptDocumentReview { get; set; }
    }
}
