using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArkaPro.Sales.Infrastructure.Persistence;

internal static class ColumnTypes
{
    /// <summary>Valores em reais com 2 casas (até 9.999.999.999,99).</summary>
    public static PropertyBuilder<decimal> AsMoney(this PropertyBuilder<decimal> p) => p.HasPrecision(12, 2);
    public static PropertyBuilder<decimal?> AsMoney(this PropertyBuilder<decimal?> p) => p.HasPrecision(12, 2);
}

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.Slug).IsRequired().HasMaxLength(Store.SlugMaxLength);
        b.Property(s => s.Name).IsRequired().HasMaxLength(Store.NameMaxLength);
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.ContactEmail).HasMaxLength(200);
        b.Property(s => s.ContactPhone).HasMaxLength(30);
        b.Property(s => s.WhatsApp).HasMaxLength(30);
        b.Property(s => s.OriginZip).HasMaxLength(8);
        b.Property(s => s.Address).HasMaxLength(300);
        b.Property(s => s.ThemeKey).IsRequired().HasMaxLength(40);
        b.Property(s => s.DraftConfig).IsRequired().HasColumnType("jsonb");
        b.Property(s => s.PublishedConfig).IsRequired().HasColumnType("jsonb");
        b.Property(s => s.Version).IsRowVersion();   // xmin do Postgres
        b.HasIndex(s => s.Slug).IsUnique();
        b.HasIndex(s => s.BusinessId).IsUnique();     // uma loja por empresa na Fase 1
    }
}

public class StoreConfigVersionConfiguration : IEntityTypeConfiguration<StoreConfigVersion>
{
    public void Configure(EntityTypeBuilder<StoreConfigVersion> b)
    {
        b.HasKey(v => v.Id);
        b.Property(v => v.ThemeKey).IsRequired().HasMaxLength(40);
        b.Property(v => v.Config).IsRequired().HasColumnType("jsonb");
        b.HasOne<Store>().WithMany().HasForeignKey(v => v.StoreId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(v => new { v.StoreId, v.Number }).IsUnique();
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Name).IsRequired().HasMaxLength(Category.NameMaxLength);
        b.Property(c => c.Slug).IsRequired().HasMaxLength(100);
        b.Property(c => c.Description).HasMaxLength(500);
        b.HasIndex(c => new { c.BusinessId, c.Slug }).IsUnique();
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.HasKey(p => p.Id);
        b.Property(p => p.Name).IsRequired().HasMaxLength(Product.NameMaxLength);
        b.Property(p => p.Slug).IsRequired().HasMaxLength(120);
        b.Property(p => p.Description).HasMaxLength(Product.DescriptionMaxLength);
        b.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Price).AsMoney();
        b.Property(p => p.CompareAtPrice).AsMoney();
        b.Property(p => p.Sku).HasMaxLength(60);
        b.Property(p => p.HeightCm).HasPrecision(8, 2);
        b.Property(p => p.WidthCm).HasPrecision(8, 2);
        b.Property(p => p.LengthCm).HasPrecision(8, 2);
        b.Property(p => p.OptionName).HasMaxLength(40);
        b.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(p => p.Variants).WithOne().HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(p => new { p.BusinessId, p.Slug }).IsUnique();
        b.HasIndex(p => new { p.BusinessId, p.Status, p.CategoryId });
    }
}

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> b)
    {
        b.HasKey(v => v.Id);
        b.Property(v => v.Name).IsRequired().HasMaxLength(80);
        b.Property(v => v.Sku).HasMaxLength(60);
        b.Property(v => v.Price).AsMoney();
        b.Property(v => v.CompareAtPrice).AsMoney();
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.StorageKey).IsRequired().HasMaxLength(300);
        b.Property(i => i.Alt).HasMaxLength(200);
    }
}

public class ShippingMethodConfiguration : IEntityTypeConfiguration<ShippingMethod>
{
    public void Configure(EntityTypeBuilder<ShippingMethod> b)
    {
        b.HasKey(m => m.Id);
        b.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.Name).IsRequired().HasMaxLength(80);
        b.Property(m => m.Instructions).HasMaxLength(500);
        b.Property(m => m.Price).AsMoney();
        b.Property(m => m.FreeAbove).AsMoney();
        b.Property(m => m.ZipRanges).IsRequired().HasColumnType("jsonb");
        b.HasIndex(m => m.BusinessId);
    }
}

public class BuyerConfiguration : IEntityTypeConfiguration<Buyer>
{
    public void Configure(EntityTypeBuilder<Buyer> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Email).IsRequired().HasMaxLength(200);
        b.Property(x => x.Name).HasMaxLength(120);
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.Document).HasMaxLength(20);
        b.Property(x => x.LastAddress).HasColumnType("jsonb");
        b.HasIndex(x => new { x.BusinessId, x.Email }).IsUnique();
    }
}

public class BuyerLoginCodeConfiguration : IEntityTypeConfiguration<BuyerLoginCode>
{
    public void Configure(EntityTypeBuilder<BuyerLoginCode> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Email).IsRequired().HasMaxLength(200);
        b.Property(x => x.CodeHash).IsRequired().HasMaxLength(64);
        b.HasIndex(x => new { x.BusinessId, x.Email, x.CreatedAt });
    }
}

public class BuyerSessionConfiguration : IEntityTypeConfiguration<BuyerSession>
{
    public void Configure(EntityTypeBuilder<BuyerSession> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
        b.HasOne(x => x.Buyer).WithMany().HasForeignKey(x => x.BuyerId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.TokenHash).IsUnique();
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.HasKey(o => o.Id);
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(o => o.CustomerName).IsRequired().HasMaxLength(120);
        b.Property(o => o.CustomerEmail).IsRequired().HasMaxLength(200);
        b.Property(o => o.CustomerPhone).HasMaxLength(20);
        b.Property(o => o.CustomerDocument).HasMaxLength(20);
        b.Property(o => o.ShippingKind).HasConversion<string>().HasMaxLength(20);
        b.Property(o => o.ShippingName).HasMaxLength(80);
        b.Property(o => o.ShippingPrice).AsMoney();
        b.Property(o => o.ShipZip).HasMaxLength(8);
        b.Property(o => o.ShipStreet).HasMaxLength(200);
        b.Property(o => o.ShipNumber).HasMaxLength(20);
        b.Property(o => o.ShipComplement).HasMaxLength(100);
        b.Property(o => o.ShipDistrict).HasMaxLength(100);
        b.Property(o => o.ShipCity).HasMaxLength(100);
        b.Property(o => o.ShipState).HasMaxLength(2);
        b.Property(o => o.Subtotal).AsMoney();
        b.Property(o => o.Discount).AsMoney();
        b.Property(o => o.Total).AsMoney();
        b.Property(o => o.Notes).HasMaxLength(1000);
        b.Property(o => o.CheckoutUrl).HasMaxLength(1000);
        b.Property(o => o.PaymentMethod).HasMaxLength(40);
        b.Property(o => o.TrackingCode).HasMaxLength(60);
        b.Property(o => o.TrackingUrl).HasMaxLength(500);
        b.Property(o => o.CancelReason).HasMaxLength(500);
        b.Property(o => o.Version).IsRowVersion();
        b.HasOne<Store>().WithMany().HasForeignKey(o => o.StoreId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Buyer>().WithMany().HasForeignKey(o => o.BuyerId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(o => o.Events).WithOne().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(o => new { o.BusinessId, o.Number }).IsUnique();
        b.HasIndex(o => new { o.BusinessId, o.Status, o.CreatedAt });
        b.HasIndex(o => o.PaymentChargeId).IsUnique().HasFilter("\"CD_COBRANCA\" IS NOT NULL");
        b.HasIndex(o => new { o.StoreId, o.CustomerEmail });
        b.HasIndex(o => new { o.Status, o.PaymentExpiresAt });
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.Name).IsRequired().HasMaxLength(160);
        b.Property(i => i.VariantName).HasMaxLength(80);
        b.Property(i => i.Sku).HasMaxLength(60);
        b.Property(i => i.ImageKey).HasMaxLength(300);
        b.Property(i => i.UnitPrice).AsMoney();
        b.Property(i => i.Total).AsMoney();
    }
}

public class OrderEventConfiguration : IEntityTypeConfiguration<OrderEvent>
{
    public void Configure(EntityTypeBuilder<OrderEvent> b)
    {
        b.HasKey(e => e.Id);
        b.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(e => e.Note).HasMaxLength(500);
    }
}

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.HasKey(m => m.Id);
        b.Property(m => m.Type).IsRequired().HasMaxLength(40);
        b.Property(m => m.Payload).IsRequired().HasColumnType("jsonb");
        b.Property(m => m.LastError).HasMaxLength(1000);
        b.HasIndex(m => new { m.ProcessedAt, m.NextAttemptAt });
    }
}

public class ModuleStateConfiguration : IEntityTypeConfiguration<ModuleState>
{
    public void Configure(EntityTypeBuilder<ModuleState> b) => b.HasKey(m => m.BusinessId);
}
