using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EzzitMustapha_MVC.Migrations
{
    /// <inheritdoc />
    public partial class AjoutConversationAnnonce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ListingId",
                table: "Conversations",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_ListingId",
                table: "Conversations",
                column: "ListingId");

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Listings_ListingId",
                table: "Conversations",
                column: "ListingId",
                principalTable: "Listings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Listings_ListingId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_ListingId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "ListingId",
                table: "Conversations");
        }
    }
}
