using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-075: EF Core 11 takes a property path in a key or an index, by lambda or by name, and maps
/// whatever is before the last member as a complex type, a wrapper struct with one member included. EF Core 10
/// refuses the path.
/// </summary>
public sealed class KB075
{
    public readonly record struct Wrapper
    {
        private readonly int _value;

        public Wrapper(int value) => _value = value;

        public int Value => _value;
    }

    public sealed class Address
    {
        public string PostalCode { get; set; } = "";
    }

    public sealed class Customer
    {
        public Wrapper Id { get; set; }

        public Address Address { get; set; } = new();
    }

    private sealed class Db(DbContextOptions<Db> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>().HasKey(c => c.Id.Value);
            modelBuilder.Entity<Customer>().HasIndex("Address.PostalCode");
        }
    }

    private static Db Create() => new(new DbContextOptionsBuilder<Db>().UseSqlite("Data Source=:memory:").Options);

#if NET11_0_OR_GREATER
    [Fact]
    public void On_11_the_path_makes_what_is_before_the_last_member_a_complex_type()
    {
        using var db = Create();
        var customer = db.Model.FindEntityType(typeof(Customer))!;

        customer.GetComplexProperties().Select(property => property.Name).ShouldBe(["Address", "Id"], ignoreOrder: true);
        var key = customer.FindPrimaryKey()!.Properties.Single();
        key.Name.ShouldBe("Value");
        key.DeclaringType.ClrType.ShouldBe(typeof(Wrapper));
        customer.GetIndexes().Single().Properties.Single().Name.ShouldBe("PostalCode");
        db.Database.GenerateCreateScript().ShouldContain("\"Id_Value\" INTEGER NOT NULL CONSTRAINT \"PK_Customer\" PRIMARY KEY AUTOINCREMENT");
    }
#else
    [Fact]
    public void On_10_the_path_is_refused()
    {
        using var db = Create();

        Should.Throw<ArgumentException>(() => db.Model).Message.ShouldContain("is not a valid member access expression");
    }
#endif
}
