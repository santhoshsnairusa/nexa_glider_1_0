using System.Reflection;

namespace NexaService.ArchitectureTests;

public class CleanArchitectureTests
{
    [Fact]
    public void Domain_does_not_reference_infrastructure_or_application()
    {
        var assembly = Assembly.Load("NexaService.Domain");
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
            reference.Name is "NexaService.Application" or "NexaService.Infrastructure");
    }

    [Fact]
    public void Application_does_not_reference_infrastructure()
    {
        var assembly = Assembly.Load("NexaService.Application");
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference => reference.Name == "NexaService.Infrastructure");
    }
}
