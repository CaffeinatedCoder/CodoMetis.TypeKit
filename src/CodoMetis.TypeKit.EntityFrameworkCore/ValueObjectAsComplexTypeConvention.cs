#if NET11_0_OR_GREATER
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace CodoMetis.TypeKit.EntityFrameworkCore;

/// <summary>
/// Refuses a model that maps a value object as a complex type: a value object is one column of what it wraps, with
/// TypeKit's converter, and as EF's complex type it is a column per member with none of that.
/// </summary>
/// <remarks>
/// <para>
/// EF Core 11 takes a property path in a key or an index and maps whatever is before the last member as a complex
/// type. So <c>HasKey(e => e.Id.Value)</c> and <c>HasIndex("Code.Value")</c>, written as a value object is read in a
/// query, made the value object a complex property with the one member <c>Value</c>: a column <c>Id_Value</c>, no
/// converter, and no error (issue 301). The model built, saved and read, so nothing said that the satellite's
/// rules, which ask whether a column is TypeKit's, no longer reached it, nor that the same type was mapped two ways
/// where another property held it. On EF Core 10 the same path is EF's own <see cref="ArgumentException"/>, and
/// an explicit <c>ComplexProperty</c> over a value object is refused by EF on both, so this is the 11 line's alone
/// (decision 137).
/// </para>
/// <para>
/// Refused, not translated: EF has made the complex property by the time a convention sees it, with the
/// application's configuration source, and taking it out again would be undoing what the application wrote.
/// </para>
/// </remarks>
internal sealed class ValueObjectAsComplexTypeConvention : IModelFinalizingConvention
{
    internal const string Link = " See https://github.com/CaffeinatedCoder/CodoMetis.TypeKit/blob/main/src/CodoMetis.TypeKit.EntityFrameworkCore/README.md#keys";

    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
            Refuse(entityType, entityType.ClrType.ShortDisplayName(), "");
    }

    private static void Refuse(IConventionTypeBase type, string entity, string path)
    {
        foreach (var complex in type.GetDeclaredComplexProperties())
        {
            var member = path.Length == 0 ? complex.Name : $"{path}.{complex.Name}";
            var clr = Nullable.GetUnderlyingType(complex.ComplexType.ClrType) ?? complex.ComplexType.ClrType;

            if (ValueObjectTypes.Describe(clr) is { WrappedType: var wrapped })
                throw new InvalidOperationException(
                    $"'{entity}.{member}' is the value object {clr.Name}, and the model maps it as a complex type, a column per member, " +
                    $"where UseTypeKit() maps a value object as one column of {wrapped.Name}. On EF Core 11 a property path through its Value does that: " +
                    $"HasKey(e => e.{complex.Name}.Value), HasIndex(e => e.{complex.Name}.Value) or the same path by name. " +
                    $"Name the value object itself, HasKey(e => e.{complex.Name}) or HasIndex(e => e.{complex.Name}): its column is the {wrapped.Name}'s, and a query still reads it through .Value." +
                    Link);

            Refuse(complex.ComplexType, entity, member);
        }
    }
}
#endif
