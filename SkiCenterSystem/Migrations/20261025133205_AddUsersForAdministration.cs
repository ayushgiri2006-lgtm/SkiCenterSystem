using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddUsersForAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Username = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserId);
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "UserId", "CreatedAt", "Email", "FullName", "IsActive", "LastLoginAt", "PasswordHash", "Role", "UpdatedAt", "Username" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 10, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), "", "Reception (gemensamt konto)", true, null, "PBKDF2-SHA256$100000$ENac5EWsJBT5zoggRDxo7Q==$YDIbZERk0DEa8vhS+5GHcs9bc4YQJRc/UzpcD89onMY=", "Reception", null, "reception1" },
                    { 2, new DateTime(2026, 10, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), "", "Skidshop (gemensamt konto)", true, null, "PBKDF2-SHA256$100000$mtt7cKwMsJzAxDRHsf6CGA==$XZSN5zfguq6oZvObaDH9BNDgLJA3UWla0xqtQRGBZpY=", "Skidshop", null, "skishop1" },
                    { 3, new DateTime(2026, 10, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), "", "Ekonomi (gemensamt konto)", true, null, "PBKDF2-SHA256$100000$ukWyjHDv8MZlIKkTS+UnCg==$f9N6vZB6Yg8eCcuJL1G9g+SA7R3SRWJGDHRlRN5Fin0=", "Ekonomi", null, "ekonomi1" },
                    { 4, new DateTime(2026, 10, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), "", "Chef (gemensamt konto)", true, null, "PBKDF2-SHA256$100000$iDhDjqQ2uqr5A0G2lhuD4A==$0UkeahEHycK97B8fo2p1dBudvkZdTT5iZmkrwV4AR7A=", "Chef", null, "chef1" },
                    { 5, new DateTime(2026, 10, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), "", "Administratör (gemensamt konto)", true, null, "PBKDF2-SHA256$100000$Nuk6pwXSWtB0KidkP489xA==$lb/ZefQu3IPDAzqVVoS7zzMZD9niTsrtrQA1kUHRXr0=", "Administrator", null, "admin1" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
