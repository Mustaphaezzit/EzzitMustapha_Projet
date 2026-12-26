using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace EzzitMustapha_MVC.Models
{
    // Page publique /c/{jeton} : UNIQUEMENT marque, modèle, couleur et la catégorie de l'alerte.
    public class ChatViewModel
    {
        [BindNever, ValidateNever] public string Token { get; set; } = "";
        [BindNever, ValidateNever] public string Brand { get; set; } = "";
        [BindNever, ValidateNever] public string Model { get; set; } = "";
        [BindNever, ValidateNever] public string Color { get; set; } = "";
        [BindNever, ValidateNever] public string CategoryLabel { get; set; } = "";
        [BindNever, ValidateNever] public string CategoryIcon { get; set; } = "";
        [BindNever, ValidateNever] public bool JustSent { get; set; }
        [BindNever, ValidateNever] public DateTime ExpiresAt { get; set; }
        [BindNever, ValidateNever] public List<ChatMessageItem> Messages { get; set; } = new();

        [Required(ErrorMessage = "Écrivez un message.")]
        [StringLength(300, ErrorMessage = "Le message ne doit pas dépasser 300 caractères.")]
        public string? Message { get; set; }
    }

    // Aussi renvoyé en JSON par le polling : jamais d'identifiant d'utilisateur ni de session
    public class ChatMessageItem
    {
        public int Id { get; set; }
        public bool Mine { get; set; }
        public string Content { get; set; } = "";
        public string Time { get; set; } = "";     // dd/MM HH:mm (chat anonyme)
        public string Day { get; set; } = "";      // yyyy-MM-dd (heure locale) : séparateurs de jour dans le fil
        public string Clock { get; set; } = "";    // HH:mm, affiché dans la bulle
    }
}
