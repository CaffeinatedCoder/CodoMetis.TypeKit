using System;
using System.Reflection;
using Microsoft.CodeAnalysis;

namespace CodoMetis.TypeKit.Analyzers;

/// <summary>
/// What the compiler that runs the analyzer says a type is, where its symbol API says more than the one the analyzer
/// is built against: <c>ITypeSymbol.IsUnion</c> and <c>ITypeSymbol.IsClosed</c>, C# 15's union and closed class.
/// </summary>
/// <remarks>
/// <para>
/// The analyzer references Microsoft.CodeAnalysis 5.0.0, the oldest compiler a consumer can load it into, which has
/// neither property. Every compiler that compiles C# 15 has both: measured public in 5.9.0 and in 5.12.0, the SDK
/// 11.0.100's (KB-080). So each is read once from the running compiler's <see cref="ITypeSymbol"/>, and is
/// <see langword="null"/> where that compiler has none.
/// </para>
/// <para>
/// The compiler's own answer, and not an attribute: a type declared <c>union Pet(Cat, Dog)</c> shows no
/// <c>[Union]</c> in <c>GetAttributes()</c> in source, only once emitted, and a <c>closed</c> class shows no
/// <c>[IsClosedType]</c> in source or from metadata (KB-080). Read by attribute, every union of the consumer's own
/// project, and every closed class, would be refused.
/// </para>
/// </remarks>
internal static class CompilerKinds
{
    /// <summary><c>ITypeSymbol.IsUnion</c> of the running compiler, or <see langword="null"/> where it has none.</summary>
    public static Func<ITypeSymbol, bool>? IsUnion { get; } = Read("IsUnion");

    /// <summary><c>ITypeSymbol.IsClosed</c> of the running compiler, or <see langword="null"/> where it has none.</summary>
    public static Func<ITypeSymbol, bool>? IsClosed { get; } = Read("IsClosed");

    private static Func<ITypeSymbol, bool>? Read(string name)
    {
        var getter = typeof(ITypeSymbol).GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetMethod;

        return getter is { ReturnType: var type } && type == typeof(bool) && getter.GetParameters().Length == 0
            ? (Func<ITypeSymbol, bool>)Delegate.CreateDelegate(typeof(Func<ITypeSymbol, bool>), getter)
            : null;
    }
}
