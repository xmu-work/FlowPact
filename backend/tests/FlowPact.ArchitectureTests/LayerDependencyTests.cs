using System.Xml.Linq;

using Xunit;

namespace FlowPact.ArchitectureTests;

public sealed class LayerDependencyTests
{
    [Fact]
    public void DomainDoesNotReferenceOuterLayers()
    {
        var references = GetProjectReferences("src/FlowPact.Domain/FlowPact.Domain.csproj");

        Assert.Empty(references);
    }

    [Fact]
    public void ApplicationOnlyReferencesDomain()
    {
        var references = GetProjectReferences("src/FlowPact.Application/FlowPact.Application.csproj");

        Assert.Equal(["FlowPact.Domain"], references);
    }

    [Fact]
    public void InfrastructureDoesNotReferenceApi()
    {
        var references = GetProjectReferences("src/FlowPact.Infrastructure/FlowPact.Infrastructure.csproj");

        Assert.DoesNotContain("FlowPact.Api", references);
    }

    [Fact]
    public void ApiDoesNotReferenceDomainDirectly()
    {
        var references = GetProjectReferences("src/FlowPact.Api/FlowPact.Api.csproj");

        Assert.DoesNotContain("FlowPact.Domain", references);
    }

    private static string[] GetProjectReferences(string relativeProjectPath)
    {
        var repositoryRoot = FindRepositoryRoot();
        var backendRoot = Path.Combine(repositoryRoot, "backend");
        var projectPath = Path.Combine(backendRoot, relativeProjectPath);
        var project = XDocument.Load(projectPath);

        return project
            .Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>()
            .Select(value => Path.GetFileNameWithoutExtension(value))
            .Order()
            .ToArray();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FlowPact.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("无法定位仓库根目录。");
    }
}
