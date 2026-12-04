using CodoMetis.TypeKit.Generators.Probes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// A closed set whose members declare their names with <c>[MemberName]</c> (issue 185): the column holds the
/// declared name, as JSON and parsing carry it, since the converter stores <c>Name</c> and reads with the
/// set's own <c>TryParse</c>. The field's name is no second name there either.
/// </summary>
public sealed class ClosedSetMemberNameMappingTests : IDisposable
{
    public sealed class Parcel
    {
        public int Id { get; set; }

        public required ProbeNamed Status { get; set; }

        public ProbeParcel.Status? Leg { get; set; }

        public List<ProbeNamed> History { get; set; } = [];
    }

    private sealed class ParcelDb(DbContextOptions<ParcelDb> options) : DbContext(options)
    {
        public DbSet<Parcel> Parcels => Set<Parcel>();
    }

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ClosedSetMemberNameMappingTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private DbContextOptions<ParcelDb> Options => TestOptions.For<ParcelDb>().UseSqlite(_connection).UseTypeKit().Options;

    /// <summary>Every member, the awkward one among them: stored as its name, read back as itself, found by a query.</summary>
    [Fact]
    public void Every_member_is_stored_as_its_declared_name_and_read_back_as_itself()
    {
        using (var db = new ParcelDb(Options))
        {
            db.Database.EnsureCreated();
            db.Parcels.AddRange(ProbeNamed.All.Select((member, index) => new Parcel { Id = index + 1, Status = member }));
            db.SaveChanges();
        }

        using (var db = new ParcelDb(Options))
        {
            db.Database.SqlQueryRaw<string>("SELECT Status AS Value FROM Parcels ORDER BY Id").ToList()
              .ShouldBe(ProbeNamed.All.Select(member => member.Name));

            db.Parcels.OrderBy(parcel => parcel.Id).Select(parcel => parcel.Status).ToList()
              .ShouldBe(ProbeNamed.All, "the members themselves");

            foreach (var member in ProbeNamed.All)
                ReferenceEquals(db.Parcels.Single(parcel => parcel.Status == member).Status, member).ShouldBeTrue(member.Name);

            ProbeNamed[] wanted = [ProbeNamed.InProgress, ProbeNamed.Awkward];
            db.Parcels.Where(parcel => wanted.Contains(parcel.Status)).Select(parcel => parcel.Id).ToList().ShouldBe([2, 5], ignoreOrder: true);
        }
    }

    [Fact]
    public void A_query_compares_with_the_declared_name()
    {
        using var db = new ParcelDb(Options);

        db.Model.FindEntityType(typeof(Parcel))!.FindProperty(nameof(Parcel.Status))!.GetColumnType().ShouldBe("TEXT", "a name is text, also the one declared as \"1\"");
        db.Parcels.Where(parcel => parcel.Status == ProbeNamed.One).ToQueryString().ShouldContain("'1'");
        db.Parcels.Where(parcel => parcel.Status == ProbeNamed.InProgress).ToQueryString().ShouldContain("'in-progress'");
        db.Parcels.Where(parcel => parcel.Leg == ProbeParcel.Status.Lost).ToQueryString().ShouldContain("'lost'");
        db.Parcels.Where(parcel => parcel.Status == ProbeNamed.Open).ToQueryString().ShouldContain("'Open'");
    }

    /// <summary>A row written before the member declared its name holds the field's: refused when read, never read as another member or null.</summary>
    [Fact]
    public void A_row_that_holds_the_field_s_name_is_refused_when_read()
    {
        using var db = new ParcelDb(Options);
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("INSERT INTO Parcels (Id, Status, History) VALUES (40, 'InProgress', '[]')");

        Should.Throw<InvalidOperationException>(() => db.Parcels.Single(parcel => parcel.Id == 40))
              .Message.ShouldBe("ProbeNamed has no member of that name: the column holds a name the set no longer has.");
    }

    [Fact]
    public void A_collection_of_members_is_a_JSON_column_of_declared_names()
    {
        using (var db = new ParcelDb(Options))
        {
            db.Database.EnsureCreated();
            db.Parcels.Add(new Parcel { Id = 50, Status = ProbeNamed.Shipped, Leg = ProbeParcel.Status.Sent, History = [ProbeNamed.Open, ProbeNamed.InProgress, ProbeNamed.Shipped] });
            db.SaveChanges();
        }

        using (var db = new ParcelDb(Options))
        {
            db.Database.SqlQueryRaw<string>("SELECT History AS Value FROM Parcels WHERE Id = 50").Single().ShouldBe("""["Open","in-progress","shipped"]""");
            db.Database.SqlQueryRaw<string>("SELECT Leg AS Value FROM Parcels WHERE Id = 50").Single().ShouldBe("sent");

            var parcel = db.Parcels.Single(parcel => parcel.Id == 50);
            parcel.History.ShouldBe([ProbeNamed.Open, ProbeNamed.InProgress, ProbeNamed.Shipped]);
            ReferenceEquals(parcel.Leg, ProbeParcel.Status.Sent).ShouldBeTrue();
        }
    }
}
