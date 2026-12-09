using System.ComponentModel;
using System.Text.Json.Serialization;
using CodoMetis.TypeKit.ClosedSets;
using CodoMetis.TypeKit.CompilerServices;
using Metalama.Framework.Aspects;
using Metalama.Framework.Code;

namespace CodoMetis.TypeKit.Generators;

/// <summary>What the fabric and the aspect know about closed sets: a class implementing <c>IClosedSet&lt;TSelf&gt;</c>, directly or through another interface.</summary>
[CompileTime]
internal static class ClosedSetTypes
{
    public static bool IsClosedSet(INamedType type) =>
        type.TypeKind == TypeKind.Class && Marker(type) is not null;

    /// <summary>The <c>IClosedSet&lt;TSelf&gt;</c> the type implements, or null.</summary>
    public static INamedType? Marker(INamedType type) =>
        type.AllImplementedInterfaces.FirstOrDefault(i => i.IsGeneric && i.Definition.Equals(TypeFactory.GetNamedType(typeof(IClosedSet<>))));

    /// <summary>The members: every public static readonly field of the set's own type, in declaration order.</summary>
    public static IReadOnlyList<IField> Members(INamedType type) =>
        [.. type.Fields.Where(f => f.IsStatic && f.Accessibility == Accessibility.Public && f.Type.Equals(type) && f.Writeability == Writeability.ConstructorOnly)];

    /// <summary>The set's name with its containing types, dotted: <c>Order.Status</c> for a set nested in <c>Order</c>.</summary>
    public static string NestingChain(INamedType set) =>
        set.DeclaringType is { } declaring ? NestingChain(declaring) + "." + set.Name : set.Name;

    /// <summary>The expression that makes <c>All</c>: the members in declaration order, wrapped read-only.</summary>
    /// <remarks>
    /// A symbol's name has no <c>@</c>, so a member declared <c>@default</c> was written
    /// <c>KeywordMode.default</c>, which does not parse, and the template failed with LAMA0041 naming none of
    /// the user's code (#361). <see cref="Identifier"/> writes it back.
    /// </remarks>
    public static string AllExpression(INamedType set, IReadOnlyList<IField> members) =>
        $"global::System.Array.AsReadOnly(new {ValueObjectTypes.SourceName(set)}[] {{ {string.Join(", ", members.Select(member => $"{ValueObjectTypes.SourceName(set)}.{Identifier(member.Name)}"))} }})";

    /// <summary>
    /// <paramref name="name"/> as C# writes it as an identifier: with <c>@</c> where it is a reserved
    /// keyword, and as it is anywhere else, so the code the README shows for a set stays the code a person
    /// would write. A contextual keyword (<c>record</c>, <c>var</c>, <c>async</c>) is an identifier after a
    /// dot and needs none.
    /// </summary>
    /// <remarks>
    /// The reserved keywords of C#. Every keyword the language added after 1.0 is contextual, so that
    /// existing identifiers keep compiling, and this list has not grown. A pattern, not a set held in a
    /// static field, which compile-time code may not keep (CompileTimeStaticStateTests).
    /// </remarks>
    public static string Identifier(string name) =>
        name is "abstract" or "as" or "base" or "bool" or "break" or "byte" or "case" or "catch" or "char" or "checked"
             or "class" or "const" or "continue" or "decimal" or "default" or "delegate" or "do" or "double" or "else"
             or "enum" or "event" or "explicit" or "extern" or "false" or "finally" or "fixed" or "float" or "for"
             or "foreach" or "goto" or "if" or "implicit" or "in" or "int" or "interface" or "internal" or "is" or "lock"
             or "long" or "namespace" or "new" or "null" or "object" or "operator" or "out" or "override" or "params"
             or "private" or "protected" or "public" or "readonly" or "ref" or "return" or "sbyte" or "sealed" or "short"
             or "sizeof" or "stackalloc" or "static" or "string" or "struct" or "switch" or "this" or "throw" or "true"
             or "try" or "typeof" or "uint" or "ulong" or "unchecked" or "unsafe" or "ushort" or "using" or "virtual"
             or "void" or "volatile" or "while"
            ? "@" + name
            : name;

    /// <summary>
    /// The names of what the generators introduce into the set itself, read from what they introduce
    /// (<see cref="GeneratedMembers.OfClosedSet"/>); nothing else in it may have one (CMTK1011, CMTK1021).
    /// </summary>
    public static IReadOnlyList<string> GeneratedNames(INamedType set) =>
        [.. GeneratedMembers.OfClosedSet(set, Members(set).Count, everyCondition: true).Select(member => member.Name).Distinct()];

    /// <summary>
    /// The name of <paramref name="member"/>'s parameter of <c>Match</c>: its own, with the first letter
    /// lower-cased. A keyword is escaped where the code is written, so <c>New</c> is <c>@new:</c> at a
    /// call. The analyzer's CMTK0012 names the arguments by the same rule.
    /// </summary>
    public static string ParameterName(IField member) => char.ToLowerInvariant(member.Name[0]) + member.Name[1..];

    /// <summary>The <c>[MemberName]</c> on <paramref name="field"/>, or null.</summary>
    public static IAttribute? DeclaredName(IField field) =>
        field.Attributes.FirstOrDefault(attribute => attribute.Type.Equals(TypeFactory.GetNamedType(typeof(MemberNameAttribute))));

    /// <summary>
    /// The member's name: what its <c>[MemberName]</c> declares, as the constant the compiler made of the
    /// argument, or the field's name where it declares none. Every generated entry point reads this and
    /// nothing else, so a member has one name in parsing, JSON, the column and the document.
    /// </summary>
    public static string NameOf(IField member) =>
        DeclaredName(member) is { } declared ? declared.ConstructorArguments[0].Value as string ?? "" : member.Name;

    /// <summary>
    /// The member's name as the argument a JSON read compares the token with: a UTF-8 literal
    /// (<c>"Open"u8</c>), which <c>Utf8JsonReader.ValueTextEquals</c> compares as bytes, and which costs
    /// nothing to make. A name that is not well-formed UTF-16 (a lone surrogate) has no UTF-8 form and no
    /// such literal compiles, so it is a string literal, which the reader transcodes on each comparison.
    /// Every character outside printable ASCII is written as its escape, so a name may hold anything.
    /// </summary>
    public static string JsonNameLiteral(IField member)
    {
        var name = NameOf(member);
        var literal = new System.Text.StringBuilder(name.Length + 4).Append('"');
        var wellFormed = true;
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsHighSurrogate(c) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
            {
                Escape(literal, c);
                Escape(literal, name[++i]);
                continue;
            }

            if (char.IsSurrogate(c)) wellFormed = false;

            if (c is '"' or '\\') literal.Append('\\').Append(c);
            else if (c is >= ' ' and <= '~') literal.Append(c);
            else Escape(literal, c);
        }

        return literal.Append('"').Append(wellFormed ? "u8" : "").ToString();

        static void Escape(System.Text.StringBuilder literal, char c) =>
            literal.Append('\\').Append('u').Append(((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Why a declared name cannot be a member's, or null: null and empty are no name, and one with white
    /// space around it never arrives in a header, whose value the server reads without it (KB-093).
    /// </summary>
    public static string? DeclaredNameProblem(IField member)
    {
        if (DeclaredName(member) is not { } declared) return null;

        return declared.ConstructorArguments[0].Value switch
        {
            null => "declares a null name with the MemberName attribute; give it a name, or remove the attribute to keep the field's",
            "" => "declares an empty name with the MemberName attribute; give it a name, or remove the attribute to keep the field's",
            string name when char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[name.Length - 1]) => "declares a name that starts or ends with white space, which a header never delivers; remove the white space",
            _ => null,
        };
    }

    /// <summary>
    /// Each member that collides with one declared before it, with that one and why: by
    /// <c>TryParse(name, ignoreCase: true)</c>'s comparison (<see cref="StringComparison.OrdinalIgnoreCase"/>)
    /// of their names (<see cref="NameOf"/>), by <see cref="ParameterName"/>, the transform that names
    /// <c>Match</c>'s parameters after the fields, or by both.
    /// The reason holds <c>{0}</c> where the earlier member is named. The two transforms differ: the
    /// Kelvin sign (U+212A) lower-cases to <c>k</c>, so it names the same parameter as <c>K</c>, while
    /// ignoring case ordinally keeps the two apart (it upper-cases, and the sign has no upper case of
    /// its own).
    /// </summary>
    /// <remarks>
    /// <c>Declared</c> is whether either name was declared with <c>[MemberName]</c>: the collision is then
    /// of what was declared (CMTK1024), and renaming a field does not end it. Where a declared name keeps two
    /// fields apart that differ only in case, their <c>Match</c> parameters still collide, and that alone is
    /// reported.
    /// </remarks>
    public static IEnumerable<(IField Member, IField Earlier, string Reason, bool Declared)> NameCollisions(IReadOnlyList<IField> members)
    {
        for (var index = 1; index < members.Count; index++)
        {
            var member = members[index];

            foreach (var earlier in members.Take(index))
            {
                var same  = string.Equals(NameOf(member), NameOf(earlier), StringComparison.Ordinal);
                var parse = same || string.Equals(NameOf(member), NameOf(earlier), StringComparison.OrdinalIgnoreCase);
                var match = string.Equals(ParameterName(member), ParameterName(earlier), StringComparison.Ordinal);

                if (!parse && !match) continue;

                if (parse && (DeclaredName(member) is not null || DeclaredName(earlier) is not null))
                {
                    yield return (member, earlier,
                        same ? "has the name {0} has, and one name is one member; change the name one of them declares with the MemberName attribute"
                             : "has a name that differs from the name of {0} only in case, which TryParse(name, ignoreCase: true) cannot tell apart; change the name one of them declares with the MemberName attribute",
                        true);
                    break;
                }

                yield return (member, earlier,
                    parse && match ? "differs from {0} only in case, which Match's parameters and TryParse(name, ignoreCase: true) cannot tell apart"
                    : parse ? "differs from {0} only in case, which TryParse(name, ignoreCase: true) cannot tell apart"
                    : $"gives Match the parameter name '{ParameterName(member)}' that {{0}} gives it too",
                    false);
                break;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="member"/> is initialized with <c>new</c> of the set where it is declared,
    /// and with nothing else: <c>new()</c>, <c>new(1, null)</c>, <c>new OrderStatus()</c>, each with an
    /// optional object initializer. Not <c>= Open</c>, which makes one instance two members whose names
    /// overwrite each other, nor <c>new OrderStatus().Canonical()</c> or any other expression that only
    /// starts with a creation, nor a call, nor no initializer at all, which leaves the member null until
    /// a static constructor runs.
    /// </summary>
    /// <remarks>
    /// Read from the initializer's source text, since the code model exposes no syntax kind. The type
    /// after <c>new</c> is compared by its last name; a <c>using</c> alias of the set is refused, which
    /// is loud and names the member.
    /// </remarks>
    public static bool IsCreatedWhereDeclared(IField member, INamedType set)
    {
        if (member.InitializerExpression is not ISourceExpression source) return false;

        var text = WithoutComments(source.AsString).Trim();
        if (text.Length <= 3 || !text.StartsWith("new", StringComparison.Ordinal) || IsIdentifierPart(text[3])) return false;

        var at = Skip(text, 3);
        if (at < text.Length && text[at] != '(' && text[at] != '{')
        {
            var nameStart = at;
            while (at < text.Length && (IsIdentifierPart(text[at]) || text[at] is '.' or ':' or '@')) at++;

            var typeName = text.Substring(nameStart, at - nameStart);
            if (typeName.Substring(typeName.LastIndexOfAny(['.', ':']) + 1).TrimStart('@') != set.Name) return false;

            at = Skip(text, at);
        }

        // An argument list, an object initializer, or both in that order, and then the end of the text.
        var groups = 0;
        if (at < text.Length && text[at] == '(') { at = Skip(text, AfterGroup(text, at)); groups++; }
        if (at < text.Length && text[at] == '{') { at = Skip(text, AfterGroup(text, at)); groups++; }

        return groups > 0 && at == text.Length;
    }

    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static int Skip(string text, int at)
    {
        while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
        return at;
    }

    /// <summary>The index after the bracket that closes the one at <paramref name="open"/>, past nested brackets and literals; the length when it never closes.</summary>
    private static int AfterGroup(string text, int open)
    {
        var depth = 0;
        for (var at = open; at < text.Length; at++)
        {
            switch (text[at])
            {
                case '(' or '{' or '[':
                    depth++;
                    break;
                case ')' or '}' or ']':
                    if (--depth == 0) return at + 1;
                    break;
                case '"' or '\'':
                    at = AfterLiteral(text, at);
                    break;
            }
        }

        return text.Length;
    }

    /// <summary>
    /// The index of the quote that ends the string or character literal starting at <paramref name="quote"/>,
    /// in each form C# writes one: ordinary, verbatim (<c>@"a ""b"""</c>), raw (<c>"""a "b" c"""</c>, with as
    /// many quotes as it opened with), and each of them interpolated, whose holes are code and may hold
    /// literals and brackets of their own. A <c>u8</c> suffix follows the closing quote and is no part of it.
    /// </summary>
    /// <remarks>
    /// A raw string read as an empty string followed by an ordinary one let a <c>)</c> inside it end the
    /// argument list, and the member was refused as not created with <c>new</c> (#362).
    /// </remarks>
    private static int AfterLiteral(string text, int quote)
    {
        if (text[quote] == '\'')
        {
            for (var at = quote + 1; at < text.Length; at++)
            {
                if (text[at] == '\\') { at++; continue; }
                if (text[at] == '\'') return at;
            }

            return text.Length;
        }

        var dollars  = 0;
        var verbatim = false;
        for (var before = quote - 1; before >= 0 && text[before] is '$' or '@'; before--)
        {
            if (text[before] == '$') dollars++;
            else verbatim = true;
        }

        var opening = Run(text, quote, '"');
        var raw     = !verbatim && opening >= 3;

        // "" is an empty string, and so is @"": the second quote ends it.
        if (!raw && !verbatim && opening == 2) return quote + 1;

        // The braces that open a hole: one in $"…" and $@"…", as many as the dollars in a raw string.
        var hole = dollars == 0 ? 0 : raw ? dollars : 1;

        for (var at = raw ? quote + opening : quote + 1; at < text.Length;)
        {
            var c = text[at];

            if (c == '"')
            {
                if (raw)
                {
                    var closing = Run(text, at, '"');
                    if (closing >= opening) return at + closing - 1;
                    at += closing;
                }
                else if (verbatim && at + 1 < text.Length && text[at + 1] == '"') at += 2;
                else return at;
            }
            else if (c == '\\' && !verbatim && !raw) at += 2;
            else if (hole > 0 && c == '{')
            {
                var braces = Run(text, at, '{');

                if (raw && braces < hole) at += braces;        // fewer than the dollars: content
                else if (!raw && braces >= 2) at += 2;         // {{ is a brace written out
                else at = AfterHole(text, at + (raw ? braces : 1), hole);
            }
            else at++;
        }

        return text.Length;
    }

    /// <summary>How many times <paramref name="c"/> is repeated from <paramref name="at"/>.</summary>
    private static int Run(string text, int at, char c)
    {
        var end = at;
        while (end < text.Length && text[end] == c) end++;
        return end - at;
    }

    /// <summary>The index after the braces that close the interpolation hole whose code starts at <paramref name="at"/>, past its own brackets and literals.</summary>
    private static int AfterHole(string text, int at, int closing)
    {
        var depth = 0;
        for (; at < text.Length; at++)
        {
            switch (text[at])
            {
                case '(' or '{' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                case '}':
                    if (depth == 0) return at + closing;
                    depth--;
                    break;
                case '"' or '\'':
                    at = AfterLiteral(text, at);
                    break;
            }
        }

        return text.Length;
    }

    /// <summary>The text with its <c>//</c> and <c>/* */</c> comments blanked, literals left as they are.</summary>
    private static string WithoutComments(string text)
    {
        var chars = text.ToCharArray();
        for (var at = 0; at < chars.Length; at++)
        {
            if (chars[at] is '"' or '\'')
            {
                at = AfterLiteral(text, at);
            }
            else if (chars[at] == '/' && at + 1 < chars.Length && chars[at + 1] is '/' or '*')
            {
                var block = chars[at + 1] == '*';
                var end = block ? text.IndexOf("*/", at + 2, StringComparison.Ordinal) : text.IndexOf('\n', at);
                end = end < 0 ? chars.Length : block ? end + 2 : end;
                for (var blank = at; blank < end; blank++) chars[blank] = ' ';
                at = end - 1;
            }
        }

        return new string(chars);
    }

    /// <summary>
    /// The members the generators introduce, written by hand: a property, field, event or nested type
    /// of a generated name, a method with a generated signature, an explicit implementation of
    /// <c>IClosedSet&lt;TSelf&gt;</c>, <c>IParsable&lt;TSelf&gt;</c> declared, or an attribute the
    /// generators put on the set. Each failed the aspect with a Metalama error naming no fix. An
    /// overload of another signature is the set's own and is kept, as is <c>ToString()</c>, the seam. A
    /// member of the set with a generated name is CMTK1021's, which says to rename it.
    /// </summary>
    /// <remarks>
    /// An explicit implementation of <c>IClosedSet&lt;TSelf&gt;</c> in an interface the set implements is the
    /// set's too: the generated <c>Name</c> and <c>TryParse</c> replaced an interface's without a word (#191,
    /// measured 2026-10-30). <c>IParsable&lt;TSelf&gt;</c> declared through an interface failed the aspect as
    /// declaring it does (LAMA0512).
    /// <para>
    /// A base class's count as the set's own (#205): its <c>Parse</c>, <c>TryParse</c>, <c>Match</c> or <c>All</c>,
    /// and an <c>IParsable&lt;TSelf&gt;</c> it implements, failed the aspect (LAMA0500, LAMA0503, LAMA0512) naming
    /// nothing the user wrote, in this project and from another (measured 2026-10-30). A member of a base the set cannot
    /// see, such as a private <c>_name</c> field or <c>Parse(string)</c>, is out of its sight and builds (#230).
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> GeneratedMembersDeclaredByHand(INamedType set, IReadOnlyList<IField> members)
    {
        var parsable = TypeFactory.GetNamedType(typeof(IParsable<>)).WithTypeArguments(set);
        var bases = ValueObjectDeclaration.SelfAndBases(set).Skip(1).ToList();

        // By what the aspect introduces and C#'s overloading rules (MemberIdentity, decision 128). The set's own
        // members are CMTK1021's, which says to rename them.
        List<string> found =
        [
            .. GeneratedMembers.OfClosedSet(set, members.Count)
                               .SelectMany(generated => ValueObjectDeclaration.SelfAndBases(set)
                                                                              .SelectMany(type => MemberIdentity.DeclaredInItsPlace(type, set, generated)
                                                                                                                .Where(declared => !(declared is IField field && members.Contains(field)))
                                                                                                                .Select(declared => ValueObjectDeclaration.DescribeDeclared(declared) + (type.Equals(set) ? "" : $" in its base type {type.ToDisplayString()}")))),
            .. ValueObjectDeclaration.GeneratedMemberAttributesWrittenByHand(set),
            .. ValueObjectDeclaration.ImplementationsOf(set, [TypeFactory.GetNamedType(typeof(IClosedSet<>))]),
            .. set.ImplementedInterfaces.Where(implemented => implemented.Equals(parsable)).Select(implemented => $"the interface {implemented.ToDisplayString()}"),
            .. set.ImplementedInterfaces.Where(implemented => implemented.AllImplementedInterfaces.Any(inherited => inherited.Equals(parsable))).Select(implemented => $"the interface {parsable.ToDisplayString()} in its interface {implemented.ToDisplayString()}"),
            .. bases.Where(type => type.ImplementedInterfaces.SelectMany(implemented => implemented.AllImplementedInterfaces.Prepend(implemented)).Any(inherited => inherited.Equals(parsable)))
                    .Select(type => $"the interface {parsable.ToDisplayString()} in its base type {type.ToDisplayString()}"),
        ];

        return
        [
            .. found.Distinct(),
            .. set.Attributes.Where(attribute => attribute.Type.Equals(TypeFactory.GetNamedType(typeof(JsonConverterAttribute)))
                                              || attribute.Type.Equals(TypeFactory.GetNamedType(typeof(TypeConverterAttribute)))
                                              || attribute.Type.Definition.Equals(TypeFactory.GetNamedType(typeof(GeneratedClosedSetAttribute<>))))
                             .Select(attribute => $"the attribute {attribute.Type.Name.Substring(0, attribute.Type.Name.Length - nameof(Attribute).Length)}"),
        ];
    }

    /// <summary>
    /// Whether a <c>ToString()</c> is written by hand: the seam, kept in place of the generated one. A base class's
    /// <c>sealed</c> one is the seam too, as for a value object: C# keeps it in every derived class, and generating
    /// one failed the aspect (LAMA0502, #205). A base class's one that is not sealed is refused instead
    /// (<see cref="ValueObjectDeclaration.UnsealedInheritedToString"/>).
    /// </summary>
    public static bool DeclaresToString(INamedType set) => ValueObjectDeclaration.DeclaresToString(set);
}
