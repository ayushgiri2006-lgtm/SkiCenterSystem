using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddVatFieldsToTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "SkiSchoolEnrollments",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatClassification",
                table: "SkiSchoolEnrollments",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatRate",
                table: "SkiSchoolEnrollments",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "RentalItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatClassification",
                table: "RentalItems",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatRate",
                table: "RentalItems",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "BookingItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatClassification",
                table: "BookingItems",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "SkiSchoolEnrollments");

            migrationBuilder.DropColumn(
                name: "VatClassification",
                table: "SkiSchoolEnrollments");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "SkiSchoolEnrollments");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "RentalItems");

            migrationBuilder.DropColumn(
                name: "VatClassification",
                table: "RentalItems");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "RentalItems");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "BookingItems");

            migrationBuilder.DropColumn(
                name: "VatClassification",
                table: "BookingItems");
        }
    }
}
