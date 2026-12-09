using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace gestaotcc.Infra.Database.PostgresSql.Migrations
{
    /// <inheritdoc />
    public partial class ProtectCatalogDeleteConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampiCourses_Campi_CampiId",
                table: "CampiCourses");

            migrationBuilder.DropForeignKey(
                name: "FK_CampiCourses_Courses_CourseId",
                table: "CampiCourses");

            migrationBuilder.DropForeignKey(
                name: "FK_Tccs_Semesters_SemesterId",
                table: "Tccs");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_CampiCourses_CampiCourseId",
                table: "Users");

            migrationBuilder.AddForeignKey(
                name: "FK_CampiCourses_Campi_CampiId",
                table: "CampiCourses",
                column: "CampiId",
                principalTable: "Campi",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampiCourses_Courses_CourseId",
                table: "CampiCourses",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tccs_Semesters_SemesterId",
                table: "Tccs",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_CampiCourses_CampiCourseId",
                table: "Users",
                column: "CampiCourseId",
                principalTable: "CampiCourses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampiCourses_Campi_CampiId",
                table: "CampiCourses");

            migrationBuilder.DropForeignKey(
                name: "FK_CampiCourses_Courses_CourseId",
                table: "CampiCourses");

            migrationBuilder.DropForeignKey(
                name: "FK_Tccs_Semesters_SemesterId",
                table: "Tccs");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_CampiCourses_CampiCourseId",
                table: "Users");

            migrationBuilder.AddForeignKey(
                name: "FK_CampiCourses_Campi_CampiId",
                table: "CampiCourses",
                column: "CampiId",
                principalTable: "Campi",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CampiCourses_Courses_CourseId",
                table: "CampiCourses",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tccs_Semesters_SemesterId",
                table: "Tccs",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_CampiCourses_CampiCourseId",
                table: "Users",
                column: "CampiCourseId",
                principalTable: "CampiCourses",
                principalColumn: "Id");
        }
    }
}
