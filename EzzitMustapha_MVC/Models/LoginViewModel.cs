using System.ComponentModel.DataAnnotations;

namespace EzzitMustapha_MVC.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "L'adresse e-mail ou le numéro de téléphone est obligatoire.")]
    [Display(Name = "E-mail ou Téléphone")]
    public string Identifier { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [MinLength(8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    [DataType(DataType.Password)]
    public string MotDePasse { get; set; } = string.Empty;
}