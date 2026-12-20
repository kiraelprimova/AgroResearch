using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgroResearch.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(name: "Username", table: "Users", newName: "Email");
            migrationBuilder.RenameIndex(name: "IX_Users_Username", table: "Users", newName: "IX_Users_Email");
            migrationBuilder.AlterColumn<string>(
                name: "Email", table: "Users", type: "varchar(254)", maxLength: 254,
                nullable: false, oldClrType: typeof(string), oldType: "varchar(100)", oldMaxLength: 100)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.RenameColumn(name: "Password", table: "Users", newName: "PasswordHash");
            migrationBuilder.Sql("UPDATE `Users` SET `PasswordHash` = ''");
            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Users",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Employee")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql(
                "UPDATE `Experiments` SET `Name` = REPLACE(REPLACE(REPLACE(`Name`, ' \u00b7 ', ', '), '\u00b7', ','), '\u2014', '-') " +
                "WHERE INSTR(`Name`, '\u00b7') > 0 OR INSTR(`Name`, '\u2014') > 0");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Восстановление прежних паролей невозможно.");
        }
    }
}
