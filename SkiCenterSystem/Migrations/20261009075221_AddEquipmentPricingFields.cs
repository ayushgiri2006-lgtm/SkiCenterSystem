using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddEquipmentPricingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ServiceType",
                table: "Prices",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<int>(
                name: "EquipmentTypeId",
                table: "Prices",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductCode",
                table: "Prices",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RentalDays",
                table: "Prices",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Prices_EquipmentTypeId",
                table: "Prices",
                column: "EquipmentTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Prices_ServiceType_ProductCode_RentalDays",
                table: "Prices",
                columns: new[] { "ServiceType", "ProductCode", "RentalDays" });

            migrationBuilder.AddForeignKey(
                name: "FK_Prices_EquipmentTypes_EquipmentTypeId",
                table: "Prices",
                column: "EquipmentTypeId",
                principalTable: "EquipmentTypes",
                principalColumn: "EquipmentTypeId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Prices_EquipmentTypes_EquipmentTypeId",
                table: "Prices");

            migrationBuilder.DropIndex(
                name: "IX_Prices_EquipmentTypeId",
                table: "Prices");

            migrationBuilder.DropIndex(
                name: "IX_Prices_ServiceType_ProductCode_RentalDays",
                table: "Prices");

            migrationBuilder.DropColumn(
                name: "EquipmentTypeId",
                table: "Prices");

            migrationBuilder.DropColumn(
                name: "ProductCode",
                table: "Prices");

            migrationBuilder.DropColumn(
                name: "RentalDays",
                table: "Prices");

            migrationBuilder.AlterColumn<string>(
                name: "ServiceType",
                table: "Prices",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
