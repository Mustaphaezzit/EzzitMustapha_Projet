using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EzzitMustapha_MVC.Migrations
{
    /// <inheritdoc />
    public partial class verifPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhoneOtpCode",
                table: "Users",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PhoneOtpExpiresAt",
                table: "Users",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PhoneOtpCode",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PhoneOtpExpiresAt",
                table: "Users");
        }
    }
}
