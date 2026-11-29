using Microsoft.OpenApi;

namespace CodoMetis.TypeKit.AspNetCore.Tests;

/// <summary>
/// The OpenAPI versions a host can write its document in, per target: decision 95's catalogue for the "document
/// version" axis. ASP.NET Core 11 adds 3.2 and writes it unless the host names another (issue 214), so on
/// <c>net11.0</c> every test over the versions runs under 3.2 too, and a test that names none runs under it.
/// </summary>
internal static class OpenApiVersions
{
    /// <summary>What a host writes when it sets no <c>OpenApiVersion</c>: 3.2 on ASP.NET Core 11, 3.1 on 10.</summary>
    public const OpenApiSpecVersion Default =
#if NET11_0_OR_GREATER
        OpenApiSpecVersion.OpenApi3_2;
#else
        OpenApiSpecVersion.OpenApi3_1;
#endif

    /// <summary>The 3.x versions, newest first: a response has content by media type, and a schema is a component.</summary>
    public static readonly OpenApiSpecVersion[] V3 =
    [
#if NET11_0_OR_GREATER
        OpenApiSpecVersion.OpenApi3_2,
#endif
        OpenApiSpecVersion.OpenApi3_1,
        OpenApiSpecVersion.OpenApi3_0,
    ];

    /// <summary>Every version, 2.0 last.</summary>
    public static readonly OpenApiSpecVersion[] Every = [.. V3, OpenApiSpecVersion.OpenApi2_0];

    /// <summary>3.1 and later are JSON Schema 2020-12: null is a type among the types, where 3.0 says <c>nullable</c>.</summary>
    public static bool NullIsAType(OpenApiSpecVersion version) => version >= OpenApiSpecVersion.OpenApi3_1;
}
