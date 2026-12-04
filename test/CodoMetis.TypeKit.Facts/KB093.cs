using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodoMetis.TypeKit.Facts;

/// <summary>
/// design/knowledge/KB-093: a route value arrives percent-decoded except for an encoded slash, which stays
/// <c>%2F</c> in a segment parameter and in a catch-all alike, while a query value and a header arrive whole. So
/// text that holds a slash cannot be sent as a route value and read back as it was.
/// </summary>
public sealed class KB093
{
    private static async Task<string> SendAsync(string path, string? header = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        await using var app = builder.Build();
        app.MapGet("/segment/{text}", (string text) => text);
        app.MapGet("/rest/{**text}", (string text) => text);
        app.MapGet("/query", (string text) => text);
        app.MapGet("/header", ([Microsoft.AspNetCore.Mvc.FromHeader(Name = "X-Text")] string text) => text);
        await app.StartAsync(TestContext.Current.CancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (header is not null) request.Headers.Add("X-Text", header);
        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        return $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}";
    }

    [Theory]
    [InlineData("a b", "200 a b")]
    [InlineData("a?b=c&d", "200 a?b=c&d")]
    [InlineData("a\"b\\c", "200 a\"b\\c")]
    [InlineData("a%b", "200 a%b")]
    [InlineData("a+b", "200 a+b")]
    [InlineData("{0}", "200 {0}")]
    [InlineData("a/b", "200 a%2Fb")]
    public async Task A_segment_s_value_is_decoded_except_for_an_encoded_slash(string text, string answer) =>
        (await SendAsync($"/segment/{Uri.EscapeDataString(text)}")).ShouldBe(answer);

    [Fact]
    public async Task A_slash_written_out_ends_the_segment() =>
        (await SendAsync("/segment/a/b")).ShouldBe("404 ");

    /// <summary>A catch-all takes a slash written out, and still leaves an encoded one encoded: neither form reads back as the other.</summary>
    [Fact]
    public async Task A_catch_all_keeps_an_encoded_slash_encoded_too()
    {
        (await SendAsync("/rest/a/b")).ShouldBe("200 a/b");
        (await SendAsync("/rest/a%2Fb")).ShouldBe("200 a%2Fb");
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("a b?c=d&e")]
    [InlineData("a%2Fb")]
    public async Task A_query_value_arrives_whole(string text) =>
        (await SendAsync($"/query?text={Uri.EscapeDataString(text)}")).ShouldBe("200 " + text);

    /// <summary>
    /// Over a socket to Kestrel, since the test server hands the header over as the client object holds it: the
    /// white space around a field's value is no part of it (RFC 9110, 5.5), and Kestrel's parser drops it.
    /// </summary>
    [Fact]
    public async Task A_header_s_value_arrives_without_the_white_space_around_it()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        await using var app = builder.Build();
        app.MapGet("/header", ([Microsoft.AspNetCore.Mvc.FromHeader(Name = "X-Text")] string text) => $"[{text}]");
        await app.StartAsync(TestContext.Current.CancellationToken);

        var address = new Uri(app.Urls.Single());
        using var client = new System.Net.Sockets.TcpClient();
        await client.ConnectAsync(address.Host, address.Port, TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync("GET /header HTTP/1.1\r\nHost: localhost\r\nX-Text:  \t a/b c \t \r\nConnection: close\r\n\r\n"u8.ToArray(), TestContext.Current.CancellationToken);

        using var reader = new StreamReader(stream);
        var response = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        response.ShouldStartWith("HTTP/1.1 200");
        response.ShouldContain("[a/b c]");
    }
}
