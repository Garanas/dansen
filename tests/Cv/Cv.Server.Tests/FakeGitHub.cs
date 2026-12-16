using System.Net;
using Cv.Server.Blog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Cv.Server.Tests;

/// <summary>GitHub as the tests know it: one file, at the address of the permalink in tests/Cv/blog. With
/// <c>down</c> every request fails, as when GitHub cannot be reached.</summary>
public sealed class FakeGitHub(bool down = false) : HttpMessageHandler
{
    public const string File = "https://raw.githubusercontent.com/voorbeeld/bakkerij/0123456789abcdef0123456789abcdef01234567/src/Deeg.cs";

    public const string Code = "namespace Bakkerij;\n    public sealed class Deeg\n    {\n    }\n";

    public int Requests { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (down)
        {
            throw new HttpRequestException("GitHub is er even niet.");
        }

        return Task.FromResult(request.RequestUri?.ToString() == File
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Code) }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    /// <summary>The site with the posts of the tests and this GitHub.</summary>
    public static void Use(IWebHostBuilder builder, FakeGitHub github)
    {
        builder.UseSetting("Content:Blog", Path.Combine(AppContext.BaseDirectory, "blog"));
        builder.ConfigureTestServices(services =>
            services.AddHttpClient(SnippetFetcher.Client).ConfigurePrimaryHttpMessageHandler(() => github));
    }
}
