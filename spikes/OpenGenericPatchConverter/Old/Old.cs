using System.Text.Json.Serialization;
using Candidate;

namespace Old;

public sealed record OldRequest(Patch<Code> Code, Patch<string> Note, Patch<Address> Address);

[JsonSerializable(typeof(OldRequest))]
[JsonSerializable(typeof(Address))]
public partial class OldJson : JsonSerializerContext;
