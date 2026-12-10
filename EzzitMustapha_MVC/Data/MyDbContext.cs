using EzzitMustapha_MVC.Entities;
using Microsoft.EntityFrameworkCore;
namespace EzzitMustapha_MVC.Data
{
    public class MyDbContext : DbContext
    {
        // public MyDbContext() { }
        public MyDbContext(DbContextOptions<MyDbContext> o) : base(o) { }
        public DbSet<User> Users { get; set; }
    }
}
