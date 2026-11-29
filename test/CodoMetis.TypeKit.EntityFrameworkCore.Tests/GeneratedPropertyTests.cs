using System.Globalization;
using CodoMetis.TypeKit.EntityFrameworkCore.Tests.Variants;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// A value object declared generated that is no key is given a value at <c>Add</c>, and stored, exactly where the
/// wrapped type's property is: never, since EF generates a value only for a key. Stored and read back on SQLite,
/// beside the same entity with a property of the wrapped type.
/// </summary>
/// <remarks>
/// <c>UseTypeKit()</c> puts a generator factory on a value object whose wrapped type's generator is the provider's
/// (a Guid, a string, and on EF Core 11 a ulong and a char), and EF generates for every property with a factory, key
/// or not. So a value object declared <c>ValueGeneratedOnUpdate()</c> was stored with a generated Guid where the plain
/// property is stored empty, and on EF Core 11 with EF's temporary number where the plain one is stored as 0 (#288).
/// An alternate key is the control: there EF generates for both.
/// </remarks>
public sealed class GeneratedPropertyTests
{
    public static TheoryData<string, string> Cases
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var declared in new[] { "on-add", "on-add-with-default", "on-update", "computed", "alternate-key" })
            foreach (var wrapped in new[] { "ulong", "ulong?", "char", "Guid", "Guid?", "string", "int" })
                cases.Add(declared, wrapped);

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void A_generated_value_object_is_given_a_value_where_the_wrapped_type_s_property_is(string declared, string wrapped)
    {
        var (valueObject, plain) = wrapped switch
        {
            "ulong"  => (Observe<WrapsUInt64>(declared, "7"), Observe<ulong>(declared, "7")),
            "ulong?" => (Observe<WrapsUInt64?>(declared, "7"), Observe<ulong?>(declared, "7")),
            "char"   => (Observe<WrapsChar>(declared, "'x'"), Observe<char>(declared, "'x'")),
            "Guid"   => (Observe<WrapsGuid>(declared, "'11111111-1111-1111-1111-111111111111'"), Observe<Guid>(declared, "'11111111-1111-1111-1111-111111111111'")),
            "Guid?"  => (Observe<WrapsGuid?>(declared, "'11111111-1111-1111-1111-111111111111'"), Observe<Guid?>(declared, "'11111111-1111-1111-1111-111111111111'")),
            // A string property of an entity is nullable where its type argument is not annotated, so the value object is too.
            "string" => (Observe<Tag?>(declared, "'s'"), Observe<string>(declared, "'s'")),
            "int"    => (Observe<WrapsInt32>(declared, "7"), Observe<int>(declared, "7")),
            _        => throw new ArgumentOutOfRangeException(nameof(wrapped), wrapped, null),
        };

        valueObject.ShouldBe(plain, $"{wrapped} declared {declared}");

        // The control: where EF generates for the wrapped type, a key, it generates for the value object too.
        if (declared == "alternate-key" && wrapped is "Guid" or "ulong") plain.GeneratedAtAdd.ShouldBeTrue($"{wrapped} declared {declared}");
        if (declared != "alternate-key") plain.GeneratedAtAdd.ShouldBeFalse($"{wrapped} declared {declared}");
    }

    /// <summary>What EF did with the property: at <c>Add</c>, and at <c>SaveChanges</c>, as text of the stored column.</summary>
    private sealed record Observation(bool GeneratedAtAdd, bool TemporaryAtAdd, string Saved);

    // A context type for each declaration, so that each has a model of its own without a service of the test's:
    // one more internal service provider for each would reach the count EF warns at (KeyGenerationTests' fail on it).
    private static Observation Observe<T>(string declared, string sql) => declared switch
    {
        "on-add"              => Observe<T, OnAdd>(sql),
        "on-add-with-default" => Observe<T, OnAddWithDefault>(sql),
        "on-update"           => Observe<T, OnUpdate>(sql),
        "computed"            => Observe<T, Computed>(sql),
        "alternate-key"       => Observe<T, AlternateKey>(sql),
        _                     => throw new ArgumentOutOfRangeException(nameof(declared), declared, null),
    };

    private static Observation Observe<T, TDeclared>(string sql)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var db = new GeneratedPropertyDb<T, TDeclared>(
            new DbContextOptionsBuilder<GeneratedPropertyDb<T, TDeclared>>().UseSqlite(connection).UseTypeKit().Options,
            sql);
        db.Database.EnsureCreated();

        var entry = db.Add(new GeneratedRow<T> { Id = 1 });
        var stamp = entry.Property(row => row.Stamp);
        var generated = stamp.IsTemporary || !Equals(stamp.CurrentValue, default(T));
        var temporary = stamp.IsTemporary;

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException refused)
        {
            return new Observation(generated, temporary, "refused: " + (refused.InnerException ?? refused).Message);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """SELECT CAST("Stamp" AS TEXT) FROM "Rows" """;
        var stored = command.ExecuteScalar();

        // A value EF made up is its own each time: that one was stored is what the two are compared by.
        return new Observation(generated, temporary, generated && !temporary ? "stored: a generated value" : "stored: " + Convert.ToString(stored is DBNull ? "NULL" : stored, CultureInfo.InvariantCulture));
    }
}

public sealed class OnAdd;

public sealed class OnAddWithDefault;

public sealed class OnUpdate;

public sealed class Computed;

public sealed class AlternateKey;

public sealed class GeneratedRow<T>
{
    public int Id { get; set; }

    public T Stamp { get; set; } = default!;
}

/// <summary>One row type with a property declared as <typeparamref name="TDeclared"/> names.</summary>
public sealed class GeneratedPropertyDb<T, TDeclared>(DbContextOptions<GeneratedPropertyDb<T, TDeclared>> options, string sql) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var row = modelBuilder.Entity<GeneratedRow<T>>();
        row.ToTable("Rows");
        row.Property(r => r.Id).ValueGeneratedNever();

        var stamp = row.Property(r => r.Stamp);
        if (typeof(TDeclared) == typeof(OnAdd)) stamp.ValueGeneratedOnAdd();
        else if (typeof(TDeclared) == typeof(OnAddWithDefault)) stamp.ValueGeneratedOnAdd().HasDefaultValueSql(sql);
        else if (typeof(TDeclared) == typeof(OnUpdate)) stamp.ValueGeneratedOnUpdate();
        else if (typeof(TDeclared) == typeof(Computed)) stamp.HasComputedColumnSql(sql, stored: true);
        else if (typeof(TDeclared) == typeof(AlternateKey))
        {
            stamp.ValueGeneratedOnAdd();
            row.HasAlternateKey(r => r.Stamp);
        }
        else throw new InvalidOperationException($"{typeof(TDeclared).Name} names no declaration.");
    }
}
