using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlToner.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Agencia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Activa = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Agencia", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConteoFisico",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Observacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConteoFisico", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Toner",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Codigo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Modelo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Marca = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ImpresorasCompatibles = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DescripcionPedido = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StockMinimo = table.Column<int>(type: "int", nullable: false),
                    StockObjetivo = table.Column<int>(type: "int", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Toner", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConteoDetalle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConteoId = table.Column<int>(type: "int", nullable: false),
                    TonerId = table.Column<int>(type: "int", nullable: false),
                    StockSistema = table.Column<int>(type: "int", nullable: false),
                    StockContado = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConteoDetalle", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConteoDetalle_ConteoFisico_ConteoId",
                        column: x => x.ConteoId,
                        principalTable: "ConteoFisico",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConteoDetalle_Toner_TonerId",
                        column: x => x.TonerId,
                        principalTable: "Toner",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Movimiento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TonerId = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    AgenciaId = table.Column<int>(type: "int", nullable: true),
                    Referencia = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ConteoId = table.Column<int>(type: "int", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Movimiento", x => x.Id);
                    table.CheckConstraint("CK_Movimiento_Cantidad", "([Tipo] = 'Ajuste' AND [Cantidad] <> 0) OR ([Tipo] <> 'Ajuste' AND [Cantidad] > 0)");
                    table.ForeignKey(
                        name: "FK_Movimiento_Agencia_AgenciaId",
                        column: x => x.AgenciaId,
                        principalTable: "Agencia",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movimiento_ConteoFisico_ConteoId",
                        column: x => x.ConteoId,
                        principalTable: "ConteoFisico",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Movimiento_Toner_TonerId",
                        column: x => x.TonerId,
                        principalTable: "Toner",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Agencia_Nombre",
                table: "Agencia",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConteoDetalle_ConteoId_TonerId",
                table: "ConteoDetalle",
                columns: new[] { "ConteoId", "TonerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConteoDetalle_TonerId",
                table: "ConteoDetalle",
                column: "TonerId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimiento_AgenciaId",
                table: "Movimiento",
                column: "AgenciaId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimiento_ConteoId",
                table: "Movimiento",
                column: "ConteoId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimiento_Fecha",
                table: "Movimiento",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Movimiento_TonerId_Fecha",
                table: "Movimiento",
                columns: new[] { "TonerId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_Toner_Codigo",
                table: "Toner",
                column: "Codigo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConteoDetalle");

            migrationBuilder.DropTable(
                name: "Movimiento");

            migrationBuilder.DropTable(
                name: "Agencia");

            migrationBuilder.DropTable(
                name: "ConteoFisico");

            migrationBuilder.DropTable(
                name: "Toner");
        }
    }
}
