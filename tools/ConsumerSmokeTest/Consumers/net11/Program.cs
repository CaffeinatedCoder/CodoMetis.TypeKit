// The net11 consumer's third project: a console on net11.0, woven by the Generators package at C# 15, that declares a
// validated value object whose error is a union and checks its case with the Testing package's net11.0 asset
// (issue 210, design/adr/0141).
using CodoMetis.TypeKit;
using CodoMetis.TypeKit.Testing;
using CodoMetis.TypeKit.ValueObjects;

SlugTooLong tooLong = Slug.Create("much-too-long").ShouldBeError().ShouldBeCase<SlugTooLong>();
Console.WriteLine($"case=SlugTooLong:{tooLong.Length}");

try
{
    Slug.Create("").ShouldBeError().ShouldBeCase<SlugTooLong>();
    Console.WriteLine("case-failed=nothing");
}
catch (TypeKitAssertionException failure)
{
    Console.WriteLine($"case-failed={failure.Message}");
}

public sealed record SlugBlank;

public sealed record SlugTooLong(int Length);

public union SlugFault(SlugBlank, SlugTooLong);

public readonly partial record struct Slug : IValidatedValue<Slug, string, SlugFault>
{
    public static Result<Slug, SlugFault> Create(string value) =>
        value.Length == 0 ? Result.Error<SlugFault>(new SlugBlank())
      : value.Length > 8 ? Result.Error<SlugFault>(new SlugTooLong(value.Length))
      : new Slug(value);
}
