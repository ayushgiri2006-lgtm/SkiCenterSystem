using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddSkiSchoolPaymentRelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SkiSchoolEnrollmentId",
                table: "Payments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SkiSchoolEnrollmentId",
                table: "Payments",
                column: "SkiSchoolEnrollmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_SkiSchoolEnrollments_SkiSchoolEnrollmentId",
                table: "Payments",
                column: "SkiSchoolEnrollmentId",
                principalTable: "SkiSchoolEnrollments",
                principalColumn: "SkiSchoolEnrollmentId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_SkiSchoolEnrollments_SkiSchoolEnrollmentId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_SkiSchoolEnrollmentId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "SkiSchoolEnrollmentId",
                table: "Payments");
        }
    }
}
