// A C# 15 union is .NET 11's: IUnion, which every union implements, is in its core library only. This is the code that
// differs on net11.0, and the reason the package has that asset (decision 136, PackageTargetTests).
#if NET11_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace CodoMetis.TypeKit.Testing;

/// <summary>Assertions on a C# 15 union: which case it holds, with no match in the test.</summary>
/// <remarks>
/// <para>
/// <c>ShouldBeCase&lt;TCase&gt;()</c> fails unless the union holds a <c>TCase</c>, and hands that case back. It works on
/// any union, so it follows whatever handed the union back: <c>result.ShouldBeError().ShouldBeCase&lt;NotFound&gt;()</c>
/// for a union error, <c>option.ShouldBeSome().ShouldBeCase&lt;Cat&gt;()</c> for an option of one. The case is read through
/// <see cref="IUnion.Value"/>, so a union written by hand, with <see cref="IUnion"/>, works as one the compiler writes.
/// </para>
/// <para>
/// A failure names the case it expected and the type of the case it found, never the content of either: a case may
/// carry what was rejected, and its type is what the test needs to see.
/// </para>
/// <para>
/// It extends <see cref="IUnion"/> itself, not each union type: C# binds <c>union.ShouldBeCase&lt;NotFound&gt;()</c> to
/// a member of a non-generic extension block only, so the union is boxed (decision 141).
/// </para>
/// </remarks>
public static class UnionAssertions
{
    /// <param name="union">The union under test.</param>
    extension(IUnion union)
    {
        /// <summary>The case the union must hold.</summary>
        /// <typeparam name="TCase">The case the union must hold, or a type that case is.</typeparam>
        /// <returns>The case.</returns>
        /// <exception cref="ArgumentNullException">The union is a null reference: a union written by hand as a class.</exception>
        /// <exception cref="TypeKitAssertionException">The union holds another case, or none.</exception>
        public TCase ShouldBeCase<TCase>() where TCase : notnull
        {
            ArgumentNullException.ThrowIfNull(union);

            return union.Value switch
            {
                TCase @case => @case,
                null => throw new TypeKitAssertionException(
                    $"Expected the case {Outcomes.Name<TCase>()}, but the {Outcomes.Name(union.GetType())} holds no case."),
                var other => throw new TypeKitAssertionException(
                    $"Expected the case {Outcomes.Name<TCase>()}, but the {Outcomes.Name(union.GetType())} is the case {Outcomes.Name(other.GetType())} (its content is not printed)."),
            };
        }
    }
}
#endif
