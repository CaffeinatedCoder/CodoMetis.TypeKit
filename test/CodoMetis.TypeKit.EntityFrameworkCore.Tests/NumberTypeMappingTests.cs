#if NET11_0_OR_GREATER
using System.Numerics;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

public readonly partial record struct StoredDecimal32 : IValue<Decimal32>;
public readonly partial record struct StoredDecimal64 : IValue<Decimal64>;
public readonly partial record struct StoredDecimal128 : IValue<Decimal128>;
public readonly partial record struct StoredBFloat16 : IValue<BFloat16>;

/// <summary>
/// EF Core 11 maps none of the number types .NET 11 adds, on any provider here, and a value object over one is
/// refused as loudly as the type itself (issue 212, KB-090): the model cannot be built, and the message names the
/// property. Nothing is written in a column of another type. When a provider maps one, this fails, and the value
/// object is then to map as the wrapped type does, as every other.
/// </summary>
public sealed class NumberTypeMappingTests
{
    public sealed class Holder<T> where T : struct
    {
        public int Id { get; set; }

        public T Number { get; set; }
    }

    private sealed class Store<T>(DbContextOptions options) : DbContext(options) where T : struct
    {
        public DbSet<Holder<T>> Holders => Set<Holder<T>>();
    }

    public static TheoryData<string> Providers => ["SQLite", "PostgreSQL", "SQL Server"];

    [Theory]
    [MemberData(nameof(Providers))]
    public void Neither_a_net11_number_type_nor_a_value_object_over_one_is_mapped_and_both_say_so(string provider)
    {
        RefusalOf<Decimal32>(provider).ShouldBe(RefusalOf<StoredDecimal32>(provider).Replace(nameof(StoredDecimal32), nameof(Decimal32)));
        RefusalOf<Decimal64>(provider).ShouldBe(RefusalOf<StoredDecimal64>(provider).Replace(nameof(StoredDecimal64), nameof(Decimal64)));
        RefusalOf<Decimal128>(provider).ShouldBe(RefusalOf<StoredDecimal128>(provider).Replace(nameof(StoredDecimal128), nameof(Decimal128)));
        RefusalOf<BFloat16>(provider).ShouldBe(RefusalOf<StoredBFloat16>(provider).Replace(nameof(StoredBFloat16), nameof(BFloat16)));
    }

    private static string RefusalOf<T>(string provider) where T : struct
    {
        var options = provider switch
        {
            "SQLite" => TestOptions.For().UseSqlite("DataSource=:memory:"),
            "PostgreSQL" => TestOptions.For().UseNpgsql("Host=localhost;Database=none"),
            _ => TestOptions.For().UseSqlServer("Server=none"),
        };

        using var store = new Store<T>(options.UseTypeKit().Options);
        var refusal = Should.Throw<InvalidOperationException>(() => store.Model);

        refusal.Message.ShouldContain($"'Holder<{typeof(T).Name}>.Number' could not be mapped because it is of type '{typeof(T).Name}'", customMessage: provider);
        return refusal.Message;
    }
}
#endif
