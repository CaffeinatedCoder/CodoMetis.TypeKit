using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-074: on EF Core 10, <c>Property</c> on a member whose type is a collection of a built-in type
/// leaves it a primitive collection; on EF Core 11 it makes it a scalar property, which is still one column of the
/// same JSON text. <c>PrimitiveCollection</c> and the convention make a primitive collection on both.
/// </summary>
public sealed class KB074
{
    public sealed class Tagged
    {
        public int Id { get; set; }

        public List<string> Tags { get; set; } = [];
    }

    private sealed class Db(DbContextOptions<Db> options, string how) : DbContext(options)
    {
        public string How => how;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var tagged = modelBuilder.Entity<Tagged>();
            if (how == "PrimitiveCollection") tagged.PrimitiveCollection(t => t.Tags);
            if (how == "Property") tagged.Property(t => t.Tags);
        }
    }

    private sealed class ByHow : Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => (((Db)context).How, designTime);
    }

    private static (bool PrimitiveCollection, string Stored, string[] Read) Measure(string how)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<Db>().UseSqlite(connection).ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, ByHow>().Options;

        using var db = new Db(options, how);
        db.Database.EnsureCreated();
        db.Add(new Tagged { Tags = ["a", "b"] });
        db.SaveChanges();
        db.ChangeTracker.Clear();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Tags\" FROM \"Tagged\"";

        return (db.Model.FindEntityType(typeof(Tagged))!.FindProperty(nameof(Tagged.Tags))!.IsPrimitiveCollection, (string)command.ExecuteScalar()!, [.. db.Set<Tagged>().Single().Tags]);
    }

    [Theory]
    [InlineData("convention")]
    [InlineData("PrimitiveCollection")]
    public void The_convention_and_PrimitiveCollection_make_a_primitive_collection(string how)
    {
        var (primitiveCollection, stored, read) = Measure(how);

        primitiveCollection.ShouldBeTrue();
        stored.ShouldBe("""["a","b"]""");
        read.ShouldBe(["a", "b"]);
    }

    [Fact]
    public void Property_leaves_a_primitive_collection_on_10_and_makes_a_scalar_of_the_same_text_on_11()
    {
        var (primitiveCollection, stored, read) = Measure("Property");

#if NET11_0_OR_GREATER
        primitiveCollection.ShouldBeFalse();
#else
        primitiveCollection.ShouldBeTrue();
#endif
        stored.ShouldBe("""["a","b"]""");
        read.ShouldBe(["a", "b"]);
    }
}
