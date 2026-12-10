using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


public class Post : Base
{
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public PostCategory Category { get; set; }
    [MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string Content { get; set; } = "";
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Visible;

    public int LikesCount { get; set; }
    public int CommentsCount { get; set; }

    public List<PostComment> Comments { get; set; } = new();
    public List<PostLike> Likes { get; set; } = new();
    public List<PostMedia> Media { get; set; } = new();
}
