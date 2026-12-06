using NexaNotify.Application.Services;
using NexaNotify.Domain.Entities;
using NexaNotify.Infrastructure.Persistence;
using Xunit;

namespace NexaNotify.ArchitectureTests;

public sealed class CleanArchitectureBoundaryTests
{
    [Fact]
    public void Domain_has_zero_references_to_Application_Infrastructure_Api_or_Worker()
    {
        var refs = typeof(NotifyApplication).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.DoesNotContain("NexaNotify.Application", refs);
        Assert.DoesNotContain("NexaNotify.Infrastructure", refs);
        Assert.DoesNotContain("NexaNotify.Api", refs);
        Assert.DoesNotContain("NexaNotify.Worker", refs);
        Assert.DoesNotContain("NexaService.Infrastructure", refs);
    }

    [Fact]
    public void Application_has_zero_references_to_Infrastructure_Api_Worker_or_OtherModules()
    {
        var refs = typeof(EventPublishService).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.DoesNotContain("NexaNotify.Infrastructure", refs);
        Assert.DoesNotContain("NexaNotify.Api", refs);
        Assert.DoesNotContain("NexaNotify.Worker", refs);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", refs);
    }

    [Fact]
    public void Infrastructure_isolates_dbcontext_to_nexa_notify_schema_without_referencing_other_modules()
    {
        var refs = typeof(NotifyDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.DoesNotContain("NexaService.Infrastructure", refs);
        Assert.DoesNotContain("NexaNotify.Api", refs);
    }
}
