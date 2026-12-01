using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace CodoMetis.TypeKit.EntityFrameworkCore;

/// <summary>
/// Adds TypeKit's conventions to every model <c>UseTypeKit()</c> builds: the key generation of
/// <see cref="ValueObjectKeyValueGenerationConvention"/> and <see cref="ValueObjectTpcKeyValueGenerationConvention"/>,
/// the rewrites of <see cref="ValueThroughInterfaceQueryFilterConvention"/> and <see cref="ValueObjectArithmeticQueryFilterConvention"/>,
/// the generator of <see cref="ValueObjectValueGeneratorConvention"/>, and the refusal of
/// <see cref="HandWrittenOrderingQueryFilterConvention"/>; on EF Core 11, the refusal of a value object mapped as a
/// complex type and the rewrite of <c>Contains</c> over a json collection in a query filter too.
/// </summary>
internal sealed class TypeKitConventionSetPlugin(Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSource typeMappings) : IConventionSetPlugin
{
    /// <summary>What a query filter's rewrite asks a column's type of, on EF Core 11, before EF has set the type mappings.</summary>
    private readonly Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSource _typeMappings = typeMappings;

    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        var finalizing = conventionSet.ModelFinalizingConventions;

        // After the last of EF's finalizing conventions that change what its value-generation convention
        // re-reads, and so before a provider's value-generation strategy (an identity column on PostgreSQL
        // and SQL Server), which is chosen for keys already generated on add and comes after them.
        finalizing.Insert(IndexAfterTheLastReset(finalizing), new ValueObjectKeyValueGenerationConvention());

        // Last of all: a TPC key is generated only where the provider gave it a sequence.
        finalizing.Add(new ValueObjectTpcKeyValueGenerationConvention());

        // A query filter's .Value read through the value-object interface, before the model is final.
        finalizing.Add(new ValueThroughInterfaceQueryFilterConvention());

        // A query filter's value-object arithmetic, rewritten or, written by hand, refused.
        finalizing.Add(new ValueObjectArithmeticQueryFilterConvention());

        // Last, once whether a property is generated is final: the provider's generator for the wrapped type.
        finalizing.Add(new ValueObjectValueGeneratorConvention());

#if NET11_0_OR_GREATER
        // A value object EF Core 11 mapped as a complex type, through a property path, is refused before anything reads the model.
        finalizing.Add(new ValueObjectAsComplexTypeConvention());

        // A query filter's Contains over a json collection of value objects, rewritten or refused (decision 148).
        finalizing.Add(new JsonCollectionContainsQueryFilterConvention(_typeMappings));
#endif

        // On the finished model, whose query filters are final.
        conventionSet.ModelFinalizedConventions.Add(new HandWrittenOrderingQueryFilterConvention());

        return conventionSet;
    }

    /// <summary>
    /// EF's value-generation convention decides a key again, from its CLR type, whenever an entity type's
    /// mapping strategy or table changes (<c>RelationalValueGenerationConvention.ProcessEntityTypeAnnotationChanged</c>),
    /// and two finalizing conventions change them: <see cref="EntityTypeHierarchyMappingConvention"/> sets
    /// the mapping strategy on every hierarchy's root, TPH where none is configured, and
    /// <see cref="SharedTableConvention"/> makes table names unique. Decided before them, the key of a TPH
    /// root went back to never generated on SQLite, whose provider reads the CLR type, and the second
    /// entity added threw for a duplicate key (measured with EF Core 10.0.12).
    /// </summary>
    private static int IndexAfterTheLastReset(List<IModelFinalizingConvention> finalizing)
    {
        var last = finalizing.FindLastIndex(convention => convention is EntityTypeHierarchyMappingConvention or SharedTableConvention);

        return last + 1;
    }
}
