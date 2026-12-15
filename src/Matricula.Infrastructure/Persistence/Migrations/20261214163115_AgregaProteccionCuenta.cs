using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Matricula.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregaProteccionCuenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "proteccion",
                table: "usuario",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                // Las cuentas que ya existen quedan sin protección (RN-53); EF siempre envía el valor al insertar.
                defaultValue: "Ninguna");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "proteccion",
                table: "usuario");
        }
    }
}
