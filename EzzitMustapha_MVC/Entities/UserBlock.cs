using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using EzzitMustapha_MVC.Entities.Enums;

namespace EzzitMustapha_MVC.Entities;


// Table de jonction (clé composite) : A a bloqué B
[PrimaryKey(nameof(BlockerUserId), nameof(BlockedUserId))]
public class UserBlock
{
    public int BlockerUserId { get; set; }
    public User BlockerUser { get; set; } = null!;
    public int BlockedUserId { get; set; }
    public User BlockedUser { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
