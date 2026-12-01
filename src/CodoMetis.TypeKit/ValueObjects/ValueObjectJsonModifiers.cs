using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.CompilerServices;

namespace CodoMetis.TypeKit.ValueObjects;

/// <summary>
/// Modifiers for a <see cref="IJsonTypeInfoResolver"/>, added with
/// <see cref="JsonTypeInfoResolver.WithAddedModifier(IJsonTypeInfoResolver, Action{JsonTypeInfo})"/>.
/// </summary>
public static class ValueObjectJsonModifiers
{
    /// <summary>
    /// Leaves a value object out where <see cref="JsonIgnoreCondition.WhenWritingDefault"/> leaves its wrapped value
    /// out: when the value it wraps is the wrapped type's default, <c>0</c> for an <see cref="int"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The serializer decides to leave a property out before it asks any converter, by comparing the property with
    /// its type's <c>default</c>. A class value object's <c>default</c> is <see langword="null"/>, so one that wraps
    /// <c>0</c> was written where an <see cref="int"/> property holding <c>0</c> is left out. With this modifier the
    /// comparison is the wrapped type's, for a class and a struct value object alike.
    /// </para>
    /// <para>
    /// The condition is the one the serializer applies: the property's own <see cref="JsonIgnoreAttribute"/>, else one
    /// on the type that declares it (System.Text.Json 11), else <see cref="System.Text.Json.JsonSerializerOptions.DefaultIgnoreCondition"/>.
    /// A <see cref="JsonPropertyInfo.ShouldSerialize"/> already set is kept: the property is written only where both
    /// write it.
    /// </para>
    /// </remarks>
    /// <param name="typeInfo">The contract the resolver made.</param>
    /// <exception cref="ArgumentNullException"><paramref name="typeInfo"/> is null.</exception>
    public static void WhenWritingDefault(JsonTypeInfo typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

        foreach (var property in typeInfo.Properties)
        {
            if (Describe(property.PropertyType) is not { } valueObject) continue;
            if (Condition(property, typeInfo) != JsonIgnoreCondition.WhenWritingDefault) continue;

            var declared = property.ShouldSerialize;
            var wrapped  = valueObject.Accept(WrappedValueIsNotDefault.Instance);
            property.ShouldSerialize = declared is null ? wrapped : (owner, value) => declared(owner, value) && wrapped(owner, value);
        }
    }

    private static GeneratedValueObjectAttribute? Describe(Type type) =>
        type.GetCustomAttribute<GeneratedValueObjectAttribute>(inherit: false) is { } valueObject && valueObject.ValueObjectType == type ? valueObject : null;

    private static JsonIgnoreCondition Condition(JsonPropertyInfo property, JsonTypeInfo typeInfo) =>
        Declared(property.AttributeProvider)
     ?? Declared(property.DeclaringType)
     ?? typeInfo.Options.DefaultIgnoreCondition;

    private static JsonIgnoreCondition? Declared(ICustomAttributeProvider? provider) =>
        provider?.GetCustomAttributes(typeof(JsonIgnoreAttribute), inherit: false) is [JsonIgnoreAttribute ignore, ..] ? ignore.Condition : null;

    private sealed class WrappedValueIsNotDefault : IValueObjectVisitor<Func<object, object?, bool>>
    {
        public static readonly WrappedValueIsNotDefault Instance = new();

        public Func<object, object?, bool> Visit<TValueObject, T>()
            where TValueObject : IValueObject<TValueObject, T>, IValueObjectMaterializer<TValueObject, T>
            where T : notnull =>
            static (_, value) => value is TValueObject valueObject && !EqualityComparer<T>.Default.Equals(valueObject.Value, default!);
    }
}
