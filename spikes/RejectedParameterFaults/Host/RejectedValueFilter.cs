using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;

namespace RejectedParameterFaults;

/// <summary>
/// The candidate: an endpoint filter that, when binding has failed, reads the raw route, query and header value of
/// each value-object parameter again and answers a validation problem naming the parameter and why it was refused.
/// It does nothing on a request that bound.
/// </summary>
public static class RejectedValueFilter
{
    public static TBuilder WithRejectedValueFaults<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilterFactory((factoryContext, next) =>
        {
            // Once per endpoint, when it is built: the parameters that are value objects, and where each comes from.
            var parameters = factoryContext.MethodInfo.GetParameters().Select(Describe).OfType<TextParameter>().ToArray();

            if (parameters.Length == 0) return next;

            return async context =>
            {
                if (context.HttpContext.Response.StatusCode != StatusCodes.Status400BadRequest) return await next(context);

                Dictionary<string, string[]>? errors = null;

                foreach (var parameter in parameters)
                {
                    var refusals = new List<string>();

                    foreach (var text in parameter.Values(context.HttpContext))
                        if (text is not null && !parameter.Entry.Reads(text, out var refusal))
                            refusals.Add(refusal!);

                    if (refusals.Count > 0) (errors ??= [])[parameter.Name] = [.. refusals];
                }

                return errors is null ? await next(context) : Results.ValidationProblem(errors);
            };
        });

    private sealed record TextParameter(string Name, string Source, TextEntryAttribute Entry)
    {
        public StringValues Values(HttpContext http) => Source switch
        {
            "route" => http.GetRouteValue(Name)?.ToString(),
            "query" => http.Request.Query[Name],
            "header" => http.Request.Headers[Name],
            // Neither attribute: a route value when the pattern has the parameter, a query value otherwise.
            _ => http.GetEndpoint() is RouteEndpoint route && route.RoutePattern.GetParameter(Name) is not null
                ? http.GetRouteValue(Name)?.ToString()
                : http.Request.Query[Name],
        };
    }

    private static TextParameter? Describe(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        type = type.IsArray ? type.GetElementType()! : type;
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type.GetCustomAttribute<TextEntryAttribute>(inherit: false) is not { } entry) return null;

        var attributes = parameter.GetCustomAttributes(inherit: false);

        if (attributes.OfType<IFromRouteMetadata>().FirstOrDefault() is { } route) return new(route.Name ?? parameter.Name!, "route", entry);
        if (attributes.OfType<IFromQueryMetadata>().FirstOrDefault() is { } query) return new(query.Name ?? parameter.Name!, "query", entry);
        if (attributes.OfType<IFromHeaderMetadata>().FirstOrDefault() is { } header) return new(header.Name ?? parameter.Name!, "header", entry);
        if (attributes.Any(attribute => attribute is IFromBodyMetadata or IFromFormMetadata or IFromServiceMetadata)) return null;

        return new(parameter.Name!, "route or query", entry);
    }
}
