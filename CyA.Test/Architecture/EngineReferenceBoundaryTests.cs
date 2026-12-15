using System.Xml.Linq;
using Xunit;

namespace CyA.Test.Architecture;

public sealed class EngineReferenceBoundaryTests
{
    [Fact]
    public void GameProjectUsesOnlyPublicEngineProjectsAndTheRootEntryPoint()
    {
        string projectPath = Path.Combine(FindRepositoryRoot(), "CyA", "CyA.csproj");
        XDocument project = XDocument.Load(projectPath);
        string[] references = project.Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(static include => !string.IsNullOrWhiteSpace(include))
            .Select(include => Path.GetFileNameWithoutExtension(include!))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[] { "TKingEngine.API", "TKingEngine.Keeper", "TKingEngine.Mathematics", "TKingEngine.Root" }
                .Order(StringComparer.Ordinal),
            references);

        Assert.Contains(project.Descendants("DisableTransitiveProjectReferences"),
            element => string.Equals(element.Value, "true", StringComparison.OrdinalIgnoreCase));

        XElement keeperReference = Assert.Single(project.Descendants("ProjectReference"),
            element => Path.GetFileNameWithoutExtension((string?)element.Attribute("Include")) == "TKingEngine.Keeper");
        Assert.Equal("Analyzer", (string?)keeperReference.Attribute("OutputItemType"));
        Assert.Equal("false", (string?)keeperReference.Attribute("ReferenceOutputAssembly"));
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "CyA", "CyA.csproj")))
                return directory.FullName;

        throw new DirectoryNotFoundException("Could not locate CyA.csproj from the test output directory.");
    }
}
