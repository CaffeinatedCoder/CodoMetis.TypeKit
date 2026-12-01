#if NET11_0_OR_GREATER
using System.Linq.Expressions;
using CodoMetis.TypeKit.CompilerServices;
using CodoMetis.TypeKit.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage;

namespace CodoMetis.TypeKit.EntityFrameworkCore;

/// <summary>
/// Rewrites <c>Contains</c> over a primitive collection of value objects stored as <c>json</c> to <c>Where(e =&gt; e == x).Any()</c>,
/// before EF translates the query (<see cref="JsonCollectionContains"/>).
/// </summary>
/// <remarks>
/// <c>QueryCompilationStarting</c> sees the LINQ tree once per query shape, after EF has evaluated what reads no
/// database, so a collection left in it is a column, and the context's model says how that column is stored.
/// </remarks>
internal sealed class JsonCollectionContainsInterceptor : IQueryExpressionInterceptor
{
    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData) =>
        eventData.Context is { } context ? JsonCollectionContains.Rewrite(queryExpression, context.Model, property => property.GetColumnType()) : queryExpression;
}

/// <summary>Rewrites and refuses the same in the model's query filters, named ones included, when the model is built.</summary>
/// <remarks>
/// EF adds an entity type's query filters to a query after <c>QueryCompilationStarting</c>, so
/// <see cref="JsonCollectionContainsInterceptor"/> never sees them. EF sets a property's type mapping after the
/// finalizing conventions, so a column's type is asked of the type mapping source, as EF will ask it, where the
/// configuration names none. A compiled model writes the rewritten filter out, which calls public methods.
/// </remarks>
internal sealed class JsonCollectionContainsQueryFilterConvention(IRelationalTypeMappingSource typeMappings) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        var model = modelBuilder.Metadata;
        foreach (var entityType in model.GetEntityTypes())
            foreach (var filter in entityType.GetDeclaredQueryFilters().ToList())
            {
                if (filter.Expression is not { } expression || JsonCollectionContains.Rewrite(expression, model, ColumnType) is not LambdaExpression rewritten || rewritten == expression)
                    continue;

                if (filter.IsAnonymous) entityType.SetQueryFilter(rewritten);
                else entityType.SetQueryFilter(filter.Key, rewritten);
            }
    }

    private string? ColumnType(IReadOnlyProperty property) =>
        property.GetColumnType() ?? (property is IProperty mapped ? typeMappings.FindMapping(mapped)?.StoreType : null);
}

/// <summary>
/// <c>o.Tags.Contains(tag)</c> over a primitive collection of value objects whose column is <c>json</c>, rewritten to
/// <c>o.Tags.Where(t =&gt; t == tag).Any()</c>, which EF translates to an <c>EXISTS</c> over <c>OPENJSON</c>, as it translates
/// <c>Contains</c> on every other level.
/// </summary>
/// <remarks>
/// <para>
/// At compatibility level 170 (SQL Server 2025) EF Core 11 stores a primitive collection as <c>json</c> and translates
/// <c>Contains</c> over it to <c>JSON_CONTAINS</c>, choosing it by whether the item's CLR type is nullable. A value
/// object's is not where the wrapped type's is, and the other way round, so a struct over a <see cref="string"/> took
/// <c>JSON_CONTAINS</c> where a <see cref="string"/> takes <c>OPENJSON</c>, and its <c>Contains(null)</c> answered no
/// row where the <see cref="string"/> answers the rows holding a null. SQL Server refuses <c>JSON_CONTAINS</c> of a
/// <c>date</c>, <c>datetime2</c>, <c>datetimeoffset</c>, <c>float</c>, <c>time</c> or <c>uniqueidentifier</c>
/// ("Argument data type date is invalid for argument 2 of json_contains function"), and answers no row for a null,
/// over the wrapped type too (measured with EF Core 11.0.0 on SQL Server 2025, issue 316; KB-086, KB-087).
/// <c>Where(t =&gt; t == x).Any()</c> answers as memory does for every kind; <c>Any(t =&gt; t == x)</c> does not, since EF
/// Core 11 turns it into the same <c>Contains</c>.
/// </para>
/// <para>
/// Only where the column is <c>json</c>: elsewhere EF translates <c>Contains</c> as the wrapped type's, and the SQL stays
/// the wrapped type's. A collection of a nullable struct value object, <c>List&lt;OrderId?&gt;</c>, is refused there
/// instead, naming the value object: the rewrite needs <c>Where</c> and <c>Any</c> over <c>OrderId?</c>, which Native AOT cannot make
/// from the value object's type without <c>MakeGenericMethod</c>. The application writes them itself.
/// </para>
/// </remarks>
internal static class JsonCollectionContains
{
    public static Expression Rewrite(Expression expression, IReadOnlyModel model, Func<IReadOnlyProperty, string?> columnType) =>
        new Rewriter(model, columnType).Visit(expression);

    private sealed class Rewriter(IReadOnlyModel model, Func<IReadOnlyProperty, string?> columnType) : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (Match(node) is var (source, item, element) && JsonColumn(source) is { } property)
            {
                if (ValueObjectTypes.Describe(element) is { } valueObject)
                    return valueObject.Accept(new AnyEquals(Visit(source), Visit(item)));

                if (Nullable.GetUnderlyingType(element) is { } underlying && ValueObjectTypes.IsValueObject(underlying))
                    throw new InvalidOperationException(
                        $"Contains over '{property.DeclaringType.DisplayName()}.{property.Name}', a collection of {underlying.Name}? stored as json, is not translated: "
                      + $"SQL Server's JSON_CONTAINS can answer it differently from memory. Write '.Where(e => e == value).Any()' instead.");
            }

            return base.VisitMethodCall(node);
        }

        /// <summary>The primitive collection a <see cref="MemberExpression"/> reads, where its column is <c>json</c>.</summary>
        private IReadOnlyProperty? JsonColumn(Expression source)
        {
            if (source is not MemberExpression { Expression: { } owner, Member: var member }) return null;

            foreach (var entityType in model.GetEntityTypes())
            {
                if (entityType.ClrType != owner.Type) continue;
                if (entityType.FindProperty(member.Name) is { } property && property.IsPrimitiveCollection
                 && string.Equals(columnType(property), "json", StringComparison.OrdinalIgnoreCase))
                    return property;
            }

            return null;
        }
    }

    /// <summary>
    /// The collection, the item and the element type of <c>Enumerable.Contains(source, item)</c>, of
    /// <c>source.Contains(item)</c> on a list or a collection, and of <c>MemoryExtensions.Contains</c> over an array, which
    /// C# 14 binds <c>array.Contains(item)</c> to.
    /// </summary>
    private static (Expression Source, Expression Item, Type Element)? Match(MethodCallExpression node)
    {
        if (node.Method is not { Name: nameof(Enumerable.Contains) } method || method.ReturnType != typeof(bool)) return null;

        if (node.Object is null && node.Arguments.Count == 2 && method.IsGenericMethod)
        {
            var element = method.GetGenericArguments()[0];
            if (method.DeclaringType == typeof(Enumerable)) return (node.Arguments[0], node.Arguments[1], element);
            if (method.DeclaringType == typeof(MemoryExtensions) && Unspanned(node.Arguments[0]) is { } array) return (array, node.Arguments[1], element);
            return null;
        }

        if (node.Object is { } instance && node.Arguments.Count == 1 && method.DeclaringType is { IsGenericType: true } declaring
         && declaring.GetGenericTypeDefinition() is var definition
         && (definition == typeof(List<>) || definition == typeof(ICollection<>) || definition == typeof(IList<>)))
            return (instance, node.Arguments[0], declaring.GetGenericArguments()[0]);

        return null;
    }

    /// <summary>The array under its implicit conversion to a span.</summary>
    private static Expression? Unspanned(Expression span) => span switch
    {
        MethodCallExpression { Method.Name: "op_Implicit", Arguments: [{ Type.IsArray: true } array] } => array,
        UnaryExpression { NodeType: ExpressionType.Convert, Operand: { Type.IsArray: true } array } => array,
        _ => null,
    };

    /// <summary><c>source.Where(e =&gt; e == item).Any()</c>, typed by the value object handed to the visit, so nothing is made at run time.</summary>
    private sealed class AnyEquals(Expression source, Expression item) : IValueObjectVisitor<Expression>
    {
        public Expression Visit<TValueObject, T>()
            where TValueObject : IValueObject<TValueObject, T>, IValueObjectMaterializer<TValueObject, T>
            where T : notnull
        {
            var element = Expression.Parameter(typeof(TValueObject), "e");
            var equals = Expression.Lambda<Func<TValueObject, bool>>(Expression.Equal(element, item), element);

            var where = Expression.Call(new Func<IEnumerable<TValueObject>, Func<TValueObject, bool>, IEnumerable<TValueObject>>(Enumerable.Where).Method, source, equals);
            return Expression.Call(new Func<IEnumerable<TValueObject>, bool>(Enumerable.Any).Method, where);
        }
    }
}
#endif
