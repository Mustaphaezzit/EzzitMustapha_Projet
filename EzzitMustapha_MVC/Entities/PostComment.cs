using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


public class PostComment : Base
{
    public int PostId { get; set; }
    public Post Post { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public int? ParentCommentId { get; set; }               // 2 niveaux maximum
    public PostComment? ParentComment { get; set; }

    [MaxLength(1000)] public string Content { get; set; } = "";
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Visible;
}
