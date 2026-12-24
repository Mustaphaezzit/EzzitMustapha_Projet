using EzzitMustapha_MVC.Entities;
using Microsoft.EntityFrameworkCore;
namespace EzzitMustapha_MVC.Data
{
    public class MyDbContext : DbContext
    {
        // public MyDbContext() { }
        public MyDbContext(DbContextOptions<MyDbContext> o) : base(o) { }

        public DbSet<User> Users { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<VehicleDocument> VehicleDocuments { get; set; }
        public DbSet<VehicleQrCode> VehicleQrCodes { get; set; }
        public DbSet<VehicleAlert> VehicleAlerts { get; set; }
        public DbSet<VehicleAlertAttachment> VehicleAlertAttachments { get; set; }
        public DbSet<ScannerSession> ScannerSessions { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<ConversationParticipant> ConversationParticipants { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Report> Reports { get; set; }
        public DbSet<Post> Posts { get; set; }
        public DbSet<PostComment> PostComments { get; set; }
        public DbSet<PostLike> PostLikes { get; set; }
        public DbSet<PostMedia> PostMedia { get; set; }
        public DbSet<Listing> Listings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Vehicle>(e =>
            {
                // Deux liens vers User : le propriétaire et l'admin qui a validé.
                e.HasOne(v => v.Owner).WithMany().HasForeignKey(v => v.OwnerId);
                e.HasOne(v => v.VerifiedByUser).WithMany().HasForeignKey(v => v.VerifiedByUserId);

                e.Property(v => v.VerificationStatus).HasConversion<string>().HasMaxLength(20);

                // Une plaque ne peut être VALIDÉE que pour un seul propriétaire.
                e.HasIndex(v => v.LicensePlateNormalized)
                    .IsUnique()
                    .HasFilter("[VerificationStatus] = 'Verified' AND [IsDeleted] = 0");
            });

            modelBuilder.Entity<VehicleDocument>(e =>
            {
                e.Property(d => d.Type).HasConversion<string>().HasMaxLength(30);
            });

            modelBuilder.Entity<Notification>(e =>
            {
                e.Property(n => n.Type).HasConversion<string>().HasMaxLength(30);
                e.Property(n => n.Channel).HasConversion<string>().HasMaxLength(20);
            });

            modelBuilder.Entity<Conversation>(e =>
            {
                e.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);

                // Accès du scanner par /c/{jeton} : on ne stocke que le SHA-256 du jeton
                e.HasIndex(c => c.AccessTokenHash)
                    .IsUnique()
                    .HasFilter("[AccessTokenHash] IS NOT NULL");
                e.HasIndex(c => c.AlertId);
                e.HasIndex(c => c.ListingId);
            });

            modelBuilder.Entity<Report>(e =>
            {
                // Deux liens vers User : la personne qui signale et le membre de l'équipe qui décide
                e.HasOne(r => r.ReporterUser).WithMany().HasForeignKey(r => r.ReporterUserId);
                e.HasOne(r => r.ReviewedByUser).WithMany().HasForeignKey(r => r.ReviewedByUserId);

                e.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(20);
                e.Property(r => r.Reason).HasConversion<string>().HasMaxLength(20);
                e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            });

            // Pseudo public de la communauté : unique quand il est choisi
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Pseudo)
                .IsUnique()
                .HasFilter("[Pseudo] IS NOT NULL");

            modelBuilder.Entity<Post>(e =>
            {
                e.Property(p => p.Category).HasConversion<string>().HasMaxLength(20);
                e.Property(p => p.ModerationStatus).HasConversion<string>().HasMaxLength(20);
                e.HasIndex(p => p.CreatedAt);
            });

            modelBuilder.Entity<PostComment>(e =>
            {
                e.Property(c => c.ModerationStatus).HasConversion<string>().HasMaxLength(20);
                e.HasIndex(c => new { c.PostId, c.CreatedAt });
            });

            modelBuilder.Entity<Listing>(e =>
            {
                e.Property(l => l.Category).HasConversion<string>().HasMaxLength(20);
                e.Property(l => l.Condition).HasConversion<string>().HasMaxLength(20);
                e.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);
                e.Property(l => l.ModerationStatus).HasConversion<string>().HasMaxLength(20);
                e.Property(l => l.Price).HasPrecision(10, 2);
                e.HasIndex(l => new { l.Status, l.ExpiresAt });   // liste des annonces actives non expirées
                e.HasIndex(l => l.CreatedAt);
            });

            // Aucune suppression en cascade : SQL Server refuse les chemins de cascade multiples
            foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }
}