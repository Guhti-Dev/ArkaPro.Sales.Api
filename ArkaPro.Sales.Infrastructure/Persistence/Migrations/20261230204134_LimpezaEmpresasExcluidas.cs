using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArkaPro.Sales.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Faxina única: dados das Vendas de empresas que já foram apagadas no Business antes de a
    /// exclusão de organização passar pelas Vendas. Só os ids abaixo (conferidos em produção em
    /// 30/12/2026: não existem mais em ARKAPRO_BUSINESS.EMPRESA). Das folhas para a raiz.
    /// Recebedor no Payment e arquivos no R2 saem em migrations/limpeza próprias.
    /// </summary>
    public partial class LimpezaEmpresasExcluidas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE limpeza_empresa(id uuid) ON COMMIT DROP;
                INSERT INTO limpeza_empresa VALUES ('0165d7d0-e892-819a-a35c-a95aecbd0d2e');

                DELETE FROM "PEDIDO_EVENTO" WHERE "CD_PEDIDO" IN (SELECT "CD_PEDIDO" FROM "PEDIDO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "PEDIDO_ITEM"   WHERE "CD_PEDIDO" IN (SELECT "CD_PEDIDO" FROM "PEDIDO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "PEDIDO"        WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "SAIDA_EVENTO"  WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "COMPRADOR_SESSAO" WHERE "CD_COMPRADOR" IN (SELECT "CD_COMPRADOR" FROM "COMPRADOR" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "COMPRADOR_CODIGO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "COMPRADOR"     WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "PRODUTO_IMAGEM"   WHERE "CD_PRODUTO" IN (SELECT "CD_PRODUTO" FROM "PRODUTO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "PRODUTO_VARIACAO" WHERE "CD_PRODUTO" IN (SELECT "CD_PRODUTO" FROM "PRODUTO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "PRODUTO"       WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "CATEGORIA_PRODUTO" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "FORMA_ENTREGA" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "LOJA_VERSAO_VISUAL" WHERE "CD_LOJA" IN (SELECT "CD_LOJA" FROM "LOJA" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa));
                DELETE FROM "LOJA"          WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                DELETE FROM "MODULO_EMPRESA" WHERE "CD_EMPRESA" IN (SELECT id FROM limpeza_empresa);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Exclusão de dados: não tem volta
        }
    }
}
