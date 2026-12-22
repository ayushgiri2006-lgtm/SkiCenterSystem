using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkiCenterSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddSkiSchoolCoursesAndEnrollments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SkiSchoolCourseId",
                table: "SkiLessonSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SkiSchoolCourses",
                columns: table => new
                {
                    SkiSchoolCourseId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SkiLessonId = table.Column<int>(type: "int", nullable: false),
                    BookingPeriod = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkiSchoolCourses", x => x.SkiSchoolCourseId);
                    table.ForeignKey(
                        name: "FK_SkiSchoolCourses_SkiLessons_SkiLessonId",
                        column: x => x.SkiLessonId,
                        principalTable: "SkiLessons",
                        principalColumn: "SkiLessonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SkiSchoolEnrollments",
                columns: table => new
                {
                    SkiSchoolEnrollmentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SkiSchoolCourseId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    BookingId = table.Column<int>(type: "int", nullable: true),
                    ParticipantName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Age = table.Column<int>(type: "int", nullable: true),
                    CoursePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkiSchoolEnrollments", x => x.SkiSchoolEnrollmentId);
                    table.ForeignKey(
                        name: "FK_SkiSchoolEnrollments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "BookingId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkiSchoolEnrollments_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkiSchoolEnrollments_SkiSchoolCourses_SkiSchoolCourseId",
                        column: x => x.SkiSchoolCourseId,
                        principalTable: "SkiSchoolCourses",
                        principalColumn: "SkiSchoolCourseId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SkiLessonSessions_SkiSchoolCourseId",
                table: "SkiLessonSessions",
                column: "SkiSchoolCourseId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiLessonParticipants_SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants",
                column: "SkiSchoolEnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolCourses_SkiLessonId",
                table: "SkiSchoolCourses",
                column: "SkiLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolEnrollments_BookingId",
                table: "SkiSchoolEnrollments",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolEnrollments_CustomerId",
                table: "SkiSchoolEnrollments",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SkiSchoolEnrollments_SkiSchoolCourseId",
                table: "SkiSchoolEnrollments",
                column: "SkiSchoolCourseId");

            migrationBuilder.AddForeignKey(
                name: "FK_SkiLessonParticipants_SkiSchoolEnrollments_SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants",
                column: "SkiSchoolEnrollmentId",
                principalTable: "SkiSchoolEnrollments",
                principalColumn: "SkiSchoolEnrollmentId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SkiLessonSessions_SkiSchoolCourses_SkiSchoolCourseId",
                table: "SkiLessonSessions",
                column: "SkiSchoolCourseId",
                principalTable: "SkiSchoolCourses",
                principalColumn: "SkiSchoolCourseId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SkiLessonParticipants_SkiSchoolEnrollments_SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_SkiLessonSessions_SkiSchoolCourses_SkiSchoolCourseId",
                table: "SkiLessonSessions");

            migrationBuilder.DropTable(
                name: "SkiSchoolEnrollments");

            migrationBuilder.DropTable(
                name: "SkiSchoolCourses");

            migrationBuilder.DropIndex(
                name: "IX_SkiLessonSessions_SkiSchoolCourseId",
                table: "SkiLessonSessions");

            migrationBuilder.DropIndex(
                name: "IX_SkiLessonParticipants_SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants");

            migrationBuilder.DropColumn(
                name: "SkiSchoolCourseId",
                table: "SkiLessonSessions");

            migrationBuilder.DropColumn(
                name: "SkiSchoolEnrollmentId",
                table: "SkiLessonParticipants");
        }
    }
}
