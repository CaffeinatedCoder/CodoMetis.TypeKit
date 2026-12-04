using Metalama.Framework.Advising;
using Metalama.Framework.Aspects;
using Metalama.Framework.Code;
using Metalama.Framework.Code.SyntaxBuilders;
using Metalama.Framework.Diagnostics;

namespace Spike.Generators;

[CompileTime]
internal sealed class Seen
{
    public required IField  Field       { get; init; }
    public required bool    Declared    { get; init; }   // whether [MemberName] is on the field
    public required string? Attribute   { get; init; }   // its argument, as the compiler folded it
    public required string  Initializer { get; init; }   // the field initializer, which is all the aspect has of a constructor argument
    public string Name => Declared ? Attribute! : Field.Name;
}

/// <summary>
/// Gives each member a <c>Name</c>: the argument of <c>[MemberName]</c> where the field carries one, the
/// field's name where it does not. Refuses what a declared name must not be, at compile time. Also
/// writes out what it could see of each declaration, for the README's table.
/// </summary>
internal sealed class NameAspect : TypeAspect
{
    private static readonly DiagnosticDefinition<(INamedType, string, string)> Invalid   = new("SPIKE101", Severity.Error, "'{0}.{1}' declares a name that {2}.");
    private static readonly DiagnosticDefinition<(INamedType, string, string, string)> Collision = new("SPIKE102", Severity.Error, "'{0}.{1}' has the name of '{0}.{2}' ({3}).");

#pragma warning disable CS0649, CS8618
    [Template] public string _name;
#pragma warning restore CS0649, CS8618

    public override void BuildAspect(IAspectBuilder<INamedType> builder)
    {
        var target = builder.Target;
        var attribute = (INamedType)TypeFactory.GetType(typeof(MemberNameAttribute));

        var seen = target.Fields
                         .Where(f => f.IsStatic && f.Accessibility == Accessibility.Public && f.Type.Equals(target))
                         .Select(f =>
                         {
                             var declared = f.Attributes.FirstOrDefault(a => a.Type.Equals(attribute));
                             return new Seen
                             {
                                 Field = f,
                                 Declared = declared is not null,
                                 Attribute = declared?.ConstructorArguments[0].Value as string,
                                 Initializer = f.InitializerExpression is ISourceExpression source ? source.AsString : "<none>",
                             };
                         })
                         .ToList();

        var refused = false;
        foreach (var member in seen.Where(m => m.Declared))
        {
            var reason = member.Attribute is null ? "is null"
                       : member.Attribute.Length == 0 ? "is empty"
                       : member.Attribute.Trim() != member.Attribute ? "starts or ends with white space"
                       : null;
            if (reason is null) continue;
            builder.Diagnostics.Report(Invalid.WithArguments((target, member.Field.Name, reason)), member.Field);
            refused = true;
        }

        if (!refused)
        {
            for (var index = 1; index < seen.Count; index++)
            {
                foreach (var earlier in seen.Take(index))
                {
                    var ordinal = string.Equals(seen[index].Name, earlier.Name, StringComparison.Ordinal);
                    if (!ordinal && !string.Equals(seen[index].Name, earlier.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    builder.Diagnostics.Report(Collision.WithArguments((target, seen[index].Field.Name, earlier.Field.Name, ordinal ? "the same name" : "differs only in case")), seen[index].Field);
                    refused = true;
                    break;
                }
            }
        }

        if (refused) { builder.SkipAspect(); return; }

        builder.Tags = seen;
        builder.IntroduceField(nameof(_name), IntroductionScope.Instance, OverrideStrategy.Fail, f => { f.Accessibility = Accessibility.Private; f.InitializerExpression = ExpressionFactory.Parse("null!"); });
        builder.IntroduceProperty(nameof(NameTemplate), buildProperty: p => { p.Name = "Name"; p.Accessibility = Accessibility.Public; });
        builder.IntroduceMethod(nameof(TryParseTemplate), IntroductionScope.Static, OverrideStrategy.Fail, m => { m.Name = "TryParse"; m.Accessibility = Accessibility.Public; m.Parameters[1].Type = target.ToNullable(); });
        builder.IntroduceMethod(nameof(SeenTemplate), IntroductionScope.Static, OverrideStrategy.Fail, m => { m.Name = "Seen"; m.Accessibility = Accessibility.Public; });
        builder.AddInitializer(nameof(NamesInitializerTemplate), InitializerKind.BeforeTypeConstructor);
    }

    [Template]
    public string NameTemplate => meta.This._name;

    [Template]
    public static void NamesInitializerTemplate()
    {
        var seen = (List<Seen>)meta.Tags.Source!;
        foreach (var member in seen)
        {
            member.Field.Value!._name = member.Name;
        }
    }

    [Template]
    public static bool TryParseTemplate(string? name, out dynamic? member)
    {
        var seen = (List<Seen>)meta.Tags.Source!;
        foreach (var candidate in seen)
        {
            if (name == candidate.Name)
            {
                member = candidate.Field.Value;
                return true;
            }
        }

        member = null;
        return false;
    }

    /// <summary>What the aspect saw at compile time, per member: the field, the attribute's folded argument, the initializer's text.</summary>
    [Template]
    public static string[] SeenTemplate()
    {
        var seen = (List<Seen>)meta.Tags.Source!;
        var rows = new List<string>();
        foreach (var member in seen)
        {
            rows.Add(member.Field.Name + " | " + (member.Declared ? "[" + member.Attribute + "]" : "<no attribute>") + " | " + member.Initializer);
        }

        return rows.ToArray();
    }
}
