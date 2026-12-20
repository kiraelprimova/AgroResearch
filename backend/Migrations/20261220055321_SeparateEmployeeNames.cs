using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgroResearch.Migrations
{
    /// <inheritdoc />
    public partial class SeparateEmployeeNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "FullName",
                table: "Users",
                newName: "LastName");

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "Users",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "MiddleName",
                table: "Users",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            // В старой форме порядок был «Фамилия Имя Отчество». Одиночное имя оставляем именем.
            migrationBuilder.Sql("""
                UPDATE Users SET LastName = REGEXP_REPLACE(TRIM(LastName), '[[:space:]]+', ' ');
                """);
            migrationBuilder.Sql("""
                UPDATE Users SET
                    FirstName = SUBSTRING_INDEX(SUBSTRING_INDEX(LastName, ' ', 2), ' ', -1),
                    MiddleName = NULLIF(TRIM(SUBSTRING(LastName, CHAR_LENGTH(SUBSTRING_INDEX(LastName, ' ', 2)) + 1)), ''),
                    LastName = IF(INSTR(LastName, ' ') = 0, '', SUBSTRING_INDEX(LastName, ' ', 1));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE Users SET LastName = CONCAT_WS(' ', NULLIF(LastName, ''), FirstName, MiddleName);
                """);
            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MiddleName",
                table: "Users");

            migrationBuilder.RenameColumn(
                name: "LastName",
                table: "Users",
                newName: "FullName");
        }
    }
}
