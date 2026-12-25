using System.ComponentModel.DataAnnotations;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Models
{
    // Libellés et icônes du forum (icône + texte, jamais la couleur seule)
    public static class CommunityDisplay
    {
        public const int TitleMaxLength = 150;
        public const int ContentMaxLength = 4000;
        public const int CommentMaxLength = 1000;

        public static readonly PostCategory[] Categories =
        {
            PostCategory.Tips, PostCategory.Traffic, PostCategory.Help, PostCategory.News, PostCategory.Other
        };

        public static (string Label, string Icon) Category(PostCategory category)
        {
            switch (category)
            {
                case PostCategory.Tips: return ("Conseils", "lightbulb");
                case PostCategory.Traffic: return ("Circulation", "traffic-cone");
                case PostCategory.Help: return ("Entraide", "life-buoy");
                case PostCategory.News: return ("Actualités", "newspaper");
                default: return ("Autre", "message-square");
            }
        }

        // « il y a 5 min », « hier », sinon la date
        public static string Ago(DateTime utc)
        {
            var span = DateTime.UtcNow - utc;
            if (span.TotalMinutes < 1) return "à l'instant";
            if (span.TotalMinutes < 60) return $"il y a {(int)span.TotalMinutes} min";
            if (span.TotalHours < 24) return $"il y a {(int)span.TotalHours} h";
            if (span.TotalDays < 2) return "hier";
            if (span.TotalDays < 7) return $"il y a {(int)span.TotalDays} jours";
            return utc.ToLocalTime().ToString("dd/MM/yyyy");
        }
    }

    // ==================== LISTE ====================

    public class PostListViewModel
    {
        public PostCategory? Category { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public bool HasPseudo { get; set; }
        public List<PostListItem> Items { get; set; } = new();
    }

    public class PostListItem
    {
        public int Id { get; set; }
        public PostCategory Category { get; set; }
        public string Title { get; set; } = "";
        public string Excerpt { get; set; } = "";
        public string AuthorPseudo { get; set; } = "";
        public bool IsMine { get; set; }
        public int LikesCount { get; set; }
        public int CommentsCount { get; set; }
        public bool LikedByMe { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // ==================== CRÉATION ====================

    public class PostCreateViewModel
    {
        [Required(ErrorMessage = "Choisissez une catégorie.")]
        public PostCategory? Category { get; set; }

        [Required(ErrorMessage = "Le titre est obligatoire.")]
        [StringLength(CommunityDisplay.TitleMaxLength, MinimumLength = 5, ErrorMessage = "Le titre doit faire entre 5 et 150 caractères.")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Le texte est obligatoire.")]
        [StringLength(CommunityDisplay.ContentMaxLength, MinimumLength = 10, ErrorMessage = "Le texte doit faire entre 10 et 4000 caractères.")]
        public string Content { get; set; } = "";
    }

    // ==================== DÉTAIL ====================

    public class PostDetailsViewModel
    {
        public int Id { get; set; }
        public PostCategory Category { get; set; }
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public string AuthorPseudo { get; set; } = "";
        public bool IsMine { get; set; }
        public int LikesCount { get; set; }
        public int CommentsCount { get; set; }
        public bool LikedByMe { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool HasPseudo { get; set; }
        public List<PostCommentItem> Comments { get; set; } = new();   // premier niveau (plus récents d'abord), avec leurs réponses
        public int CommentsPage { get; set; } = 1;                      // nombre de « pages » de commentaires affichées
        public int MoreComments { get; set; }                           // commentaires principaux pas encore affichés
        public List<RelatedPostItem> Related { get; set; } = new();     // colonne de droite : même catégorie
    }

    // Formulaire « Répondre » (sous un commentaire ou sous une réponse). Toujours 2 niveaux :
    // la réponse est rattachée au commentaire principal (ParentId) ; ReplyToId = la réponse à laquelle on répond.
    public class ReplyFormViewModel
    {
        public int PostId { get; set; }
        public int ParentId { get; set; }
        public int? ReplyToId { get; set; }
        public string ReplyToPseudo { get; set; } = "";
        public bool Small { get; set; }                // bouton plus discret sous une réponse
    }

    public class RelatedPostItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string AuthorPseudo { get; set; } = "";
        public int CommentsCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class PostCommentItem
    {
        public const int RepliesShown = 2;             // réponses visibles d'emblée ; les plus anciennes sont repliées
        public int Id { get; set; }
        public string AuthorPseudo { get; set; } = "";
        public bool IsMine { get; set; }
        public bool IsPostAuthor { get; set; }         // badge « Auteur »
        public bool IsDeleted { get; set; }            // supprimé par son auteur mais gardé pour ses réponses
        public bool IsHidden { get; set; }             // masqué par la modération, gardé pour ses réponses
        public string Content { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<PostCommentItem> Replies { get; set; } = new();
    }

    // ==================== PSEUDO ====================

    public class PseudoViewModel
    {
        [Required(ErrorMessage = "Choisissez un pseudo.")]
        [StringLength(20, MinimumLength = 3, ErrorMessage = "Le pseudo doit faire entre 3 et 20 caractères.")]
        [RegularExpression(@"^[A-Za-z0-9_.\-]+$", ErrorMessage = "Lettres sans accent, chiffres, « _ », « . » et « - » seulement.")]
        public string Pseudo { get; set; } = "";

        public string? ReturnUrl { get; set; }
    }
}
