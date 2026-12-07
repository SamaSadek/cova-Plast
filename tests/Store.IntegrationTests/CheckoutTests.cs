using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Store.Web.Data;
using Store.Web.Features.Cart;
using Store.Web.Features.Catalog;
using Store.Web.Features.Checkout;
using Store.Web.Features.Content;
using Store.Web.Features.Orders;
using Store.Web.Features.Shipping;
using Xunit;

namespace Store.IntegrationTests;

public sealed class CheckoutTests
{
    [Fact]
    public void DeliveryInputRejectsAnInvalidContactAndNonEgyptianAddress()
    {
        var input = new CheckoutInput { Name = "Test Person", Email = "invalid", Phone = "111",
            Address = "Test street, unit 1", Governorate = "Test", City = "Test", Country = "US" };
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        Assert.False(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input, new(input), results, true));
        Assert.Equal(3, results.Count);
    }

    [Fact]
    public void QuoteUsesIntegerMinorUnits()
    {
        var quote = new Quote(10000, [new(1, "TEST", "Test", "اختبار", 30000, 2)]);
        Assert.Equal(60000L, quote.Subtotal);
        Assert.Equal(70000L, quote.Total);
    }

    [PostgresFact]
    public async Task ConcurrentOrdersCannotOversellAndRetryReturnsOriginalOrder()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("STORE_TEST_POSTGRES"))
        {
            SearchPath = "test_" + Guid.NewGuid().ToString("N")
        };
        await using var raw = new NpgsqlConnection(connection.ConnectionString);
        await raw.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE SCHEMA {connection.SearchPath}", raw);
        await create.ExecuteNonQueryAsync();
        try
        {
            var options = new DbContextOptionsBuilder<StoreDb>().UseNpgsql(connection.ConnectionString).Options;
            await using var setup = new StoreDb(options);
            await setup.Database.MigrateAsync();
            var content = new ContentService(setup);
            Assert.Null((await content.ReadAsync(true, default)).PublicEmail);
            var testCopy = await content.ReadAsync(false, default);
            testCopy.PublicEmail = "store@example.invalid";
            await content.SaveAsync(testCopy, publish: false, "test-staff", default);
            Assert.Null((await content.ReadAsync(true, default)).PublicEmail);
            await content.SaveAsync(await content.ReadAsync(false, default), publish: true, "test-staff", default);
            Assert.Equal("store@example.invalid", (await content.ReadAsync(true, default)).PublicEmail);
            var variant = new ProductVariant
            {
                Sku = "TEST", Price = 650000, OnHand = 1, Active = true,
                Product = new Product { Name = "Test product", Slug = "test", Published = true, Category = new() { Name = "Test" } }
            };
            setup.Add(variant);
            var owners = new[] { Guid.NewGuid(), Guid.NewGuid() };
            foreach (var owner in owners)
                setup.Carts.Add(new() { Id = owner, ExpiresAt = DateTimeOffset.UtcNow.AddDays(1), Items = [new() { Variant = variant, Quantity = 1 }] });
            await setup.SaveChangesAsync();

            var input = new CheckoutInput
            {
                Name = "Test Person", Phone = "01000000000", Email = "test@example.invalid",
                Address = "Test street, unit 1", Governorate = "Aswan", City = "Test village"
            };
            var protection = new EphemeralDataProtectionProvider();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Store:CashOnDelivery"] = "true",
                ["Store:OrderTokenKey"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            }).Build();
            CheckoutService Service(StoreDb db) => new(db, new CartService(db, protection), protection, configuration);
            var claims = new List<string>();
            foreach (var owner in owners)
            {
                var quote = Assert.IsType<Quote>(await Service(setup).QuoteAsync(owner, input, default));
                Assert.Equal(10000L, quote.ShippingFee);
                claims.Add(Service(setup).Confirm(owner, input, quote));
            }

            async Task<Placement> Place(int index)
            {
                await using var db = new StoreDb(options);
                return await Service(db).PlaceAsync(owners[index], input, claims[index], default);
            }

            await setup.Variants.ExecuteUpdateAsync(v => v.SetProperty(x => x.Price, 660000L));
            var stale = await Place(0);
            Assert.Null(stale.Order);
            Assert.Equal(670000L, stale.UpdatedQuote?.Total);
            Assert.Equal(0, await setup.Orders.CountAsync());
            await setup.Variants.ExecuteUpdateAsync(v => v.SetProperty(x => x.Price, 650000L));
            await setup.Variants.ExecuteUpdateAsync(v => v.SetProperty(x => x.Price, 0L));
            Assert.Null(await Service(setup).QuoteAsync(owners[0], input, default));
            Assert.Null((await Place(0)).Order);
            await setup.Variants.ExecuteUpdateAsync(v => v.SetProperty(x => x.Price, 650000L));
            await new StaffShipping(setup).SaveAsync(12500, "test-owner", default);
            var rateChange = await Place(0);
            Assert.Null(rateChange.Order);
            Assert.Equal(12500L, rateChange.UpdatedQuote?.ShippingFee);
            await new StaffShipping(setup).SaveAsync(10000, "test-owner", default);

            var results = await Task.WhenAll(Place(0), Place(1));
            var winner = Array.FindIndex(results, result => result.Order is not null);
            Assert.Single(results, result => result.Order is not null);
            var original = Assert.IsType<Order>(results[winner].Order);
            var retry = await Place(winner);
            Assert.Equal(original.Id, retry.Order?.Id);
            Assert.Equal(results[winner].AccessToken, retry.AccessToken);
            Assert.Equal(660000, original.Total);
            Assert.Equal(1, await setup.Variants.Select(v => v.OnHand).SingleAsync());
            Assert.Equal(1, await setup.Variants.Select(v => v.Reserved).SingleAsync());
            Assert.Equal(1, await setup.Orders.CountAsync());
            Assert.Equal("order.placed", await setup.Outbox.Select(m => m.EventType).SingleAsync());

            await using var staffDb = new StoreDb(options);
            Assert.True(await new StaffOrders(staffDb).TransitionAsync(original.Id, OrderStatus.Cancelled, "test-staff", default));
            await using var retryDb = new StoreDb(options);
            Assert.False(await new StaffOrders(retryDb).TransitionAsync(original.Id, OrderStatus.Cancelled, "test-staff", default));
            Assert.Equal(1, await setup.Variants.Select(v => v.OnHand).SingleAsync());
            Assert.Equal(0, await setup.Variants.Select(v => v.Reserved).SingleAsync());
            Assert.Equal(PaymentStatus.Voided, await setup.Orders.Select(o => o.Payment).SingleAsync());

            var replacement = Assert.IsType<Order>((await Place(1 - winner)).Order);
            foreach (var next in new[] { OrderStatus.Confirmed, OrderStatus.Packed, OrderStatus.Shipped, OrderStatus.Delivered })
            {
                await using var operation = new StoreDb(options);
                Assert.True(await new StaffOrders(operation).TransitionAsync(replacement.Id, next, "test-staff", default));
            }
            Assert.Equal(0, await setup.Variants.Select(v => v.OnHand).SingleAsync());
            Assert.Equal(PaymentStatus.DueOnDelivery, await setup.Orders.Where(o => o.Id == replacement.Id).Select(o => o.Payment).SingleAsync());
            for (var attempt = 0; attempt < 2; attempt++)
            {
                await using var operation = new StoreDb(options);
                Assert.True(await new StaffOrders(operation).CollectCashAsync(replacement.Id, "TEST-CASH", "test-staff", default));
            }
            Assert.Equal(1, await setup.AdminAuditLog.CountAsync(x => x.Action == "Cash collected"));
            Assert.Equal(660000L, await setup.Orders.Where(o => o.Id == replacement.Id).Select(o => o.CashCollectedAmount).SingleAsync());

            await setup.Variants.ExecuteUpdateAsync(v => v.SetProperty(x => x.Price, 0L).SetProperty(x => x.OnHand, 1));
            var previewCart = Guid.NewGuid();
            setup.Carts.Add(new() { Id = previewCart, ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
                Items = [new() { VariantId = variant.Id, Quantity = 1 }] });
            await setup.SaveChangesAsync();
            Assert.Null(await Service(setup).QuoteAsync(previewCart, input, default));
            var preview = new CheckoutService(setup, new CartService(setup, protection, new PreviewOrders(true)), protection, configuration);
            var previewQuote = Assert.IsType<Quote>(await preview.QuoteAsync(previewCart, input, default));
            Assert.Equal(0, previewQuote.Subtotal);
            var testOrder = await preview.PlaceAsync(previewCart, input, preview.Confirm(previewCart, input, previewQuote), default);
            Assert.Equal(10000L, testOrder.Order?.Total);

            await using var catalogDb = new StoreDb(options);
            var staleCart = Guid.NewGuid();
            catalogDb.Carts.Add(new() { Id = staleCart, ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
                Items = [new() { VariantId = variant.Id, Quantity = 1 }] });
            await catalogDb.SaveChangesAsync();
            var staffCatalog = new StaffCatalog(catalogDb);
            Assert.True(await staffCatalog.DeleteAsync(variant.ProductId, "test-staff", default));
            Assert.False(await staffCatalog.DeleteAsync(variant.ProductId, "test-staff", default));
            Assert.False(await staffCatalog.UpdateAsync(variant.Id, 650000, 2, true,
                "Test product", "اختبار", "Description", "وصف", null, null, null, "test-staff", default));
            Assert.Empty(await staffCatalog.ReadAsync(default));
            Assert.Null(await new CatalogService(catalogDb).FindAsync("test", default));
            Assert.Empty((await new CartService(catalogDb, protection).ReadAsync(staleCart, default))!.Items);
            Assert.Equal(1, await catalogDb.AdminAuditLog.CountAsync(x => x.Action == "Delete product"));
            Assert.Equal(1, await catalogDb.Variants.Select(v => v.OnHand).SingleAsync());
            Assert.True(await new StaffOrders(catalogDb).TransitionAsync(testOrder.Order!.Id, OrderStatus.Cancelled, "test-staff", default));
            Assert.Equal(0, await catalogDb.Variants.Select(v => v.Reserved).SingleAsync());
            Assert.Equal(0, await new CartService(catalogDb, protection).CountAsync(staleCart, default));

            var productInput = new CatalogInput { Name = "New Chair!", ArabicName = "كرسي", Description = "Description",
                ArabicDescription = "وصف", Published = true, OptionName = " Charcoal ", ArabicOptionName = "فحمي" };
            await staffCatalog.CreateAsync(productInput, null, "test-staff", default);
            await staffCatalog.CreateAsync(productInput, null, "test-staff", default);
            var newProducts = await staffCatalog.ReadAsync(default);
            Assert.Equal(2, newProducts.Count);
            Assert.Contains(newProducts, v => v.Product.Slug == "new-chair");
            Assert.All(newProducts, v => Assert.StartsWith("new-chair", v.Product.Slug));
            Assert.Equal(2, newProducts.Select(v => v.Sku).Distinct().Count());
            Assert.All(newProducts, v => Assert.Equal("Charcoal", LyneCollection.OptionLabel(v, false)));
            Assert.All(newProducts, v => Assert.Equal("فحمي", LyneCollection.OptionLabel(v, true)));
            Assert.Equal(2, (await new CatalogService(catalogDb).BrowseAsync("charcoal", 1, default)).Count);
            var newVariant = newProducts[0];
            Assert.True(await staffCatalog.UpdateAsync(newVariant.Id, 650000, 2, true,
                "New Chair!", "كرسي", "Description", "وصف", "Matte grey", null, null, "test-staff", default));
            var renamedVariant = (await staffCatalog.ReadAsync(default)).Single(v => v.Id == newVariant.Id);
            Assert.Equal("New Chair! — Matte grey", LyneCollection.ItemName(renamedVariant, false));
        }
        finally
        {
            await using var drop = new NpgsqlCommand($"DROP SCHEMA {connection.SearchPath} CASCADE", raw);
            await drop.ExecuteNonQueryAsync();
        }
    }
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("STORE_TEST_POSTGRES")))
            Skip = "Set STORE_TEST_POSTGRES to a disposable PostgreSQL database.";
    }
}
