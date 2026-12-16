using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgroResearch.Migrations
{
    /// <inheritdoc />
    public partial class UsePlainPassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PasswordHash",
                table: "Users",
                newName: "Password");
            // Хеши нельзя преобразовать в исходные пароли. Пустое значение закрывает вход до установки нового пароля.
            migrationBuilder.Sql("UPDATE `Users` SET `Password` = ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Обратная миграция невозможна: прежние хеши паролей удалены.");
        }
    }
}
