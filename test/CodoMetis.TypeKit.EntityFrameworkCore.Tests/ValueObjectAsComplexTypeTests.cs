using CodoMetis.TypeKit.EntityFrameworkCore.Tests.Variants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CodoMetis.TypeKit.EntityFrameworkCore.Tests;

/// <summary>
/// A value object is one column of what it wraps, never EF's complex type. EF Core 11 takes a property path in a key
/// or an index, <c>HasKey(e => e.Id.Value)</c>, and maps whatever is before the last member as a complex type: a value
/// object written that way was a complex property with one member, in a column <c>Id_Value</c>, with no converter and
/// no error, and worked (issue 301, decision 136). <c>UseTypeKit()</c> refuses the model, naming the path and the fix.
/// </summary>
/// <remarks>
/// Decision 95's input class: where the path is written × the value object's shape × the provider. The model is
/// built and never opened. On EF Core 10 the paths are EF's own <see cref="ArgumentException"/>, held as the control.
/// </remarks>
public sealed class ValueObjectAsComplexTypeTests
{
    public sealed class Pathed<T>
    {
        public T Id { get; set; } = default!;

        public T Other { get; set; } = default!;

        public Within<T> Part { get; set; } = new();
    }

    public sealed class Within<T>
    {
        public T Code { get; set; } = default!;

        public string City { get; set; } = "";
    }

    /// <summary>Where a path through <c>.Value</c> can be written, by name, which is how a generic entity is configured; and what it names.</summary>
    private static readonly Dictionary<string, (Action<EntityTypeBuilder> Configure, string Path)> Sites = new()
    {
        ["HasKey"] = (entity => entity.HasKey("Id.Value"), "Id"),
        ["HasIndex"] = (entity => { entity.HasKey("Id"); entity.HasIndex("Other.Value"); }, "Other"),
        ["HasAlternateKey"] = (entity => { entity.HasKey("Id"); entity.HasAlternateKey("Other.Value"); }, "Other"),
        ["a composite index"] = (entity => { entity.HasKey("Id"); entity.HasIndex("Id", "Other.Value"); }, "Other"),
        ["HasIndex inside a complex type"] = (entity => { entity.HasKey("Id"); entity.ComplexProperty("Part"); entity.HasIndex("Part.Code.Value"); }, "Part.Code"),
    };

    /// <summary>A struct, a record class and a validated value object, over a number, text and a Guid.</summary>
    private static readonly Dictionary<string, Type> Shapes = new()
    {
        ["a struct over int"] = typeof(WrapsInt32),
        ["a struct over string"] = typeof(WrapsString),
        ["a struct over Guid"] = typeof(WrapsGuid),
        ["a record class over string"] = typeof(WrapsStringRecord),
        ["a validated struct"] = typeof(CodoMetis.TypeKit.Generators.Probes.ProbeCode),
    };

    public static TheoryData<string, string, string> Cells()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var site in Sites.Keys)
        foreach (var shape in Shapes.Keys)
        foreach (var provider in KeyShapes.Providers)
            data.Add(site, shape, provider);

        return data;
    }

    private sealed class Db(DbContextOptions<Db> options, Type valueObject, string site, bool named) : DbContext(options)
    {
        public (Type, string, bool) Key => (valueObject, site, named);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity(typeof(Pathed<>).MakeGenericType(valueObject));
            if (!named)
            {
                Sites[site].Configure(entity);
                return;
            }

            // The fix the refusal names: the value object itself, where the path went through .Value.
            entity.HasKey("Id");
            entity.ComplexProperty("Part");
            entity.HasIndex("Other");
            entity.HasIndex("Part.Code");
        }
    }

    private sealed class CacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => (context.GetType(), ((Db)context).Key, designTime);
    }

    private static Db Create(string provider, Type valueObject, string site, bool typeKit, bool named = false)
    {
        var builder = TestOptions.For<Db>().ReplaceService<IModelCacheKeyFactory, CacheKey>();
        builder = provider switch
        {
            "sqlite" => builder.UseSqlite("Data Source=:memory:"),
            "npgsql" => builder.UseNpgsql("Host=localhost;Database=none"),
            _ => builder.UseSqlServer("Server=localhost;Database=none"),
        };
        if (typeKit) builder = builder.UseTypeKit();

        return new Db(builder.Options, valueObject, site, named);
    }

#if NET11_0_OR_GREATER
    [Theory]
    [MemberData(nameof(Cells))]
    public void A_path_through_Value_is_refused_naming_the_value_object_and_the_fix(string site, string shape, string provider)
    {
        var valueObject = Shapes[shape];
        using var db = Create(provider, valueObject, site, typeKit: true);

        var refusal = Should.Throw<InvalidOperationException>(() => db.Model, $"{site}, {shape}, {provider}");

        refusal.Message.ShouldStartWith($"'Pathed<{valueObject.Name}>.{Sites[site].Path}' is the value object {valueObject.Name}, and the model maps it as a complex type");
        refusal.Message.ShouldContain($"HasKey(e => e.{Sites[site].Path.Split('.')[^1]})");
        refusal.Message.ShouldEndWith("#keys");
    }

    public sealed class Lone<T>
    {
        public T Id { get; set; } = default!;
    }

    private sealed class PlainDb(DbContextOptions<PlainDb> options, Type valueObject) : DbContext(options)
    {
        public Type ValueObject => valueObject;

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity(typeof(Lone<>).MakeGenericType(valueObject)).HasKey("Id.Value");
    }

    private sealed class PlainCacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) => (context.GetType(), ((PlainDb)context).ValueObject, designTime);
    }

    public static TheoryData<string, string> StructsAndProviders =>
        new(Shapes.Where(shape => shape.Value.IsValueType).SelectMany(shape => KeyShapes.Providers.Select(provider => (shape.Key, provider))));

    /// <summary>
    /// The control: without <c>UseTypeKit()</c>, EF Core 11 builds the model with the value object as a complex type
    /// keyed by its <c>Value</c>, with no converter. So the path is one EF takes, and the refusal is ours.
    /// </summary>
    [Theory]
    [MemberData(nameof(StructsAndProviders))]
    public void Without_UseTypeKit_EF_Core_11_maps_the_value_object_as_a_complex_type(string shape, string provider)
    {
        var builder = TestOptions.For<PlainDb>().ReplaceService<IModelCacheKeyFactory, PlainCacheKey>();
        builder = provider switch
        {
            "sqlite" => builder.UseSqlite("Data Source=:memory:"),
            "npgsql" => builder.UseNpgsql("Host=localhost;Database=none"),
            _ => builder.UseSqlServer("Server=localhost;Database=none"),
        };
        using var db = new PlainDb(builder.Options, Shapes[shape]);

        var entity = db.Model.FindEntityType(typeof(Lone<>).MakeGenericType(Shapes[shape])).ShouldNotBeNull();
        entity.FindComplexProperty("Id").ShouldNotBeNull().ComplexType.ClrType.ShouldBe(Shapes[shape]);
        var key = entity.FindPrimaryKey().ShouldNotBeNull().Properties.Single();
        key.Name.ShouldBe("Value");
        key.DeclaringType.ClrType.ShouldBe(Shapes[shape]);
        key.GetTypeMapping().Converter.ShouldBeNull();
    }
#else
    /// <summary>The control on EF Core 10: the path is EF's own error, so no model that works there is refused by anything of ours.</summary>
    [Theory]
    [MemberData(nameof(Cells))]
    public void On_EF_Core_10_a_path_through_Value_is_EF_s_own_error(string site, string shape, string provider)
    {
        using var db = Create(provider, Shapes[shape], site, typeKit: true);

        Should.Throw<Exception>(() => db.Model, $"{site}, {shape}, {provider}").ShouldNotBeOfType<ShouldAssertException>();
    }
#endif

    public static TheoryData<string, string> ShapesAndProviders => new(Shapes.Keys.SelectMany(shape => KeyShapes.Providers.Select(provider => (shape, provider))));

#if NET11_0_OR_GREATER
    /// <summary>The fix the refusal names builds, with the value object as one converted column: as a key, in an index, and as the member of a complex type in an index.</summary>
    [Theory]
    [MemberData(nameof(ShapesAndProviders))]
    public void Naming_the_value_object_itself_builds_with_its_converted_column(string shape, string provider)
    {
        var valueObject = Shapes[shape];
        using var db = Create(provider, valueObject, "HasKey", typeKit: true, named: true);
        var entity = db.Model.FindEntityType(typeof(Pathed<>).MakeGenericType(valueObject)).ShouldNotBeNull();

        entity.GetComplexProperties().Select(property => property.Name).ShouldBe(["Part"]);
        foreach (var property in new[] { entity.FindProperty("Id"), entity.FindProperty("Other"), entity.FindComplexProperty("Part")!.ComplexType.FindProperty("Code") })
            property.ShouldNotBeNull().GetTypeMapping().Converter.ShouldNotBeNull($"{shape}, {provider}: {property.Name}").ModelClrType.ShouldBe(valueObject);

        entity.GetIndexes().Select(index => string.Join(",", index.Properties.Select(property => property.Name))).ShouldBe(["Other", "Code"], ignoreOrder: true);
    }
#endif
}
