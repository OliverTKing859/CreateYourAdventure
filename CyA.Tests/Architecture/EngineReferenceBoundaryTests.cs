using System.Xml.Linq;
using Xunit;

namespace CyA.Tests.Architecture;

public sealed class EngineReferenceBoundaryTests
{
    [Fact]
    public void GameProjectCompilesOnlyAgainstPublicApiAndMathematics()
    {
        string projectPath = Path.Combine(FindRepositoryRoot(), "CyA", "CyA.csproj");
        XDocument project = XDocument.Load(projectPath);
        XElement[] references = project.Descendants("ProjectReference").ToArray();
        string[] names = references
            .Select(element => (string?)element.Attribute("Include"))
            .Where(static include => !string.IsNullOrWhiteSpace(include))
            .Select(include => Path.GetFileNameWithoutExtension(include!))
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Compile surface: only the public API and the released Mathematics assembly.
        // Root and Assets are runtime-deployment references only (ReferenceOutputAssembly=false);
        // Keeper is a build-time analyzer. No internal engine assembly is compile-visible.
        Assert.Equal(
            new[] { "TKingEngine.API", "TKingEngine.Assets", "TKingEngine.Keeper", "TKingEngine.Mathematics", "TKingEngine.Root" }
                .Order(StringComparer.Ordinal),
            names);

        Assert.Contains(project.Descendants("DisableTransitiveProjectReferences"),
            element => string.Equals(element.Value, "true", StringComparison.OrdinalIgnoreCase));

        foreach (string compileAssembly in new[] { "TKingEngine.API", "TKingEngine.Mathematics" })
        {
            XElement reference = Assert.Single(references,
                element => Path.GetFileNameWithoutExtension((string?)element.Attribute("Include")) == compileAssembly);
            Assert.NotEqual("false", (string?)reference.Attribute("ReferenceOutputAssembly"));
        }

        foreach (string runtimeOnly in new[] { "TKingEngine.Root", "TKingEngine.Assets" })
        {
            XElement reference = Assert.Single(references,
                element => Path.GetFileNameWithoutExtension((string?)element.Attribute("Include")) == runtimeOnly);
            Assert.Equal("false", (string?)reference.Attribute("ReferenceOutputAssembly"));
        }

        XElement keeperReference = Assert.Single(references,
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
