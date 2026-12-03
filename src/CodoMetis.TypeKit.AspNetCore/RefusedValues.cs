using System.Reflection;
using CodoMetis.TypeKit.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace CodoMetis.TypeKit.AspNetCore;

/// <summary>
/// The endpoint filter behind <c>WithValueObjectFaults()</c>: when binding has failed, it reads the raw route,
/// query and header value of each value-object parameter again, asks the value object why it refuses the text,
/// and answers a validation problem that names the parameter and the fault.
/// </summary>
/// <remarks>
/// <para>
/// A minimal API binds such a parameter through the generated <c>TryParse</c>, which answers only
/// <see langword="false"/>, and then runs the endpoint's filters with the status already 400 and each failed
/// argument at its default (KB-092). The filter is handed neither the parameter nor the reason, so the one way
/// to the fault is to parse again: through <see cref="GeneratedParsableAttribute"/>, which the generators put on
/// every value object that parses, and which needs no <see cref="Type.MakeGenericType"/>.
/// </para>
/// <para>
/// Nothing is parsed for a request that bound: the filter compares the status and calls on. A body never
/// reaches it, since the request delegate returns before its filters when a body cannot be read.
/// </para>
/// </remarks>
internal static class RefusedValues
{
    /// <summary>What the problem says of text the wrapped type could not read, where no fault names a rule.</summary>
    public const string Unreadable = "Unreadable";

    public static EndpointFilterDelegate Filter(EndpointFilterFactoryContext context, EndpointFilterDelegate next)
    {
        var parameters = context.MethodInfo.GetParameters().Select(Describe).OfType<TextParameter>().ToArray();

        // An endpoint without such a parameter gets no filter at all.
        if (parameters.Length == 0) return next;

        // Under Native AOT a validation problem is written through the problem details service or not at all:
        // without it the first refused value would be a 500, on the one path nobody tries before production.
        // Thrown where the endpoints are built, on the first request the host gets.
        if (context.ApplicationServices.GetService<IProblemDetailsService>() is null)
            throw new InvalidOperationException(
                "WithValueObjectFaults() answers a refused value with problem details, and the host has not called AddProblemDetails(). " +
                "Call builder.Services.AddProblemDetails(), or AddTypeKitFaultResponses(), which calls it." + FaultRefusals.RefusedValues);

        return async invocation =>
        {
            var http = invocation.HttpContext;

            if (http.Response.StatusCode != StatusCodes.Status400BadRequest) return await next(invocation);

            Dictionary<string, string[]>? errors = null;

            foreach (var parameter in parameters)
            {
                List<string>? faults = null;

                foreach (var text in parameter.Texts(http))
                    if (text is not null && !parameter.Entry.Reads(text, provider: null, out _, out var fault))
                        (faults ??= []).Add(fault ?? Unreadable);

                if (faults is not null) (errors ??= new(StringComparer.Ordinal))[parameter.Name] = [.. faults];
            }

            // A 400 no value object explains, a required value that is missing for one, stays the framework's.
            return errors is null ? await next(invocation) : TypedResults.ValidationProblem(errors);
        };
    }

    private enum Source { RouteOrQuery, Route, Query, Header }

    /// <summary>A parameter the endpoint binds from text, whose type, or element type, is a value object that parses.</summary>
    private sealed record TextParameter(string Name, Source Source, bool Many, GeneratedParsableAttribute Entry)
    {
        /// <summary>
        /// The texts binding gave the value object's <c>TryParse</c>: each value for an array, and for one value
        /// what the framework hands over, several values of one name joined by a comma.
        /// </summary>
        public StringValues Texts(HttpContext http)
        {
            var values = Source switch
            {
                Source.Route => Route(http),
                Source.Query => http.Request.Query[Name],
                Source.Header => Many ? http.Request.Headers.GetCommaSeparatedValues(Name) : http.Request.Headers[Name],
                // Neither attribute: a route value where the endpoint's pattern has the parameter, a query value otherwise.
                _ => http.GetEndpoint() is RouteEndpoint endpoint && endpoint.RoutePattern.GetParameter(Name) is not null
                    ? Route(http)
                    : http.Request.Query[Name],
            };

            return Many || values.Count <= 1 ? values : new StringValues(values.ToString());
        }

        private StringValues Route(HttpContext http) => http.GetRouteValue(Name)?.ToString();
    }

    private static TextParameter? Describe(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        var many = type.IsArray;

        if (many) type = type.GetElementType()!;

        type = Nullable.GetUnderlyingType(type) ?? type;

        if (parameter.Name is not { } name
            || type.GetCustomAttribute<GeneratedParsableAttribute>(inherit: false) is not { } entry
            || entry.ValueObjectType != type)
            return null;

        Source? source = null;

        foreach (var attribute in parameter.GetCustomAttributes(inherit: false))
        {
            switch (attribute)
            {
                case IFromRouteMetadata route:
                    (source, name) = (Source.Route, route.Name ?? name);
                    break;
                case IFromQueryMetadata query:
                    (source, name) = (Source.Query, query.Name ?? name);
                    break;
                case IFromHeaderMetadata header:
                    (source, name) = (Source.Header, header.Name ?? name);
                    break;
                // A body, a form field and a service are not text this filter can read again.
                case IFromBodyMetadata or IFromFormMetadata or IFromServiceMetadata or FromKeyedServicesAttribute:
                    return null;
            }
        }

        return new(name, source ?? Source.RouteOrQuery, many, entry);
    }
}
