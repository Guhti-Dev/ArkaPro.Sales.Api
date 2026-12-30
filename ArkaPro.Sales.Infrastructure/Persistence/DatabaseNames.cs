using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Infrastructure.Persistence;

/// <summary>
/// Mapa único entidade (inglês, API) → banco (pt-BR, MAIÚSCULAS), no mesmo padrão do
/// arkapro-api e dos outros serviços: CD_ identificador, DSC_ texto descritivo, DT_ data.
/// Toda entidade e propriedade mapeada pelo EF PRECISA estar aqui, senão a API não sobe.
/// </summary>
public static class DatabaseNames
{
    private static readonly Dictionary<string, string> Audit = new()
    {
        ["CreatedAt"]       = "DT_CRIACAO",
        ["CreatedByUserId"] = "CD_USUARIO_CRIACAO",
        ["UpdatedAt"]       = "DT_ATUALIZACAO",
        ["UpdatedByUserId"] = "CD_USUARIO_ATUALIZACAO",
        ["BusinessId"]      = "CD_EMPRESA",
        ["OperationalUnitId"] = "CD_UNIDADE_OPERACIONAL",
        ["ClientId"]        = "CD_CLIENTE",
    };

    private static readonly Dictionary<Type, (string Table, Dictionary<string, string> Columns)> Map = new()
    {
        [typeof(Store)] = ("LOJA", new()
        {
            ["Id"]              = "CD_LOJA",
            ["Slug"]            = "ENDERECO",
            ["Name"]            = "NOME",
            ["Status"]          = "STATUS",
            ["ContactEmail"]    = "EMAIL_CONTATO",
            ["ContactPhone"]    = "TELEFONE_CONTATO",
            ["WhatsApp"]        = "WHATSAPP",
            ["OriginZip"]       = "CEP_ORIGEM",
            ["Address"]         = "DSC_ENDERECO_FISICO",
            ["ThemeKey"]        = "TEMA",
            ["DraftConfig"]     = "CONFIG_RASCUNHO",
            ["PublishedConfig"] = "CONFIG_PUBLICADA",
            ["ConfigVersion"]   = "VERSAO_CONFIG",
            ["PublishedAt"]     = "DT_PUBLICACAO",
            ["LastOrderNumber"] = "ULTIMO_NUMERO_PEDIDO",
            ["Version"]         = "xmin",
        }),
        [typeof(StoreConfigVersion)] = ("LOJA_VERSAO_VISUAL", new()
        {
            ["Id"]       = "CD_LOJA_VERSAO_VISUAL",
            ["StoreId"]  = "CD_LOJA",
            ["Number"]   = "NUMERO",
            ["ThemeKey"] = "TEMA",
            ["Config"]   = "CONFIG",
        }),
        [typeof(Category)] = ("CATEGORIA_PRODUTO", new()
        {
            ["Id"]          = "CD_CATEGORIA_PRODUTO",
            ["Name"]        = "NOME",
            ["Slug"]        = "ENDERECO",
            ["Description"] = "DSC_DESCRICAO",
            ["SortOrder"]   = "ORDEM",
            ["IsActive"]    = "ATIVO",
        }),
        [typeof(Product)] = ("PRODUTO", new()
        {
            ["Id"]             = "CD_PRODUTO",
            ["CategoryId"]     = "CD_CATEGORIA_PRODUTO",
            ["Name"]           = "NOME",
            ["Slug"]           = "ENDERECO",
            ["Description"]    = "DSC_DESCRICAO",
            ["Kind"]           = "TIPO",
            ["Status"]         = "STATUS",
            ["Price"]          = "PRECO",
            ["CompareAtPrice"] = "PRECO_DE",
            ["Sku"]            = "SKU",
            ["WeightGrams"]    = "PESO_GRAMAS",
            ["HeightCm"]       = "ALTURA_CM",
            ["WidthCm"]        = "LARGURA_CM",
            ["LengthCm"]       = "COMPRIMENTO_CM",
            ["TrackStock"]     = "CONTROLA_ESTOQUE",
            ["Featured"]       = "DESTAQUE",
            ["OptionName"]     = "NOME_OPCAO",
        }),
        [typeof(ProductVariant)] = ("PRODUTO_VARIACAO", new()
        {
            ["Id"]             = "CD_PRODUTO_VARIACAO",
            ["ProductId"]      = "CD_PRODUTO",
            ["Name"]           = "NOME",
            ["Sku"]            = "SKU",
            ["Price"]          = "PRECO",
            ["CompareAtPrice"] = "PRECO_DE",
            ["SortOrder"]      = "ORDEM",
            ["IsActive"]       = "ATIVO",
        }),
        [typeof(ProductImage)] = ("PRODUTO_IMAGEM", new()
        {
            ["Id"]         = "CD_PRODUTO_IMAGEM",
            ["ProductId"]  = "CD_PRODUTO",
            ["StorageKey"] = "CHAVE_ARQUIVO",
            ["Alt"]        = "DSC_ALTERNATIVO",
            ["SortOrder"]  = "ORDEM",
            ["Width"]      = "LARGURA",
            ["Height"]     = "ALTURA",
        }),
        [typeof(ShippingMethod)] = ("FORMA_ENTREGA", new()
        {
            ["Id"]           = "CD_FORMA_ENTREGA",
            ["Kind"]         = "TIPO",
            ["Name"]         = "NOME",
            ["Instructions"] = "DSC_INSTRUCOES",
            ["Price"]        = "PRECO",
            ["FreeAbove"]    = "GRATIS_ACIMA_DE",
            ["ZipRanges"]    = "FAIXAS_CEP",
            ["MinDays"]      = "PRAZO_MINIMO_DIAS",
            ["MaxDays"]      = "PRAZO_MAXIMO_DIAS",
            ["SortOrder"]    = "ORDEM",
            ["IsActive"]     = "ATIVO",
        }),
        [typeof(Buyer)] = ("COMPRADOR", new()
        {
            ["Id"]          = "CD_COMPRADOR",
            ["Email"]       = "EMAIL",
            ["Name"]        = "NOME",
            ["Phone"]       = "TELEFONE",
            ["Document"]    = "DOCUMENTO",
            ["LastAddress"] = "ULTIMO_ENDERECO",
            ["LastLoginAt"] = "DT_ULTIMO_ACESSO",
        }),
        [typeof(BuyerLoginCode)] = ("COMPRADOR_CODIGO", new()
        {
            ["Id"]        = "CD_COMPRADOR_CODIGO",
            ["Email"]     = "EMAIL",
            ["CodeHash"]  = "HASH_CODIGO",
            ["Attempts"]  = "TENTATIVAS",
            ["ExpiresAt"] = "DT_EXPIRACAO",
            ["UsedAt"]    = "DT_USO",
        }),
        [typeof(BuyerSession)] = ("COMPRADOR_SESSAO", new()
        {
            ["Id"]        = "CD_COMPRADOR_SESSAO",
            ["BuyerId"]   = "CD_COMPRADOR",
            ["TokenHash"] = "HASH_TOKEN",
            ["ExpiresAt"] = "DT_EXPIRACAO",
            ["RevokedAt"] = "DT_REVOGACAO",
        }),
        [typeof(Order)] = ("PEDIDO", new()
        {
            ["Id"]               = "CD_PEDIDO",
            ["StoreId"]          = "CD_LOJA",
            ["Number"]           = "NUMERO",
            ["BuyerId"]          = "CD_COMPRADOR",
            ["Status"]           = "STATUS",
            ["CustomerName"]     = "NOME_CLIENTE",
            ["CustomerEmail"]    = "EMAIL_CLIENTE",
            ["CustomerPhone"]    = "TELEFONE_CLIENTE",
            ["CustomerDocument"] = "DOCUMENTO_CLIENTE",
            ["ShippingMethodId"] = "CD_FORMA_ENTREGA",
            ["ShippingKind"]     = "TIPO_ENTREGA",
            ["ShippingName"]     = "NOME_ENTREGA",
            ["ShippingPrice"]    = "VALOR_FRETE",
            ["ShipZip"]          = "ENTREGA_CEP",
            ["ShipStreet"]       = "ENTREGA_LOGRADOURO",
            ["ShipNumber"]       = "ENTREGA_NUMERO",
            ["ShipComplement"]   = "ENTREGA_COMPLEMENTO",
            ["ShipDistrict"]     = "ENTREGA_BAIRRO",
            ["ShipCity"]         = "ENTREGA_CIDADE",
            ["ShipState"]        = "ENTREGA_UF",
            ["Subtotal"]         = "VALOR_SUBTOTAL",
            ["Discount"]         = "VALOR_DESCONTO",
            ["Total"]            = "VALOR_TOTAL",
            ["Notes"]            = "DSC_OBSERVACAO",
            ["PaymentChargeId"]  = "CD_COBRANCA",
            ["CheckoutUrl"]      = "URL_PAGAMENTO",
            ["PaymentMethod"]    = "FORMA_PAGAMENTO",
            ["Installments"]     = "PARCELAS",
            ["PaymentExpiresAt"] = "DT_EXPIRACAO_PAGAMENTO",
            ["PaidAt"]           = "DT_PAGAMENTO",
            ["TrackingCode"]     = "CODIGO_RASTREIO",
            ["TrackingUrl"]      = "URL_RASTREIO",
            ["ShippedAt"]        = "DT_ENVIO",
            ["DeliveredAt"]      = "DT_ENTREGA",
            ["CanceledAt"]       = "DT_CANCELAMENTO",
            ["CancelReason"]     = "DSC_MOTIVO_CANCELAMENTO",
            ["Version"]          = "xmin",
        }),
        [typeof(OrderItem)] = ("PEDIDO_ITEM", new()
        {
            ["Id"]          = "CD_PEDIDO_ITEM",
            ["OrderId"]     = "CD_PEDIDO",
            ["ProductId"]   = "CD_PRODUTO",
            ["VariantId"]   = "CD_PRODUTO_VARIACAO",
            ["Name"]        = "NOME",
            ["VariantName"] = "NOME_VARIACAO",
            ["Sku"]         = "SKU",
            ["ImageKey"]    = "CHAVE_IMAGEM",
            ["UnitPrice"]   = "VALOR_UNITARIO",
            ["Quantity"]    = "QUANTIDADE",
            ["Total"]       = "VALOR_TOTAL",
        }),
        [typeof(OrderEvent)] = ("PEDIDO_EVENTO", new()
        {
            ["Id"]      = "CD_PEDIDO_EVENTO",
            ["OrderId"] = "CD_PEDIDO",
            ["Status"]  = "STATUS",
            ["Note"]    = "DSC_OBSERVACAO",
            ["UserId"]  = "CD_USUARIO",
        }),
        [typeof(OutboxMessage)] = ("SAIDA_EVENTO", new()
        {
            ["Id"]            = "CD_SAIDA_EVENTO",
            ["Type"]          = "TIPO",
            ["AggregateId"]   = "CD_REFERENCIA",
            ["Payload"]       = "CONTEUDO",
            ["Attempts"]      = "TENTATIVAS",
            ["LastError"]     = "DSC_ULTIMO_ERRO",
            ["NextAttemptAt"] = "DT_PROXIMA_TENTATIVA",
            ["ProcessedAt"]   = "DT_PROCESSAMENTO",
        }),
        [typeof(ModuleState)] = ("MODULO_EMPRESA", new()
        {
            ["Enabled"]   = "ATIVO",
            ["CheckedAt"] = "DT_CONSULTA",
        }),
    };

    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            if (!Map.TryGetValue(entity.ClrType, out var names))
                throw new InvalidOperationException($"Entidade '{entity.ClrType.Name}' sem nome de tabela em {nameof(DatabaseNames)}.");

            entity.SetTableName(names.Table);

            foreach (var property in entity.GetProperties())
            {
                if (!names.Columns.TryGetValue(property.Name, out var column) && !Audit.TryGetValue(property.Name, out column))
                    throw new InvalidOperationException($"Propriedade '{entity.ClrType.Name}.{property.Name}' sem nome de coluna em {nameof(DatabaseNames)}.");
                property.SetColumnName(column);
            }
        }

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            foreach (var key in entity.GetKeys().Where(k => k.IsPrimaryKey()))
                key.SetName($"PK_{table}");
            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName($"FK_{table}_{string.Join("_", fk.Properties.Select(p => p.GetColumnName()))}");
            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName($"{(index.IsUnique ? "UK" : "IX")}_{table}_{string.Join("_", IndexColumns(index.Properties.Select(p => p.GetColumnName())))}");

            var tooLong = entity.GetKeys().Select(k => k.GetName())
                .Concat(entity.GetForeignKeys().Select(fk => fk.GetConstraintName()))
                .Concat(entity.GetIndexes().Select(i => i.GetDatabaseName()))
                .Append(table)
                .FirstOrDefault(n => n is not null && n.Length > 63);
            if (tooLong is not null)
                throw new InvalidOperationException($"Nome '{tooLong}' passa de 63 caracteres (limite do PostgreSQL).");
        }
    }

    /// <summary>Nome curto da coluna em índices (limite de 63 caracteres): sem CD_, UNIDADE_OPERACIONAL → UNIDADE.</summary>
    /// <remarks>Se o nome curto repetir outra coluna do índice (ORIGEM e CD_ORIGEM), fica o nome inteiro.</remarks>
    private static IEnumerable<string> IndexColumns(IEnumerable<string> columns)
    {
        var all = columns.ToList();
        foreach (var column in all)
        {
            var shortName = (column.StartsWith("CD_") ? column[3..] : column).Replace("UNIDADE_OPERACIONAL", "UNIDADE");
            yield return shortName != column && all.Contains(shortName) ? column : shortName;
        }
    }
}
