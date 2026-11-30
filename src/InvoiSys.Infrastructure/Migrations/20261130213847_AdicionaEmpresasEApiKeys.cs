using System;
using System.Collections.Generic;
using InvoiSys.Domain.Entities;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvoiSys.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaEmpresasEApiKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Empresas, com a Empresa padrão que recebe os dados existentes.
            migrationBuilder.CreateTable(
                name: "empresas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Documento = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                    Ativa = table.Column<bool>(type: "boolean", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_empresas", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "empresas",
                columns: new[] { "Id", "Ativa", "CriadoEm", "Documento", "Nome" },
                values: new object[] { Empresa.PadraoId, true, new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), null, Empresa.NomePadrao });

            // 2. EmpresaId nas tabelas existentes. O default preenche as linhas
            //    atuais com a Empresa padrão e é removido logo em seguida: daqui
            //    para frente toda linha precisa informar a empresa.
            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "usuarios",
                type: "uuid",
                nullable: false,
                defaultValue: Empresa.PadraoId);

            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "registros_auditoria",
                type: "uuid",
                nullable: false,
                defaultValue: Empresa.PadraoId);

            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "fontes",
                type: "uuid",
                nullable: false,
                defaultValue: Empresa.PadraoId);

            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "execucoes_coleta",
                type: "uuid",
                nullable: false,
                defaultValue: Empresa.PadraoId);

            migrationBuilder.AddColumn<Guid>(
                name: "EmpresaId",
                table: "documentos",
                type: "uuid",
                nullable: false,
                defaultValue: Empresa.PadraoId);

            migrationBuilder.AlterColumn<Guid>(
                name: "EmpresaId",
                table: "usuarios",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: Empresa.PadraoId);

            migrationBuilder.AlterColumn<Guid>(
                name: "EmpresaId",
                table: "registros_auditoria",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: Empresa.PadraoId);

            migrationBuilder.AlterColumn<Guid>(
                name: "EmpresaId",
                table: "fontes",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: Empresa.PadraoId);

            migrationBuilder.AlterColumn<Guid>(
                name: "EmpresaId",
                table: "execucoes_coleta",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: Empresa.PadraoId);

            migrationBuilder.AlterColumn<Guid>(
                name: "EmpresaId",
                table: "documentos",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: Empresa.PadraoId);

            // 3. O índice único de documentos passa a ser por empresa
            //    (usado no ON CONFLICT do DocumentoRepository).
            migrationBuilder.DropIndex(
                name: "IX_documentos_UrlOriginal_Hash",
                table: "documentos");

            // 4. Chaves de API.
            migrationBuilder.CreateTable(
                name: "api_keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Prefixo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Escopos = table.Column<List<string>>(type: "text[]", nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CriadaPorUsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevogadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UltimoUsoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_keys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_api_keys_empresas_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_api_keys_usuarios_CriadaPorUsuarioId",
                        column: x => x.CriadaPorUsuarioId,
                        principalTable: "usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_EmpresaId",
                table: "usuarios",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_registros_auditoria_EmpresaId",
                table: "registros_auditoria",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_fontes_EmpresaId",
                table: "fontes",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_execucoes_coleta_EmpresaId",
                table: "execucoes_coleta",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_documentos_EmpresaId_UrlOriginal_Hash",
                table: "documentos",
                columns: new[] { "EmpresaId", "UrlOriginal", "Hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_CriadaPorUsuarioId",
                table: "api_keys",
                column: "CriadaPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_EmpresaId",
                table: "api_keys",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_Prefixo",
                table: "api_keys",
                column: "Prefixo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_empresas_Documento",
                table: "empresas",
                column: "Documento",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_documentos_empresas_EmpresaId",
                table: "documentos",
                column: "EmpresaId",
                principalTable: "empresas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_execucoes_coleta_empresas_EmpresaId",
                table: "execucoes_coleta",
                column: "EmpresaId",
                principalTable: "empresas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_fontes_empresas_EmpresaId",
                table: "fontes",
                column: "EmpresaId",
                principalTable: "empresas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_registros_auditoria_empresas_EmpresaId",
                table: "registros_auditoria",
                column: "EmpresaId",
                principalTable: "empresas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_usuarios_empresas_EmpresaId",
                table: "usuarios",
                column: "EmpresaId",
                principalTable: "empresas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_documentos_empresas_EmpresaId",
                table: "documentos");

            migrationBuilder.DropForeignKey(
                name: "FK_execucoes_coleta_empresas_EmpresaId",
                table: "execucoes_coleta");

            migrationBuilder.DropForeignKey(
                name: "FK_fontes_empresas_EmpresaId",
                table: "fontes");

            migrationBuilder.DropForeignKey(
                name: "FK_registros_auditoria_empresas_EmpresaId",
                table: "registros_auditoria");

            migrationBuilder.DropForeignKey(
                name: "FK_usuarios_empresas_EmpresaId",
                table: "usuarios");

            migrationBuilder.DropTable(
                name: "api_keys");

            migrationBuilder.DropTable(
                name: "empresas");

            migrationBuilder.DropIndex(
                name: "IX_usuarios_EmpresaId",
                table: "usuarios");

            migrationBuilder.DropIndex(
                name: "IX_registros_auditoria_EmpresaId",
                table: "registros_auditoria");

            migrationBuilder.DropIndex(
                name: "IX_fontes_EmpresaId",
                table: "fontes");

            migrationBuilder.DropIndex(
                name: "IX_execucoes_coleta_EmpresaId",
                table: "execucoes_coleta");

            migrationBuilder.DropIndex(
                name: "IX_documentos_EmpresaId_UrlOriginal_Hash",
                table: "documentos");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "registros_auditoria");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "fontes");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "execucoes_coleta");

            migrationBuilder.DropColumn(
                name: "EmpresaId",
                table: "documentos");

            migrationBuilder.CreateIndex(
                name: "IX_documentos_UrlOriginal_Hash",
                table: "documentos",
                columns: new[] { "UrlOriginal", "Hash" },
                unique: true);
        }
    }
}
