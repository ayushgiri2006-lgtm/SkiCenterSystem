using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddSkiSchoolRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SkiSchoolRefunds",
                columns: table => new
                {
                    SkiSchoolRefundId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SkiSchoolEnrollmentId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RefundMethod = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkiSchoolRefunds", x => x.SkiSchoolRefundId);
                    table.ForeignKey(
                        name: "FK_SkiSchoolRefunds_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "PaymentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkiSchoolRefunds_SkiSchoolEnrollments_SkiSchoolEnrollmentId",
                        column: x => x.SkiSchoolEnrollmentId,
                        principalTable: "SkiSchoolEnrollments",
                        principalColumn: "SkiSchoolEnrollmentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolRefunds_PaymentId",
                table: "SkiSchoolRefunds",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolRefunds_SkiSchoolEnrollmentId",
                table: "SkiSchoolRefunds",
                column: "SkiSchoolEnrollmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SkiSchoolRefunds");
        }
    }
}
