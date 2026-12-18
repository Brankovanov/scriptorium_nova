using Scriptorium_Nova.Web.Services.Implementations;

namespace ScriptoriumNova.Tests.Services;

public class ContentRendererTests
{
    private readonly ContentRenderer renderer = new();

    [Fact]
    public void Render_FormatsCommonMarkdown()
    {
        string html = renderer.Render("# Codex\n\nA **known** place with [details](https://example.com/place).");

        Assert.Contains("<h1>Codex</h1>", html);
        Assert.Contains("<strong>known</strong>", html);
        Assert.Contains("<a href=\"https://example.com/place\">details</a>", html);
    }

    [Theory]
    [InlineData("<script>alert('xss')</script>")]
    [InlineData("<img src=x onerror=alert('xss')>")]
    [InlineData("<p onclick=alert('xss')>text</p>")]
    public void Render_ShowsRawHtmlAsTextWithoutInterpretableMarkup(string markdown)
    {
        string html = renderer.Render(markdown);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<p onclick=", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;", html);
    }

    [Theory]
    [InlineData("[run](javascript:alert%281%29)")]
    [InlineData("[run](data:text/html,alert%281%29)")]
    public void Render_RemovesUnsafeLinkSchemes(string markdown)
    {
        string html = renderer.Render(markdown);

        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("data:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n ")]
    public void Render_EmptyInput_ReturnsEmpty(string? markdown)
    {
        Assert.Equal(string.Empty, renderer.Render(markdown));
    }
}
