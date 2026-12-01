using System.Buffers;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-082: the serializer's number converters, called directly, apply the options' number handling
/// on .NET 11 and none on .NET 10; on both, only the serializer applies a handling the contract sets for itself.
/// </summary>
public sealed class KB082
{
    private static string Written<T>(JsonConverter<T> converter, T value, JsonNumberHandling handling)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) converter.Write(writer, value, new JsonSerializerOptions { NumberHandling = handling });
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string Read<T>(JsonConverter<T> converter, string json, JsonNumberHandling handling)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();

        try
        {
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{converter.Read(ref reader, typeof(T), new JsonSerializerOptions { NumberHandling = handling })}");
        }
        catch (InvalidOperationException)
        {
            return "refused";
        }
    }

    [Fact]
    public void A_number_converter_called_directly_applies_the_options_number_handling_on_NET_11_only()
    {
#if NET11_0_OR_GREATER
        const string asString = "\"1\"", fromString = "1", named = "\"NaN\"";
#else
        const string asString = "1", fromString = "refused", named = "";
#endif
        Written(JsonMetadataServices.DoubleConverter, 1.0, JsonNumberHandling.WriteAsString).ShouldBe(asString);
        Written(JsonMetadataServices.Int32Converter, 1, JsonNumberHandling.WriteAsString).ShouldBe(asString);
        Written(JsonMetadataServices.HalfConverter, (Half)1, JsonNumberHandling.WriteAsString).ShouldBe(asString);
        Read(JsonMetadataServices.Int32Converter, "\"1\"", JsonNumberHandling.AllowReadingFromString).ShouldBe(fromString);

        if (named.Length > 0) Written(JsonMetadataServices.DoubleConverter, double.NaN, JsonNumberHandling.AllowNamedFloatingPointLiterals).ShouldBe(named);
        else Should.Throw<ArgumentException>(() => Written(JsonMetadataServices.DoubleConverter, double.NaN, JsonNumberHandling.AllowNamedFloatingPointLiterals));
    }

#if NET11_0_OR_GREATER
    [Fact]
    public void The_converters_of_the_number_types_NET_11_adds_do_the_same()
    {
        Written(JsonMetadataServices.Decimal128Converter, System.Numerics.Decimal128.One, JsonNumberHandling.WriteAsString).ShouldBe("\"1\"");
        Written(JsonMetadataServices.BFloat16Converter, System.Numerics.BFloat16.One, JsonNumberHandling.WriteAsString).ShouldBe("\"1\"");
        Read(JsonMetadataServices.Decimal32Converter, "\"1.50\"", JsonNumberHandling.AllowReadingFromString).ShouldBe("1.50");
        Read(JsonMetadataServices.Decimal64Converter, "\"1\"", JsonNumberHandling.Strict).ShouldBe("refused");
    }
#endif

    [Fact]
    public void Only_the_serializer_applies_a_handling_the_contract_sets_for_itself()
    {
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { contract => { if (contract.Type == typeof(double)) contract.NumberHandling = JsonNumberHandling.WriteAsString; } } },
        };

        JsonSerializer.Serialize(1.0, options).ShouldBe("\"1\"");
        Written((JsonConverter<double>)options.GetTypeInfo(typeof(double)).Converter, 1.0, options.NumberHandling).ShouldBe("1");
    }
}
