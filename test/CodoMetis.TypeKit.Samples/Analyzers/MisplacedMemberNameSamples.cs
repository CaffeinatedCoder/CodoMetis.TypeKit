using System.Text.Json;
using CodoMetis.TypeKit.ClosedSets;

namespace ReadmeSamples.Analyzers.MisplacedMemberName;

#pragma warning disable CMTK0015 // what the sample shows the rule reporting
// sample: CodoMetis.TypeKit.Analyzers/cmtk0015
public enum Stage
{
    Draft,
    [MemberName("in-review")] InReview,   // CMTK0015: Stage is no closed set, so the name is still InReview
}
// end sample
#pragma warning restore CMTK0015

/// <summary>What the README says of the attribute where the rule reports it.</summary>
public sealed class MisplacedMemberNameTests
{
    [Fact]
    public void On_an_enum_s_member_the_name_changes_nothing()
    {
        Stage.InReview.ToString().ShouldBe("InReview");
        Enum.TryParse<Stage>("in-review", out _).ShouldBeFalse();
        JsonSerializer.Serialize(Stage.InReview, new JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }).ShouldBe("\"InReview\"");
    }
}
