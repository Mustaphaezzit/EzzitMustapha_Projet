using System.ComponentModel.DataAnnotations;

namespace EzzitMustapha_MVC.Models
{
    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
        [EmailAddress(ErrorMessage = "Veuillez saisir une adresse e-mail valide.")]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;
    }
}