using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Infrastructure.Persistence;

/// <summary>Banco próprio das Vendas (ARKAPRO_SALES). Nenhum outro componente acessa.</summary>
public class SalesDbContext : DbContext, ISalesDbContext
{
    public SalesDbContext(DbContextOptions<SalesDbContext> options) : base(options) { }

    public DbSet<Store> Stores => Set<Store>();
    public DbSet<StoreConfigVersion> StoreConfigVersions => Set<StoreConfigVersion>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ShippingMethod> ShippingMethods => Set<ShippingMethod>();
    public DbSet<Buyer> Buyers => Set<Buyer>();
    public DbSet<BuyerLoginCode> BuyerLoginCodes => Set<BuyerLoginCode>();
    public DbSet<BuyerSession> BuyerSessions => Set<BuyerSession>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderEvent> OrderEvents => Set<OrderEvent>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<ModuleState> ModuleStates => Set<ModuleState>();

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null) return await work(cancellationToken);
        var strategy = Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async ct =>
        {
            if (attempt++ > 0) ChangeTracker.Clear();   // nova tentativa começa do zero
            await using var tx = await Database.BeginTransactionAsync(ct);
            var result = await work(ct);
            await tx.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesDbContext).Assembly);
        // Ids criados no domínio (Guid.NewGuid): item novo num pedido existente entra como INSERT
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var key in entity.FindPrimaryKey()!.Properties.Where(p => p.ClrType == typeof(Guid)))
                key.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        // Nomes pt-BR por último: as configurações definem estrutura, aqui só os nomes
        DatabaseNames.Apply(modelBuilder);
    }
}
