using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Candidate;
using Old;

static void Check(string name, Func<string> body)
{
    try { Console.WriteLine($"{name}={body()}"); }
    catch (Exception e) { Console.WriteLine($"{name}=THREW {e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}"); }
}

const string Document = """{"Code":"ABC","Note":null,"Address":{"Street":"Main"}}""";

Console.WriteLine($"runtime={Environment.Version.Major} aot={!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported}");

// 1. A context compiled here, against the net11.0 asset: the open generic attribute.
Check("context-read", () => JsonSerializer.Deserialize(Document, AppJson.Default.Request)!.ToString());
Check("context-write", () => JsonSerializer.Serialize(new Request(Patch<Code>.Of(new("ABC")), Patch<string>.Null(), Patch<Address>.Of(new() { Street = "Main" })), AppJson.Default.Request));
Check("context-refused", () => JsonSerializer.Deserialize("""{"Code":"abc"}""", AppJson.Default.Request)!.ToString());
// The same, in a context that does not list Address: does the open converter make the generator list T?
Check("context-unlisted-class", () => JsonSerializer.Deserialize(Document, BareJson.Default.Request)!.ToString());
Check("context-int", () => JsonSerializer.Deserialize("""{"Count":3}""", BareJson.Default.Counted)!.ToString());

// 2. The reflection resolver: a patch as the root, so the serializer's own converters for the record stay out of it,
// then the record, whose constructor converter has no native code under Native AOT whatever its properties are.
Check("reflection-root-read", () => Reflection.ReadRoot("\"ABC\""));
Check("reflection-root-write", () => Reflection.WriteRoot());
Check("reflection-read", () => Reflection.Read(Document));
Check("reflection-write", () => Reflection.Write());

// 3. A context compiled in a net10.0 library, against the net10.0 asset, running on the net11.0 one.
Check("old-context-read", () => JsonSerializer.Deserialize(Document, OldJson.Default.OldRequest)!.ToString());

public sealed record Request(Patch<Code> Code, Patch<string> Note, Patch<Address> Address);

public sealed record Counted(Patch<int> Count);

[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(Address))]
internal partial class AppJson : JsonSerializerContext;

[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(Counted))]
internal partial class BareJson : JsonSerializerContext;

internal static class Reflection
{
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Measures the reflection resolver.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Measures the reflection resolver.")]
    public static string ReadRoot(string json) => JsonSerializer.Deserialize<Patch<Code>>(json).ToString();

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Measures the reflection resolver.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Measures the reflection resolver.")]
    public static string WriteRoot() => JsonSerializer.Serialize(Patch<Code>.Of(new("ABC")));

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Measures the reflection resolver.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Measures the reflection resolver.")]
    public static string Read(string json) => JsonSerializer.Deserialize<Request>(json)!.ToString();

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Measures the reflection resolver.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Measures the reflection resolver.")]
    public static string Write() => JsonSerializer.Serialize(new Request(Patch<Code>.Of(new("ABC")), Patch<string>.Null(), Patch<Address>.Of(new() { Street = "Main" })));
}
