using Microsoft.EntityFrameworkCore;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AuthDbContext : DbContext
{
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    public DbSet<AuthApplication> Applications => Set<AuthApplication>();
    public DbSet<UserApplicationAccess> UserApplicationAccess => Set<UserApplicationAccess>();
    public DbSet<AuthRole> Roles => Set<AuthRole>();
    public DbSet<AuthPermission> Permissions => Set<AuthPermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<VerificationToken> VerificationTokens => Set<VerificationToken>();
    public DbSet<LookupCategory> LookupCategories => Set<LookupCategory>();
    public DbSet<LookupValue> LookupValues => Set<LookupValue>();
    public DbSet<LookupTranslation> LookupTranslations => Set<LookupTranslation>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("nexa_auth");

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("User"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserNumber).HasColumnName("userNumber");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.PasswordHash).HasColumnName("passwordHash");
            entity.Property(e => e.FirstName).HasColumnName("firstName");
            entity.Property(e => e.LastName).HasColumnName("lastName");
            entity.Property(e => e.DisplayName).HasColumnName("displayName");
            entity.Property(e => e.ProfileImageUrl).HasColumnName("profileImageUrl");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.AuthVersion).HasColumnName("authVersion");
            entity.Property(e => e.EmailVerified).HasColumnName("emailVerified");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.Property(e => e.LastLoginAt).HasColumnName("lastLoginAt");
            entity.Property(e => e.UserTypeId).HasColumnName("userTypeId").HasColumnType("uuid");
            entity.HasIndex(e => e.Email).IsUnique(); entity.HasIndex(e => e.UserNumber).IsUnique();
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(e => e.UserTypeId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ExternalIdentity>(entity =>
        {
            entity.ToTable("ExternalIdentity"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.Provider).HasColumnName("provider");
            entity.Property(e => e.ProviderSubject).HasColumnName("providerSubject");
            entity.Property(e => e.ProviderEmail).HasColumnName("providerEmail");
            entity.Property(e => e.ProviderDisplayName).HasColumnName("providerDisplayName");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.LastLoginAt).HasColumnName("lastLoginAt");
            entity.HasIndex(e => new { e.Provider, e.ProviderSubject }).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AuthApplication>(entity =>
        {
            entity.ToTable("Application"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ApplicationCode).HasColumnName("applicationCode");
            entity.Property(e => e.ApplicationName).HasColumnName("applicationName");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ApplicationUrl).HasColumnName("applicationUrl");
            entity.Property(e => e.LogoUrl).HasColumnName("logoUrl");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => e.ApplicationCode).IsUnique();
        });
        modelBuilder.Entity<UserApplicationAccess>(entity =>
        {
            entity.ToTable("UserApplicationAccess"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.GrantedBy).HasColumnName("grantedBy");
            entity.Property(e => e.GrantedAt).HasColumnName("grantedAt");
            entity.Property(e => e.RevokedBy).HasColumnName("revokedBy");
            entity.Property(e => e.RevokedAt).HasColumnName("revokedAt");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => new { e.UserId, e.ApplicationId }).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AuthRole>(entity =>
        {
            entity.ToTable("Role"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.Code).HasColumnName("code");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsSystemRole).HasColumnName("isSystemRole");
            entity.Property(e => e.Scope).HasColumnName("scope");
            entity.Property(e => e.IsActive).HasColumnName("isActive");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => new { e.ApplicationId, e.Code }).IsUnique(); entity.HasIndex(e => e.Scope);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AuthPermission>(entity =>
        {
            entity.ToTable("Permission"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.Code).HasColumnName("code");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.HasIndex(e => new { e.ApplicationId, e.Code }).IsUnique();
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("UserRole"); entity.HasKey(e => new { e.UserId, e.ApplicationId, e.RoleId });
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.RoleId).HasColumnName("roleId");
            entity.HasIndex(e => e.ApplicationId);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthRole>().WithMany().HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("RolePermission"); entity.HasKey(e => new { e.RoleId, e.PermissionId });
            entity.Property(e => e.RoleId).HasColumnName("roleId");
            entity.Property(e => e.PermissionId).HasColumnName("permissionId");
            entity.HasOne<AuthRole>().WithMany().HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthPermission>().WithMany().HasForeignKey(e => e.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshToken"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TokenHash).HasColumnName("tokenHash");
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.ExpiresAt).HasColumnName("expiresAt");
            entity.Property(e => e.RevokedAt).HasColumnName("revokedAt");
            entity.Property(e => e.ReplacesTokenId).HasColumnName("replacesTokenId");
            entity.Property(e => e.ReplacedByTokenId).HasColumnName("replacedByTokenId");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLog"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.ActorUserId).HasColumnName("actorUserId");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId");
            entity.Property(e => e.EventType).HasColumnName("eventType");
            entity.Property(e => e.Action).HasColumnName("action");
            entity.Property(e => e.ResourceType).HasColumnName("resourceType");
            entity.Property(e => e.ResourceId).HasColumnName("resourceId");
            entity.Property(e => e.IpAddress).HasColumnName("ipAddress");
            entity.Property(e => e.UserAgent).HasColumnName("userAgent");
            entity.Property(e => e.Metadata).HasColumnName("metadata");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ActorUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<VerificationToken>(entity =>
        {
            entity.ToTable("VerificationToken"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Identifier).HasColumnName("identifier");
            entity.Property(e => e.Token).HasColumnName("token");
            entity.Property(e => e.Expires).HasColumnName("expires");
            entity.Property(e => e.Type).HasColumnName("type");
            entity.HasIndex(e => e.Token).IsUnique(); entity.HasIndex(e => new { e.Identifier, e.Token }).IsUnique();
        });
        modelBuilder.Entity<LookupCategory>(entity =>
        {
            entity.ToTable("LookupCategory"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid");
            entity.Property(e => e.Code).HasColumnName("code"); entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Description).HasColumnName("description"); entity.Property(e => e.IsSystem).HasColumnName("isSystem");
            entity.Property(e => e.IsActive).HasColumnName("isActive"); entity.Property(e => e.SortOrder).HasColumnName("sortOrder");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt"); entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => e.Code).IsUnique();
        });
        modelBuilder.Entity<LookupValue>(entity =>
        {
            entity.ToTable("LookupValue"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid"); entity.Property(e => e.CategoryId).HasColumnName("categoryId").HasColumnType("uuid");
            entity.Property(e => e.Code).HasColumnName("code"); entity.Property(e => e.DisplayName).HasColumnName("displayName");
            entity.Property(e => e.Description).HasColumnName("description"); entity.Property(e => e.SortOrder).HasColumnName("sortOrder");
            entity.Property(e => e.IsDefault).HasColumnName("isDefault"); entity.Property(e => e.IsSystem).HasColumnName("isSystem");
            entity.Property(e => e.IsActive).HasColumnName("isActive"); entity.Property(e => e.Metadata).HasColumnName("metadata");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt"); entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.Property(e => e.Metadata).HasColumnType("jsonb"); entity.HasIndex(e => new { e.CategoryId, e.Code }).IsUnique(); entity.HasIndex(e => new { e.CategoryId, e.SortOrder });
            entity.HasOne<LookupCategory>().WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<LookupTranslation>(entity =>
        {
            entity.ToTable("LookupTranslation"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid"); entity.Property(e => e.LookupValueId).HasColumnName("lookupValueId").HasColumnType("uuid");
            entity.Property(e => e.LanguageCode).HasColumnName("languageCode"); entity.Property(e => e.DisplayName).HasColumnName("displayName"); entity.Property(e => e.Description).HasColumnName("description");
            entity.HasIndex(e => new { e.LookupValueId, e.LanguageCode }).IsUnique();
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(e => e.LookupValueId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("Tenant"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid"); entity.Property(e => e.Code).HasColumnName("code");
            entity.Property(e => e.Name).HasColumnName("name"); entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.SubscriberId).HasColumnName("subscriberId");
            entity.Property(e => e.OwnerUserId).HasColumnName("ownerUserId");
            entity.Property(e => e.ReviewedBy).HasColumnName("reviewedBy");
            entity.Property(e => e.ReviewedAt).HasColumnName("reviewedAt");
            entity.Property(e => e.ReviewNotes).HasColumnName("reviewNotes");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt");
            entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => e.Code).IsUnique();
        });
        modelBuilder.Entity<TenantUser>(entity =>
        {
            entity.ToTable("TenantUser"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid"); entity.Property(e => e.TenantId).HasColumnName("tenantId").HasColumnType("uuid");
            entity.Property(e => e.UserId).HasColumnName("userId"); entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.JoinedAt).HasColumnName("joinedAt"); entity.Property(e => e.RemovedAt).HasColumnName("removedAt");
            entity.Property(e => e.CreatedAt).HasColumnName("createdAt"); entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => new { e.TenantId, e.UserId }).IsUnique(); entity.HasIndex(e => new { e.UserId, e.Status });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<UserRoleAssignment>(entity =>
        {
            entity.ToTable("UserRoleAssignment"); entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid"); entity.Property(e => e.UserId).HasColumnName("userId");
            entity.Property(e => e.RoleId).HasColumnName("roleId"); entity.Property(e => e.ScopeType).HasColumnName("scopeType");
            entity.Property(e => e.TenantId).HasColumnName("tenantId").HasColumnType("uuid"); entity.Property(e => e.SubscriptionId).HasColumnName("subscriptionId");
            entity.Property(e => e.ApplicationId).HasColumnName("applicationId"); entity.Property(e => e.AssignedBy).HasColumnName("assignedBy");
            entity.Property(e => e.EffectiveAt).HasColumnName("effectiveAt"); entity.Property(e => e.AssignedAt).HasColumnName("assignedAt");
            entity.Property(e => e.ExpiresAt).HasColumnName("expiresAt"); entity.Property(e => e.RevokedBy).HasColumnName("revokedBy");
            entity.Property(e => e.RevokedAt).HasColumnName("revokedAt"); entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.Reason).HasColumnName("reason"); entity.Property(e => e.CreatedAt).HasColumnName("createdAt"); entity.Property(e => e.UpdatedAt).HasColumnName("updatedAt");
            entity.HasIndex(e => new { e.UserId, e.Status }); entity.HasIndex(e => e.RoleId); entity.HasIndex(e => e.TenantId); entity.HasIndex(e => e.ApplicationId);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthRole>().WithMany().HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AuthApplication>().WithMany().HasForeignKey(e => e.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AuthDbContext).Assembly,
            type => type.Namespace == typeof(AuthDbContext).Namespace);
    }
}
