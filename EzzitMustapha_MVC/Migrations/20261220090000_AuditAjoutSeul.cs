using EzzitMustapha_MVC.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EzzitMustapha_MVC.Migrations
{
    // Journal d'audit en ajout seul : la base refuse toute modification ou suppression.
    // Aucun changement de modèle (le snapshot ne bouge pas) : seulement un déclencheur SQL Server
    // qui refuse toute modification ou suppression dans AuditLogs, même hors de l'application.
    // L'insertion n'est pas concernée : EF Core peut toujours ajouter des lignes.
    [DbContext(typeof(MyDbContext))]
    [Migration("20261220090000_AuditAjoutSeul")]
    public partial class AuditAjoutSeul : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE TRIGGER [dbo].[TR_AuditLogs_AppendOnly]
ON [dbo].[AuditLogs]
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51000, N'Le journal d''audit est en ajout seul : modification et suppression interdites.', 1;
END");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_AuditLogs_AppendOnly];");
        }
    }
}
