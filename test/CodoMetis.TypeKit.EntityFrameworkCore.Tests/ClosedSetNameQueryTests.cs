using System.Linq.Expressions;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// A closed set's <c>.Name</c> in a query (issue 398) is the text column the set is stored in, the name <c>[MemberName]</c>
/// declares included, and its <c>.QualifiedName</c> the set's prefix before it. Before, EF refused both. The query
/// catalogue (<see cref="Variants.WrappedKinds.ClosedSets"/>) compares every shape with the same query over a string
/// column; these tests hold what it builds by hand: the tree C# writes in a generic method, a key, the awkward names of
/// <see cref="ProbeNamed"/>, and the SQL on each provider.
/// </summary>
public sealed class ClosedSetNameQueryTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ClosedSetNameQueryTests()
    {
        _connection.Open();
        using var db = new NameDb(Sqlite);
        db.Database.EnsureCreated();
        db.Parcels.AddRange(ProbeNamed.All.Select((member, index) => new Parcel { Id = index + 1, Status = member, Leg = index % 2 == 0 ? ProbeParcel.Status.Lost : null }));
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private DbContextOptions<NameDb> Sqlite => TestOptions.For<NameDb>().UseSqlite(_connection).UseTypeKit().Options;

    private static NameDb OnPostgreSql() => new(TestOptions.For<NameDb>().UseNpgsql("Host=localhost;Database=none").UseTypeKit().Options);

    private static NameDb OnSqlServer() => new(TestOptions.For<NameDb>().UseSqlServer("Server=localhost;Database=none").UseTypeKit().Options);

    private int IdOf(ProbeNamed member) => ProbeNamed.All.ToList().IndexOf(member) + 1;

    /// <summary>Every member, the one whose name holds quotes, a backslash and braces among them, is found by its name.</summary>
    [Fact]
    public void Every_member_is_found_by_its_declared_name()
    {
        using var db = new NameDb(Sqlite);

        foreach (var member in ProbeNamed.All)
        {
            var name = member.Name;
            db.Parcels.Where(parcel => parcel.Status.Name == name).Select(parcel => parcel.Id).ToList().ShouldBe([IdOf(member)], name);
        }

        db.Parcels.Where(parcel => parcel.Status.Name == "in-progress").Select(parcel => parcel.Id).Single().ShouldBe(IdOf(ProbeNamed.InProgress));
        db.Parcels.Count(parcel => parcel.Status.Name == "InProgress").ShouldBe(0, "the field's name is no second name");
    }

    [Fact]
    public void A_filter_an_ordering_and_a_projection_answer_as_in_memory()
    {
        using var db = new NameDb(Sqlite);

        db.Parcels.OrderBy(parcel => parcel.Status.Name).Select(parcel => parcel.Status.Name).ToList()
          .ShouldBe([.. ProbeNamed.All.Select(member => member.Name).Order(StringComparer.Ordinal)]);
        db.Parcels.Where(parcel => parcel.Status.Name.StartsWith("s")).Select(parcel => parcel.Status).ToList()
          .ShouldBe(ProbeNamed.All.Where(member => member.Name.StartsWith('s')), ignoreOrder: true);
        db.Parcels.Where(parcel => parcel.Status.Name.Length == 1).Select(parcel => parcel.Id).ToList().ShouldBe([IdOf(ProbeNamed.One)]);
        db.Parcels.GroupBy(parcel => parcel.Status.Name).Select(group => group.Key).Count().ShouldBe(ProbeNamed.All.Count);
    }

    /// <summary>A nullable set's name is null in SQL where there is no member, as a nullable string column's is.</summary>
    [Fact]
    public void A_nullable_set_s_name_is_the_column_and_null_where_there_is_none()
    {
        using var db = new NameDb(Sqlite);

        db.Parcels.Where(parcel => parcel.Leg!.Name == "lost").Count().ShouldBe((ProbeNamed.All.Count + 1) / 2);
        db.Parcels.Count(parcel => parcel.Leg!.Name == null).ShouldBe(ProbeNamed.All.Count / 2);
    }

    /// <summary><c>QualifiedName</c> is the nesting chain and the declared name, <c>ProbeParcel.Status.lost</c>.</summary>
    [Fact]
    public void A_qualified_name_is_the_set_s_prefix_before_the_column()
    {
        using var db = new NameDb(Sqlite);

        db.Parcels.Count(parcel => parcel.Leg!.QualifiedName == ProbeParcel.Status.Lost.QualifiedName).ShouldBe((ProbeNamed.All.Count + 1) / 2);
        db.Parcels.Where(parcel => parcel.Id == 1).Select(parcel => parcel.Status.QualifiedName).Single().ShouldBe(ProbeNamed.All[0].QualifiedName);
        db.Parcels.Where(parcel => parcel.Status.QualifiedName == "ProbeNamed.shipped").ToQueryString().ShouldContain("WHERE 'ProbeNamed.' || \"p\".\"Status\" = 'ProbeNamed.shipped'");

        // C#'s + reads a null string as "", and EF's as COALESCE(x, ''): a row with no member read as the bare prefix.
        db.Parcels.Count(parcel => parcel.Leg!.QualifiedName == "ProbeParcel.Status.").ShouldBe(0, "no member has no qualified name");
        db.Parcels.Count(parcel => parcel.Leg!.QualifiedName == null).ShouldBe(ProbeNamed.All.Count / 2);
    }

    [Fact]
    public void The_name_is_the_column_on_each_provider()
    {
        using var sqlite = new NameDb(Sqlite);
        sqlite.Parcels.Where(parcel => parcel.Status.Name == "shipped").ToQueryString().ShouldContain("WHERE \"p\".\"Status\" = 'shipped'");
        sqlite.Parcels.OrderBy(parcel => parcel.Status.Name).ToQueryString().ShouldContain("ORDER BY \"p\".\"Status\"");

        using var postgreSql = OnPostgreSql();
        postgreSql.Parcels.Where(parcel => parcel.Status.Name == "shipped").ToQueryString().ShouldContain("WHERE p.\"Status\" = 'shipped'");
        postgreSql.Parcels.Select(parcel => parcel.Status.Name).ToQueryString().ShouldContain("SELECT p.\"Status\"");

        using var sqlServer = OnSqlServer();
        sqlServer.Parcels.Where(parcel => parcel.Status.Name == "shipped").ToQueryString().ShouldContain("WHERE [p].[Status] = N'shipped'");
        sqlServer.Parcels.OrderBy(parcel => parcel.Status.QualifiedName).ToQueryString().ShouldContain("ORDER BY N'ProbeNamed.' + [p].[Status]");
    }

    /// <summary>In a generic method, <c>where T : class, IClosedSet&lt;T&gt;</c>, C# reads <c>Name</c> through the interface.</summary>
    [Fact]
    public void A_name_read_through_a_type_parameter_is_the_column()
    {
        using var db = new NameDb(Sqlite);

        Named(db.Parcels, parcel => parcel.Status, "shipped").Select(parcel => parcel.Id).ToList().ShouldBe([IdOf(ProbeNamed.Shipped)]);
        Named(db.Parcels, parcel => parcel.Status, "shipped").ToQueryString().ShouldContain("WHERE \"p\".\"Status\" = @name");
        QualifiedNamed(db.Parcels, parcel => parcel.Leg!, "ProbeParcel.Status.lost").Count().ShouldBe((ProbeNamed.All.Count + 1) / 2);

        using var postgreSql = OnPostgreSql();
        Named(postgreSql.Parcels, parcel => parcel.Status, "shipped").ToQueryString().ShouldContain("WHERE p.\"Status\" = @name");
    }

    private static IQueryable<Parcel> Named<TSet>(IQueryable<Parcel> parcels, Expression<Func<Parcel, TSet>> set, string name)
        where TSet : class, IClosedSet<TSet> =>
        parcels.Where(Read(set, member => member.Name == name));

    private static IQueryable<Parcel> QualifiedNamed<TSet>(IQueryable<Parcel> parcels, Expression<Func<Parcel, TSet>> set, string name)
        where TSet : class, IClosedSet<TSet> =>
        parcels.Where(Read(set, member => member.QualifiedName == name));

    private static Expression<Func<Parcel, bool>> Read<TSet>(Expression<Func<Parcel, TSet>> set, Expression<Func<TSet, bool>> test) =>
        Expression.Lambda<Func<Parcel, bool>>(new Substitute(test.Parameters[0], set.Body).Visit(test.Body), set.Parameters);

    private sealed class Substitute(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : node;
    }

    /// <summary>A set as the key: its name is the key's column.</summary>
    [Fact]
    public void A_key_s_name_is_the_column()
    {
        using var db = new NameDb(Sqlite);
        db.Levels.AddRange(new LevelRow { Id = ProbeLevel.Low, Rank = 1 }, new LevelRow { Id = ProbeLevel.High, Rank = 2 });
        db.SaveChanges();

        db.Levels.Where(level => level.Id.Name == "High").Select(level => level.Rank).Single().ShouldBe(2);
        db.Levels.OrderBy(level => level.Id.Name).Select(level => level.Rank).ToList().ShouldBe([2, 1]);
        db.Levels.Where(level => level.Id.Name == "High").ToQueryString().ShouldContain("WHERE \"l\".\"Id\" = 'High'");
    }

    /// <summary>
    /// A column the application converts with a converter of its own holds something else than the name, so the name
    /// is not read from it: a filter is refused, and a projection reads the member and takes its name in memory.
    /// </summary>
    [Fact]
    public void A_column_of_a_converter_of_the_application_s_own_is_never_read_as_the_name()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new ForeignDb(TestOptions.For<ForeignDb>().UseSqlite(connection).UseTypeKit().Options);
        db.Database.EnsureCreated();
        db.Rows.Add(new ForeignRow { Id = 1, Status = ProbeNamed.Shipped });
        db.SaveChanges();

        db.Database.SqlQueryRaw<string>("SELECT Status AS Value FROM Rows").Single().ShouldBe("S:shipped");
        Should.Throw<InvalidOperationException>(() => db.Rows.Count(row => row.Status.Name == "shipped")).Message.ShouldContain("could not be translated");
        db.Rows.Select(row => row.Status.Name).Single().ShouldBe("shipped");
    }

    public sealed class Parcel
    {
        public int Id { get; set; }

        public required ProbeNamed Status { get; set; }

        public ProbeParcel.Status? Leg { get; set; }
    }

    public sealed class LevelRow
    {
        public required ProbeLevel Id { get; set; }

        public int Rank { get; set; }
    }

    public sealed class NameDb(DbContextOptions<NameDb> options) : DbContext(options)
    {
        public DbSet<Parcel> Parcels => Set<Parcel>();

        public DbSet<LevelRow> Levels => Set<LevelRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Parcel>().Property(parcel => parcel.Id).ValueGeneratedNever();
    }

    public sealed class ForeignRow
    {
        public int Id { get; set; }

        public required ProbeNamed Status { get; set; }
    }

    public sealed class ForeignDb(DbContextOptions<ForeignDb> options) : DbContext(options)
    {
        public DbSet<ForeignRow> Rows => Set<ForeignRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<ForeignRow>().Property(row => row.Status)
                        .HasConversion(new ValueConverter<ProbeNamed, string>(member => "S:" + member.Name, text => ProbeNamed.Parse(text.Substring(2))));
    }
}
