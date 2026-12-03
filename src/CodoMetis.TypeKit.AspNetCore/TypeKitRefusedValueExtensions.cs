using CodoMetis.TypeKit.AspNetCore;
using Microsoft.AspNetCore.Http;

// Beside AddEndpointFilter, in a namespace every web project imports implicitly.
namespace Microsoft.AspNetCore.Builder;

/// <summary>Says why a value object refused a route, query or header value.</summary>
public static class TypeKitRefusedValueExtensions
{
    /// <summary>
    /// Answers a route, query or header value that a value object refused with a validation problem naming the
    /// parameter and the fault, <c>{"errors":{"page":["TooLarge"]}}</c>, where the endpoint answered an empty 400.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On one endpoint, on a group, or on the application's own group for every minimal-API endpoint. The problem
    /// is keyed by the name the client sent, a header's by its header name, and lists what each refused value's
    /// <c>Create</c> answered, as the fault prints; text the wrapped type could not read is <c>Unreadable</c>.
    /// Nothing of the request's values reaches it. The host calls <c>AddProblemDetails()</c>: where it has not and an
    /// endpoint has such a parameter, the first request fails with an exception that says so.
    /// </para>
    /// <para>
    /// A request that bound is not parsed again. A body is not reached: ASP.NET Core 11 answers a refused body
    /// with a validation problem of its own once the host calls <c>AddProblemDetails()</c>. Neither is a host
    /// with <c>RouteHandlerOptions.ThrowOnBadRequest</c> on, which <c>Development</c> is by default, a parameter
    /// of an <c>[AsParameters]</c> type, a form field, or an MVC action.
    /// </para>
    /// </remarks>
    /// <param name="builder">The endpoint or the group.</param>
    /// <typeparam name="TBuilder">The builder's type.</typeparam>
    /// <returns><paramref name="builder"/>.</returns>
    public static TBuilder WithValueObjectFaults<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.AddEndpointFilterFactory(RefusedValues.Filter);
    }
}
