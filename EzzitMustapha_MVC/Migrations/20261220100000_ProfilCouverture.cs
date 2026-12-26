using EzzitMustapha_MVC.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EzzitMustapha_MVC.Migrations
{
    // Profil : photo de couverture (nom de fichier aléatoire, fichier stocké dans App_Data/Profiles).
    // La photo de profil utilise la colonne AvatarFileName, qui existait déjà.
    // Migration écrite dans le projet Suite et DÉJÀ APPLIQUÉE à la base (historique __EFMigrationsHistory) :
    // le fichier est copié ici et la colonne ajoutée à la main au snapshot, sans Add-Migration.
    [DbContext(typeof(MyDbContext))]
    [Migration("20261220100000_ProfilCouverture")]
    public partial class ProfilCouverture : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CoverFileName",
                table: "Users",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CoverFileName",
                table: "Users");
        }
    }
}
