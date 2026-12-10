using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


public class PostMedia : Base
{
    public int PostId { get; set; }
    public Post Post { get; set; } = null!;

    [MaxLength(64)] public string FileName { get; set; } = "";
    [MaxLength(50)] public string ContentType { get; set; } = "";
}
