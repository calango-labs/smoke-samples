using System.Xml.Linq;
using Xunit;

namespace Smoke.Samples.Tests;

public sealed class DependencyTests
{
    [Theory]
    [InlineData("BeaconRun")]
    [InlineData("ThirdPerson")]
    public void SampleReferencesOnlyThePublicEntryProject(string sample)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "smoke-samples.slnx")))
            root = root.Parent;

        Assert.NotNull(root);
        var project = XDocument.Load(Path.Combine(root.FullName, "samples", sample, sample + ".csproj"));
        var reference = Assert.Single(project.Descendants("ProjectReference"));
        Assert.Equal("$(SmokeProject)", reference.Attribute("Include")?.Value);
        Assert.DoesNotContain(project.Descendants("PackageReference"),
            package => package.Attribute("Include")?.Value == "Smoke.Testing");
    }
}
