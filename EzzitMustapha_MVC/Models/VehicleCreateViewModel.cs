using System.ComponentModel.DataAnnotations;

namespace EzzitMustapha_MVC.Models
{
    public class VehicleCreateViewModel
    {
        [Required(ErrorMessage = "La marque est obligatoire.")]
        [StringLength(50)]
        public string Brand { get; set; } = string.Empty;

        [Required(ErrorMessage = "Le modèle est obligatoire.")]
        [StringLength(50)]
        public string Model { get; set; } = string.Empty;

        [Required(ErrorMessage = "La couleur est obligatoire.")]
        [StringLength(30)]
        public string Color { get; set; } = string.Empty;

        [Range(1950, 2100, ErrorMessage = "Année invalide.")]
        public int? Year { get; set; }

        [Required(ErrorMessage = "La plaque d'immatriculation est obligatoire.")]
        [StringLength(20, MinimumLength = 2, ErrorMessage = "La plaque doit contenir entre 2 et 20 caractères.")]
        public string LicensePlate { get; set; } = string.Empty;

        [Required(ErrorMessage = "La carte grise est obligatoire.")]
        public IFormFile? RegistrationDocument { get; set; }

        [Range(typeof(bool), "true", "true", ErrorMessage = "Vous devez accepter l'examen de votre document.")]
        public bool AcceptDocumentReview { get; set; }
    }
}