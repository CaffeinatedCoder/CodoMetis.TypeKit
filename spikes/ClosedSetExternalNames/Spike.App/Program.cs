using Spike.App;

Console.WriteLine("== A: [MemberName] on the field ==");
foreach (var row in Status.Seen()) Console.WriteLine("seen: " + row.Replace("\n", "\\n"));

Status[] all = [Status.Open, Status.InProgress, Status.Shipped, Status.Cancelled, Status.Awkward, Status.Raw, Status.@default, Status.SentBack];
foreach (var member in all)
{
    var back = Status.TryParse(member.Name, out var parsed) && ReferenceEquals(parsed, member);
    Console.WriteLine($"name: {member.Name.Replace("\n", "\\n")} | reads back as itself: {back}");
}

Console.WriteLine("the field's name of a renamed member parses: " + Status.TryParse("InProgress", out _));
Console.WriteLine("awkward name is exactly the declared one: " + (Status.Awkward.Name == "say \"hi\" \\ back\nline two é中😀 {0} {{x}}"));

Console.WriteLine("== B, C: a constructor argument ==");
foreach (var row in Priority.Seen()) Console.WriteLine("seen: " + row);
Console.WriteLine($"two members, one key: {Priority.High.Key} and {Priority.Urgent.Key}; one label: {Priority.Low.Label} and {Priority.Urgent.Label}");
