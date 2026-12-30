using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArkaPro.Sales.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CATEGORIA_PRODUTO",
                columns: table => new
                {
                    CD_CATEGORIA_PRODUTO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    NOME = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ENDERECO = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ORDEM = table.Column<int>(type: "integer", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CATEGORIA_PRODUTO", x => x.CD_CATEGORIA_PRODUTO);
                });

            migrationBuilder.CreateTable(
                name: "COMPRADOR",
                columns: table => new
                {
                    CD_COMPRADOR = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    EMAIL = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NOME = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    TELEFONE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    DOCUMENTO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ULTIMO_ENDERECO = table.Column<string>(type: "jsonb", nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ULTIMO_ACESSO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPRADOR", x => x.CD_COMPRADOR);
                });

            migrationBuilder.CreateTable(
                name: "COMPRADOR_CODIGO",
                columns: table => new
                {
                    CD_COMPRADOR_CODIGO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    EMAIL = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HASH_CODIGO = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TENTATIVAS = table.Column<int>(type: "integer", nullable: false),
                    DT_EXPIRACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_USO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPRADOR_CODIGO", x => x.CD_COMPRADOR_CODIGO);
                });

            migrationBuilder.CreateTable(
                name: "FORMA_ENTREGA",
                columns: table => new
                {
                    CD_FORMA_ENTREGA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    TIPO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NOME = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DSC_INSTRUCOES = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PRECO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    GRATIS_ACIMA_DE = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    FAIXAS_CEP = table.Column<string>(type: "jsonb", nullable: false),
                    PRAZO_MINIMO_DIAS = table.Column<int>(type: "integer", nullable: true),
                    PRAZO_MAXIMO_DIAS = table.Column<int>(type: "integer", nullable: true),
                    ORDEM = table.Column<int>(type: "integer", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FORMA_ENTREGA", x => x.CD_FORMA_ENTREGA);
                });

            migrationBuilder.CreateTable(
                name: "LOJA",
                columns: table => new
                {
                    CD_LOJA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_UNIDADE_OPERACIONAL = table.Column<Guid>(type: "uuid", nullable: false),
                    ENDERECO = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NOME = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EMAIL_CONTATO = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TELEFONE_CONTATO = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    WHATSAPP = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    CEP_ORIGEM = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    DSC_ENDERECO_FISICO = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    TEMA = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CONFIG_RASCUNHO = table.Column<string>(type: "jsonb", nullable: false),
                    CONFIG_PUBLICADA = table.Column<string>(type: "jsonb", nullable: false),
                    VERSAO_CONFIG = table.Column<int>(type: "integer", nullable: false),
                    DT_PUBLICACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ULTIMO_NUMERO_PEDIDO = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOJA", x => x.CD_LOJA);
                });

            migrationBuilder.CreateTable(
                name: "MODULO_EMPRESA",
                columns: table => new
                {
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CONSULTA = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MODULO_EMPRESA", x => x.CD_EMPRESA);
                });

            migrationBuilder.CreateTable(
                name: "SAIDA_EVENTO",
                columns: table => new
                {
                    CD_SAIDA_EVENTO = table.Column<Guid>(type: "uuid", nullable: false),
                    TIPO = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_REFERENCIA = table.Column<Guid>(type: "uuid", nullable: false),
                    CONTEUDO = table.Column<string>(type: "jsonb", nullable: false),
                    TENTATIVAS = table.Column<int>(type: "integer", nullable: false),
                    DSC_ULTIMO_ERRO = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DT_PROXIMA_TENTATIVA = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_PROCESSAMENTO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SAIDA_EVENTO", x => x.CD_SAIDA_EVENTO);
                });

            migrationBuilder.CreateTable(
                name: "PRODUTO",
                columns: table => new
                {
                    CD_PRODUTO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_CATEGORIA_PRODUTO = table.Column<Guid>(type: "uuid", nullable: true),
                    NOME = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ENDERECO = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    TIPO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PRECO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    PRECO_DE = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    SKU = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    PESO_GRAMAS = table.Column<int>(type: "integer", nullable: true),
                    ALTURA_CM = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    LARGURA_CM = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    COMPRIMENTO_CM = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    CONTROLA_ESTOQUE = table.Column<bool>(type: "boolean", nullable: false),
                    DESTAQUE = table.Column<bool>(type: "boolean", nullable: false),
                    NOME_OPCAO = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRODUTO", x => x.CD_PRODUTO);
                    table.ForeignKey(
                        name: "FK_PRODUTO_CD_CATEGORIA_PRODUTO",
                        column: x => x.CD_CATEGORIA_PRODUTO,
                        principalTable: "CATEGORIA_PRODUTO",
                        principalColumn: "CD_CATEGORIA_PRODUTO",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "COMPRADOR_SESSAO",
                columns: table => new
                {
                    CD_COMPRADOR_SESSAO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_COMPRADOR = table.Column<Guid>(type: "uuid", nullable: false),
                    HASH_TOKEN = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DT_EXPIRACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_REVOGACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPRADOR_SESSAO", x => x.CD_COMPRADOR_SESSAO);
                    table.ForeignKey(
                        name: "FK_COMPRADOR_SESSAO_CD_COMPRADOR",
                        column: x => x.CD_COMPRADOR,
                        principalTable: "COMPRADOR",
                        principalColumn: "CD_COMPRADOR",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LOJA_VERSAO_VISUAL",
                columns: table => new
                {
                    CD_LOJA_VERSAO_VISUAL = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_LOJA = table.Column<Guid>(type: "uuid", nullable: false),
                    NUMERO = table.Column<int>(type: "integer", nullable: false),
                    TEMA = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CONFIG = table.Column<string>(type: "jsonb", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOJA_VERSAO_VISUAL", x => x.CD_LOJA_VERSAO_VISUAL);
                    table.ForeignKey(
                        name: "FK_LOJA_VERSAO_VISUAL_CD_LOJA",
                        column: x => x.CD_LOJA,
                        principalTable: "LOJA",
                        principalColumn: "CD_LOJA",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PEDIDO",
                columns: table => new
                {
                    CD_PEDIDO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_LOJA = table.Column<Guid>(type: "uuid", nullable: false),
                    NUMERO = table.Column<int>(type: "integer", nullable: false),
                    CD_COMPRADOR = table.Column<Guid>(type: "uuid", nullable: true),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NOME_CLIENTE = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    EMAIL_CLIENTE = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TELEFONE_CLIENTE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    DOCUMENTO_CLIENTE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CD_FORMA_ENTREGA = table.Column<Guid>(type: "uuid", nullable: true),
                    TIPO_ENTREGA = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    NOME_ENTREGA = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    VALOR_FRETE = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ENTREGA_CEP = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    ENTREGA_LOGRADOURO = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ENTREGA_NUMERO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ENTREGA_COMPLEMENTO = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ENTREGA_BAIRRO = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ENTREGA_CIDADE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ENTREGA_UF = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    VALOR_SUBTOTAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VALOR_DESCONTO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VALOR_TOTAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    DSC_OBSERVACAO = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CD_COBRANCA = table.Column<Guid>(type: "uuid", nullable: true),
                    URL_PAGAMENTO = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FORMA_PAGAMENTO = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PARCELAS = table.Column<int>(type: "integer", nullable: true),
                    DT_EXPIRACAO_PAGAMENTO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DT_PAGAMENTO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CODIGO_RASTREIO = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    URL_RASTREIO = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DT_ENVIO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DT_ENTREGA = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DT_CANCELAMENTO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DSC_MOTIVO_CANCELAMENTO = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PEDIDO", x => x.CD_PEDIDO);
                    table.ForeignKey(
                        name: "FK_PEDIDO_CD_COMPRADOR",
                        column: x => x.CD_COMPRADOR,
                        principalTable: "COMPRADOR",
                        principalColumn: "CD_COMPRADOR",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PEDIDO_CD_LOJA",
                        column: x => x.CD_LOJA,
                        principalTable: "LOJA",
                        principalColumn: "CD_LOJA",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRODUTO_IMAGEM",
                columns: table => new
                {
                    CD_PRODUTO_IMAGEM = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PRODUTO = table.Column<Guid>(type: "uuid", nullable: false),
                    CHAVE_ARQUIVO = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DSC_ALTERNATIVO = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ORDEM = table.Column<int>(type: "integer", nullable: false),
                    LARGURA = table.Column<int>(type: "integer", nullable: false),
                    ALTURA = table.Column<int>(type: "integer", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRODUTO_IMAGEM", x => x.CD_PRODUTO_IMAGEM);
                    table.ForeignKey(
                        name: "FK_PRODUTO_IMAGEM_CD_PRODUTO",
                        column: x => x.CD_PRODUTO,
                        principalTable: "PRODUTO",
                        principalColumn: "CD_PRODUTO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PRODUTO_VARIACAO",
                columns: table => new
                {
                    CD_PRODUTO_VARIACAO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PRODUTO = table.Column<Guid>(type: "uuid", nullable: false),
                    NOME = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SKU = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    PRECO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    PRECO_DE = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    ORDEM = table.Column<int>(type: "integer", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRODUTO_VARIACAO", x => x.CD_PRODUTO_VARIACAO);
                    table.ForeignKey(
                        name: "FK_PRODUTO_VARIACAO_CD_PRODUTO",
                        column: x => x.CD_PRODUTO,
                        principalTable: "PRODUTO",
                        principalColumn: "CD_PRODUTO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PEDIDO_EVENTO",
                columns: table => new
                {
                    CD_PEDIDO_EVENTO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PEDIDO = table.Column<Guid>(type: "uuid", nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DSC_OBSERVACAO = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CD_USUARIO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PEDIDO_EVENTO", x => x.CD_PEDIDO_EVENTO);
                    table.ForeignKey(
                        name: "FK_PEDIDO_EVENTO_CD_PEDIDO",
                        column: x => x.CD_PEDIDO,
                        principalTable: "PEDIDO",
                        principalColumn: "CD_PEDIDO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PEDIDO_ITEM",
                columns: table => new
                {
                    CD_PEDIDO_ITEM = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PEDIDO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PRODUTO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_PRODUTO_VARIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    NOME = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    NOME_VARIACAO = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SKU = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CHAVE_IMAGEM = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    VALOR_UNITARIO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    QUANTIDADE = table.Column<int>(type: "integer", nullable: false),
                    VALOR_TOTAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PEDIDO_ITEM", x => x.CD_PEDIDO_ITEM);
                    table.ForeignKey(
                        name: "FK_PEDIDO_ITEM_CD_PEDIDO",
                        column: x => x.CD_PEDIDO,
                        principalTable: "PEDIDO",
                        principalColumn: "CD_PEDIDO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UK_CATEGORIA_PRODUTO_EMPRESA_ENDERECO",
                table: "CATEGORIA_PRODUTO",
                columns: new[] { "CD_EMPRESA", "ENDERECO" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UK_COMPRADOR_EMPRESA_EMAIL",
                table: "COMPRADOR",
                columns: new[] { "CD_EMPRESA", "EMAIL" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_COMPRADOR_CODIGO_EMPRESA_EMAIL_DT_CRIACAO",
                table: "COMPRADOR_CODIGO",
                columns: new[] { "CD_EMPRESA", "EMAIL", "DT_CRIACAO" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPRADOR_SESSAO_COMPRADOR",
                table: "COMPRADOR_SESSAO",
                column: "CD_COMPRADOR");

            migrationBuilder.CreateIndex(
                name: "UK_COMPRADOR_SESSAO_HASH_TOKEN",
                table: "COMPRADOR_SESSAO",
                column: "HASH_TOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FORMA_ENTREGA_EMPRESA",
                table: "FORMA_ENTREGA",
                column: "CD_EMPRESA");

            migrationBuilder.CreateIndex(
                name: "UK_LOJA_EMPRESA",
                table: "LOJA",
                column: "CD_EMPRESA",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UK_LOJA_ENDERECO",
                table: "LOJA",
                column: "ENDERECO",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UK_LOJA_VERSAO_VISUAL_LOJA_NUMERO",
                table: "LOJA_VERSAO_VISUAL",
                columns: new[] { "CD_LOJA", "NUMERO" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_COMPRADOR",
                table: "PEDIDO",
                column: "CD_COMPRADOR");

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_EMPRESA_STATUS_DT_CRIACAO",
                table: "PEDIDO",
                columns: new[] { "CD_EMPRESA", "STATUS", "DT_CRIACAO" });

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_LOJA_EMAIL_CLIENTE",
                table: "PEDIDO",
                columns: new[] { "CD_LOJA", "EMAIL_CLIENTE" });

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_STATUS_DT_EXPIRACAO_PAGAMENTO",
                table: "PEDIDO",
                columns: new[] { "STATUS", "DT_EXPIRACAO_PAGAMENTO" });

            migrationBuilder.CreateIndex(
                name: "UK_PEDIDO_COBRANCA",
                table: "PEDIDO",
                column: "CD_COBRANCA",
                unique: true,
                filter: "\"CD_COBRANCA\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UK_PEDIDO_EMPRESA_NUMERO",
                table: "PEDIDO",
                columns: new[] { "CD_EMPRESA", "NUMERO" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_EVENTO_PEDIDO",
                table: "PEDIDO_EVENTO",
                column: "CD_PEDIDO");

            migrationBuilder.CreateIndex(
                name: "IX_PEDIDO_ITEM_PEDIDO",
                table: "PEDIDO_ITEM",
                column: "CD_PEDIDO");

            migrationBuilder.CreateIndex(
                name: "IX_PRODUTO_CATEGORIA_PRODUTO",
                table: "PRODUTO",
                column: "CD_CATEGORIA_PRODUTO");

            migrationBuilder.CreateIndex(
                name: "IX_PRODUTO_EMPRESA_STATUS_CATEGORIA_PRODUTO",
                table: "PRODUTO",
                columns: new[] { "CD_EMPRESA", "STATUS", "CD_CATEGORIA_PRODUTO" });

            migrationBuilder.CreateIndex(
                name: "UK_PRODUTO_EMPRESA_ENDERECO",
                table: "PRODUTO",
                columns: new[] { "CD_EMPRESA", "ENDERECO" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PRODUTO_IMAGEM_PRODUTO",
                table: "PRODUTO_IMAGEM",
                column: "CD_PRODUTO");

            migrationBuilder.CreateIndex(
                name: "IX_PRODUTO_VARIACAO_PRODUTO",
                table: "PRODUTO_VARIACAO",
                column: "CD_PRODUTO");

            migrationBuilder.CreateIndex(
                name: "IX_SAIDA_EVENTO_DT_PROCESSAMENTO_DT_PROXIMA_TENTATIVA",
                table: "SAIDA_EVENTO",
                columns: new[] { "DT_PROCESSAMENTO", "DT_PROXIMA_TENTATIVA" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "COMPRADOR_CODIGO");

            migrationBuilder.DropTable(
                name: "COMPRADOR_SESSAO");

            migrationBuilder.DropTable(
                name: "FORMA_ENTREGA");

            migrationBuilder.DropTable(
                name: "LOJA_VERSAO_VISUAL");

            migrationBuilder.DropTable(
                name: "MODULO_EMPRESA");

            migrationBuilder.DropTable(
                name: "PEDIDO_EVENTO");

            migrationBuilder.DropTable(
                name: "PEDIDO_ITEM");

            migrationBuilder.DropTable(
                name: "PRODUTO_IMAGEM");

            migrationBuilder.DropTable(
                name: "PRODUTO_VARIACAO");

            migrationBuilder.DropTable(
                name: "SAIDA_EVENTO");

            migrationBuilder.DropTable(
                name: "PEDIDO");

            migrationBuilder.DropTable(
                name: "PRODUTO");

            migrationBuilder.DropTable(
                name: "COMPRADOR");

            migrationBuilder.DropTable(
                name: "LOJA");

            migrationBuilder.DropTable(
                name: "CATEGORIA_PRODUTO");
        }
    }
}
