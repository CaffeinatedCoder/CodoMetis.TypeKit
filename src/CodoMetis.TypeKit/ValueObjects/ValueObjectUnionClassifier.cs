#if NET11_0_OR_GREATER
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.CompilerServices;

namespace CodoMetis.TypeKit.ValueObjects;

/// <summary>
/// Reads a C# 15 union whose cases include a value object or a closed set as the same union over the wrapped
/// types reads: <c>options.TypeClassifiers.Add(new ValueObjectUnionClassifier())</c>.
/// </summary>
/// <remarks>
/// <para>
/// System.Text.Json reads a union by the JSON token each case takes, and gives a case with a converter of its
/// own every token, so beside a value object another case's token is ambiguous: <c>union(OrderId, int)</c>
/// reads no number, where <c>union(Guid, int)</c> reads both. This classifier says which tokens each case
/// takes. A value object takes what its wrapped type writes under the options, a closed set a string, and
/// every other case what the serializer's own schema of it says, so the options' number handling and a
/// converter that describes itself (<see cref="IDescribedJsonConverter"/>, <see cref="JsonSchemaDescriptions"/>)
/// count as they do in a JSON Schema of the type.
/// </para>
/// <para>
/// It answers only what it knows. A token two cases take, or none, is no case: the serializer refuses the
/// document with a <see cref="JsonException"/> that names the union and the token's kind. A case whose
/// converter says nothing of what it writes takes every token, as it does without this classifier. Two cases
/// that are both JSON objects are not told apart by their properties.
/// </para>
/// <para>
/// It takes a union with at least one value object or closed set among its cases and leaves every other
/// union to the serializer. A union can name it instead:
/// <c>[JsonUnion(TypeClassifier = typeof(ValueObjectUnionClassifier))]</c>, which also settles the source
/// generator's SYSLIB1227.
/// </para>
/// </remarks>
public sealed class ValueObjectUnionClassifier : JsonTypeClassifierFactory
{
    /// <inheritdoc />
    public override bool CanClassify(JsonTypeClassifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Kind == JsonTypeClassifierKind.Union && context.UnionCases.Any(@case => UnionCaseTokens.IsGenerated(@case.CaseType));
    }

    /// <inheritdoc />
    public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);

        if (context.Kind != JsonTypeClassifierKind.Union)
            throw new InvalidOperationException($"{nameof(ValueObjectUnionClassifier)} classifies a union's cases, and '{context.DeclaringType}' is not a union.");

        // One slot per token kind: the one case that takes it, or none where no case or several do.
        Type? text = null, number = null, boolean = null, @object = null, array = null;
        var shared = JsonTokens.None;

        foreach (var @case in context.UnionCases)
        {
            var takes = UnionCaseTokens.Of(@case.CaseType, options);

            Claim(JsonTokens.String, ref text);
            Claim(JsonTokens.Number, ref number);
            Claim(JsonTokens.Boolean, ref boolean);
            Claim(JsonTokens.Object, ref @object);
            Claim(JsonTokens.Array, ref array);

            void Claim(JsonTokens kind, ref Type? slot)
            {
                if ((takes & kind) == 0) return;

                if (slot is null && (shared & kind) == 0) slot = @case.CaseType;
                else
                {
                    slot = null;
                    shared |= kind;
                }
            }
        }

        return (ref reader) => reader.TokenType switch
        {
            JsonTokenType.String => text,
            JsonTokenType.Number => number,
            JsonTokenType.True or JsonTokenType.False => boolean,
            JsonTokenType.StartObject => @object,
            JsonTokenType.StartArray => array,
            _ => null,
        };
    }
}

/// <summary>The kinds of JSON token a value starts with, null aside: the serializer reads a null as the union with no case.</summary>
[Flags]
internal enum JsonTokens
{
    None = 0,
    String = 1,
    Number = 2,
    Boolean = 4,
    Object = 8,
    Array = 16,
    All = String | Number | Boolean | Object | Array,
}

/// <summary>
/// Which tokens a union's case takes under the options, read from what the case writes: the JSON Schema of the
/// case, with each described converter's word in it (<see cref="DescribedJsonSchema"/>). No table of types here.
/// </summary>
internal static class UnionCaseTokens
{
    /// <summary>Whether the generators made <paramref name="caseType"/>, or the value a <see cref="Nullable{T}"/> case holds: a value object or a closed set, told by its attribute and never by its interfaces.</summary>
    public static bool IsGenerated(Type caseType)
    {
        var type = Nullable.GetUnderlyingType(caseType) ?? caseType;

        return type.GetCustomAttribute<GeneratedValueObjectAttribute>(inherit: false) is { } valueObject && valueObject.ValueObjectType == type
            || type.GetCustomAttribute<GeneratedClosedSetAttribute>(inherit: false) is { } set && set.SetType == type;
    }

    public static JsonTokens Of(Type caseType, JsonSerializerOptions options)
    {
        var type = Nullable.GetUnderlyingType(caseType) ?? caseType;

        if (type.GetCustomAttribute<GeneratedValueObjectAttribute>(inherit: false) is { } valueObject && valueObject.ValueObjectType == type)
        {
            return JsonSchemaDescription.For(type, options) switch
            {
                // Another converter was put in charge of the value object, and says nothing of what it writes.
                null => JsonTokens.All,
                { Schema: { } schema } => Of(schema),
                // The generated converter: what the wrapped type's contract writes, the contract it reads through,
                // which a source-generated context need not list.
                { SameAsType: var wrapped } when wrapped == valueObject.WrappedType => valueObject.Accept(new WrappedTokens(options)),
                { SameAsType: var other } => OfContract(other!, options),
            };
        }

        return JsonSchemaDescription.For(type, options) switch
        {
            { Schema: { } schema } => Of(schema),
            { SameAsType: { } other } => OfContract(other, options),
            null => OfContract(type, options),
            // A description is a schema or another type's; one that is neither says nothing.
            _ => JsonTokens.All,
        };
    }

    private static JsonTokens OfContract(Type type, JsonSerializerOptions options) => Of(options.GetTypeInfo(type));

    private static JsonTokens Of(JsonTypeInfo contract) =>
        // A union inside a union has no schema to read tokens from that its own cases would not repeat.
        contract.Kind == JsonTypeInfoKind.Union ? JsonTokens.All : Of(contract.GetJsonSchemaAsNode(DescribedJsonSchema.ExporterOptions()));

    private sealed class WrappedTokens(JsonSerializerOptions options) : IValueObjectVisitor<JsonTokens>
    {
        public JsonTokens Visit<TValueObject, T>()
            where TValueObject : IValueObject<TValueObject, T>, IValueObjectMaterializer<TValueObject, T>
            where T : notnull =>
            Of(GeneratedJson.TypeInfo(options, BuiltInConverters.For<T>()));
    }

    /// <summary>
    /// The tokens a JSON Schema admits, by its <c>type</c>, else by the values of its <c>enum</c> or
    /// <c>const</c>, else by its <c>anyOf</c> or <c>oneOf</c> branches, the typed ones where there are any. A
    /// schema that says none of these, the boolean <c>true</c> a converter of one's own gets included, admits
    /// every token.
    /// </summary>
    internal static JsonTokens Of(JsonNode? schema)
    {
        if (schema is JsonValue boolean) return boolean.TryGetValue<bool>(out var any) && !any ? JsonTokens.None : JsonTokens.All;
        if (schema is not JsonObject keywords) return JsonTokens.All;

        if (keywords["type"] is { } type)
        {
            return type switch
            {
                JsonArray names => names.Aggregate(JsonTokens.None, (tokens, name) => tokens | Named(name)),
                _ => Named(type),
            };
        }

        if (keywords["enum"] is JsonArray values) return values.Aggregate(JsonTokens.None, (tokens, value) => tokens | OfValue(value));
        if (keywords.TryGetPropertyValue("const", out var constant)) return OfValue(constant);

        if ((keywords["anyOf"] ?? keywords["oneOf"]) is JsonArray branches)
        {
            // A branch that lists values beside one that names a type is the type's exceptions, not a token of
            // its own: a double under named floating-point literals is a number or one of "NaN", "Infinity" and
            // "-Infinity", and the serializer gives it the number alone, so a string beside it stays the string's.
            var typed = branches.Where(branch => branch is not JsonObject listed || !Lists(listed)).ToArray();
            return (typed.Length > 0 ? typed : [.. branches]).Aggregate(JsonTokens.None, (tokens, branch) => tokens | Of(branch));
        }

        return JsonTokens.All;
    }

    /// <summary>Whether a schema says its values one by one and names no type.</summary>
    private static bool Lists(JsonObject schema) => !schema.ContainsKey("type") && (schema.ContainsKey("enum") || schema.ContainsKey("const"));

    private static JsonTokens Named(JsonNode? name) => name is JsonValue value && value.TryGetValue<string>(out var text)
        ? text switch
        {
            "string" => JsonTokens.String,
            "number" or "integer" => JsonTokens.Number,
            "boolean" => JsonTokens.Boolean,
            "object" => JsonTokens.Object,
            "array" => JsonTokens.Array,
            "null" => JsonTokens.None,
            _ => JsonTokens.All,
        }
        : JsonTokens.All;

    private static JsonTokens OfValue(JsonNode? value) => value?.GetValueKind() switch
    {
        null or JsonValueKind.Null => JsonTokens.None,
        JsonValueKind.String => JsonTokens.String,
        JsonValueKind.Number => JsonTokens.Number,
        JsonValueKind.True or JsonValueKind.False => JsonTokens.Boolean,
        JsonValueKind.Object => JsonTokens.Object,
        JsonValueKind.Array => JsonTokens.Array,
        _ => JsonTokens.All,
    };
}
#endif
