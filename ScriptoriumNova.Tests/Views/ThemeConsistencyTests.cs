using System.Text.RegularExpressions;

namespace ScriptoriumNova.Tests.Views;

public class ThemeConsistencyTests
{
    private static string WebDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Scriptorium_Nova.slnx")))
            directory = directory.Parent;
        return directory == null ? throw new InvalidOperationException("Solution root was not found.")
            : Path.Combine(directory.FullName, "Scriptorium_Nova.Web");
    }

    private static string Css => File.ReadAllText(Path.Combine(WebDirectory(), "wwwroot", "css", "site.css"));

    private static Dictionary<string, string> Properties(string selector)
    {
        var properties = new Dictionary<string, string>();
        foreach (Match rule in Regex.Matches(Regex.Replace(Css, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline), @"([^{}]+)\{([^{}]*)\}"))
        {
            if (!rule.Groups[1].Value.Split(',').Select(value => value.Trim()).Contains(selector)) continue;
            foreach (Match property in Regex.Matches(rule.Groups[2].Value, @"(--[\w-]+)\s*:\s*([^;]+);"))
                properties[property.Groups[1].Value] = property.Groups[2].Value.Trim();
        }
        return properties;
    }

    private static string Resolve(Dictionary<string, string> properties, string name)
    {
        string value = properties[name];
        for (int depth = 0; value.StartsWith("var(", StringComparison.Ordinal) && depth < 10; depth++)
            value = properties[value.Substring(4, value.Length - 5)];
        Assert.DoesNotContain("var(", value);
        return value;
    }

    [Theory]
    [InlineData("primary", false)]
    [InlineData("outline-primary", true)]
    [InlineData("outline-secondary", true)]
    [InlineData("danger", false)]
    [InlineData("outline-danger", true)]
    [InlineData("outline-success", true)]
    [InlineData("outline-warning", true)]
    [InlineData("outline-light", true)]
    [InlineData("link", true)]
    public void UsedButtonVariants_DefineAllStatesAndMeetTextContrast(string variant, bool outline)
    {
        var properties = Properties(":root");
        foreach (var property in Properties(".btn")) properties[property.Key] = property.Value;
        Assert.NotEmpty(Properties(".btn-" + variant));
        foreach (var property in Properties(".btn-" + variant)) properties[property.Key] = property.Value;
        foreach (string state in new[] { "", "hover-", "active-", "disabled-" })
        {
            Assert.True(properties.ContainsKey("--bs-btn-" + state + "color"));
            Assert.True(properties.ContainsKey("--bs-btn-" + state + "bg"));
            Assert.True(properties.ContainsKey("--bs-btn-" + state + "border-color"));
            if (state == "disabled-") continue;
            string color = Resolve(properties, "--bs-btn-" + state + "color");
            string background = Resolve(properties, "--bs-btn-" + state + "bg");
            if (background == "transparent")
                background = Resolve(properties, variant == "outline-light" ? "--codex-ink" : "--codex-parchment");
            Assert.True(Contrast(color, background) >= 4.5, $"{variant} {state} text contrast is {Contrast(color, background):F2}:1");
            if (outline && state == "") Assert.Equal("transparent", Resolve(properties, "--bs-btn-bg"));
        }
    }

    [Fact]
    public void ThemeUsesWarmEditorialTokensAndAccessibleActionColors()
    {
        var root = Properties(":root");
        Assert.Equal("#faf9f5", root["--theme-canvas"]);
        Assert.Equal("#efe9de", root["--theme-surface-card"]);
        Assert.Equal("#cc785c", root["--theme-coral"]);
        Assert.True(Contrast(root["--theme-primary"], root["--theme-canvas"]) >= 4.5);
        Assert.True(Contrast("#ffffff", root["--theme-primary"]) >= 4.5);
        Assert.Contains("font-family: \"Iowan Old Style\"", Css);
        Assert.Contains(".footer-codex", Css);
    }

    [Fact]
    public void FocusOutline_ContrastsWithBothSurfaces()
    {
        var root = Properties(":root");
        Assert.True(Contrast(Resolve(root, "--codex-ink"), Resolve(root, "--codex-parchment")) >= 3);
        Assert.True(Contrast(Resolve(root, "--codex-gold"), Resolve(root, "--codex-ink")) >= 3);
        Assert.Contains(".btn:focus-visible", Css);
        Assert.Contains("outline-offset: 3px", Css);
        Assert.Equal("none", Properties(".btn")["--bs-btn-focus-box-shadow"]);
    }

    [Fact]
    public void LayoutScopedStyles_DoNotOverrideActionPalette()
    {
        string css = File.ReadAllText(Path.Combine(WebDirectory(), "Views", "Shared", "_Layout.cshtml.css"));
        Assert.DoesNotContain(".btn", css);
        Assert.DoesNotContain(".nav-pills", css);
        Assert.DoesNotContain("#0077cc", css);
        Assert.DoesNotContain("#1b6ec2", css);
    }

    [Fact]
    public void EveryUsedButtonVariant_HasThemeRules()
    {
        var covered = new HashSet<string> { "primary", "outline-primary", "outline-secondary", "danger", "outline-danger", "outline-success", "outline-warning", "outline-light", "link" };
        foreach (string folder in new[] { "Views", "Areas" })
        foreach (string file in Directory.EnumerateFiles(Path.Combine(WebDirectory(), folder), "*.cshtml", SearchOption.AllDirectories))
        foreach (Match match in Regex.Matches(File.ReadAllText(file), @"\bbtn-([a-z]+(?:-[a-z]+)?)\b"))
        {
            string variant = match.Groups[1].Value;
            if (variant is "sm" or "lg" or "close") continue;
            Assert.Contains(variant, covered);
        }
    }

    private static double Contrast(string first, string second)
    {
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string color)
    {
        Assert.Matches("^#[0-9a-fA-F]{6}$", color);
        double Channel(int start)
        {
            double channel = Convert.ToInt32(color.Substring(start, 2), 16) / 255d;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }
}
