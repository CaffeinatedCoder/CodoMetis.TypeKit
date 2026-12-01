using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CodoMetis.TypeKit.CompilerServices;

namespace Candidate;

public enum PatchState { Absent, Null, Value }

#if NET11_0_OR_GREATER
[JsonConverter(typeof(PatchJsonConverter<>))]
#else
[JsonConverter(typeof(PatchJsonConverterFactory))]
#endif
public readonly record struct Patch<T> where T : notnull
{
    private readonly T?         _value;
    private readonly PatchState _state;

#if !NET11_0_OR_GREATER
    static Patch() => PatchJsonConverterFactory.Register(typeof(Patch<T>), new PatchJsonConverter<T>());
#endif

    internal Patch(T? value, PatchState state) { _value = value; _state = state; }

    public PatchState State => _state;

    public static Patch<T> Null() => new(default, PatchState.Null);

    public static Patch<T> Of(T value) => new(value, PatchState.Value);

    public bool TryGetValue([NotNullWhen(true)] out T? value) { value = _value; return _state == PatchState.Value; }

    public override string ToString() => _state == PatchState.Value ? $"Value({_value})" : _state.ToString();
}

#if PUBLIC_CONVERTER
public
#else
internal
#endif
sealed class PatchJsonConverter<T> : JsonConverter<Patch<T>> where T : notnull
{
    public override bool HandleNull => true;

    public override Patch<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? Patch<T>.Null() : Patch<T>.Of(JsonSerializer.Deserialize(ref reader, Contract(options))!);

    public override void Write(Utf8JsonWriter writer, Patch<T> value, JsonSerializerOptions options)
    {
        if (value.State == PatchState.Absent) throw new NotSupportedException("absent");
        if (value.TryGetValue(out var inner)) JsonSerializer.Serialize(writer, inner, Contract(options));
        else writer.WriteNullValue();
    }

    // As the package's: the options' own contract, else the type's own converter or a built-in one.
    private static JsonTypeInfo<T> Contract(JsonSerializerOptions options) =>
        options.TryGetTypeInfo(typeof(T), out var info) ? (JsonTypeInfo<T>)info : GeneratedJson.TypeInfo<T>(options, BuiltIn());

    private static JsonConverter<T>? BuiltIn() => (JsonConverter<T>?)(object?)(
        typeof(T) == typeof(string) ? JsonMetadataServices.StringConverter
      : typeof(T) == typeof(int) ? JsonMetadataServices.Int32Converter
      : (JsonConverter?)null);
}

/// <summary>Public on both targets, since a context compiled against the net10.0 asset names it.</summary>
public sealed class PatchJsonConverterFactory : JsonConverterFactory
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, JsonConverter> Registry = new();

    internal static void Register(Type patch, JsonConverter converter) => Registry[patch] = converter;

    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Patch<>);

#if !NET11_0_OR_GREATER
    [UnconditionalSuppressMessage("Trimming", "IL2059", Justification = "spikes/MergePatch.")]
#endif
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
#if !NET11_0_OR_GREATER
        RuntimeHelpers.RunClassConstructor(typeToConvert.TypeHandle);
#endif
        return Registry.TryGetValue(typeToConvert, out var converter)
            ? converter
            : throw new NotSupportedException($"{typeToConvert} registered no JSON converter: its static constructor did not run.");
    }
}

/// <summary>A value object's shape: its own closed converter, which refuses lower case.</summary>
[JsonConverter(typeof(CodeJsonConverter))]
public readonly record struct Code(string Text)
{
    public override string ToString() => Text;
}

public sealed class CodeJsonConverter : JsonConverter<Code>
{
    public override Code Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() is { } text && text == text.ToUpperInvariant() ? new Code(text) : throw new JsonException("Code refused the JSON value.");

    public override void Write(Utf8JsonWriter writer, Code value, JsonSerializerOptions options) => writer.WriteStringValue(value.Text);
}

/// <summary>A class of the application's, which a context lists.</summary>
public sealed class Address
{
    public string Street { get; set; } = "";

    public override string ToString() => Street;
}
