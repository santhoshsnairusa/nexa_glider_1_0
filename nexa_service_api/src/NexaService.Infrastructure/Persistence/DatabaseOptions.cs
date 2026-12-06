namespace NexaService.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public DatabaseModuleOptions Auth { get; set; } = new();
    public DatabaseModuleOptions Apps { get; set; } = new();
}

public sealed class DatabaseModuleOptions
{
    public string ConnectionString { get; set; } = string.Empty;
}
