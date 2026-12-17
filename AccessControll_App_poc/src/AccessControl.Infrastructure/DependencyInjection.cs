using AccessControl.Application.Common.Interfaces;
using AccessControl.Application.Features.CardFormats.Ports;
using AccessControl.Application.Features.CardReads.Ports;
using AccessControl.Infrastructure.Persistence.Features.CardFormats;
using AccessControl.Infrastructure.Persistence.Features.CardReads;
using AccessControl.Application.Features.ControllerActivity.Ports;
using AccessControl.Infrastructure.Persistence.Features.ControllerActivity;
using AccessControl.Application.Features.ControllerCommands.Ports;
using AccessControl.Infrastructure.Persistence.Features.ControllerCommands;
using AccessControl.Application.Features.DriverSettings.Ports;
using AccessControl.Infrastructure.Persistence.Features.DriverSettings;
using AccessControl.Application.Features.PendingScps.Ports;
using AccessControl.Application.Features.ScpProvisioning.Ports;
using AccessControl.Application.Features.ScpHardwareStatus.Ports;
using AccessControl.Infrastructure.Persistence.Features.ScpHardwareStatus;
using AccessControl.Infrastructure.Persistence.Features.PendingScps;
using AccessControl.Application.Features.Scps.Ports;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using AccessControl.Application.Features.Cities.Ports;
using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.Organizations.Ports;
using AccessControl.Application.Features.SecurityLevels.Ports;
using AccessControl.Infrastructure.Persistence.Features.Scps;
using AccessControl.Infrastructure.Persistence.Features.Cities;
using AccessControl.Infrastructure.Persistence.Features.Locations;
using AccessControl.Infrastructure.Persistence.Features.Organizations;
using AccessControl.Infrastructure.Persistence.Features.SecurityLevels;
using AccessControl.Infrastructure.Auditing;
using AccessControl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccessControl.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "AccessControl";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Required configuration 'ConnectionStrings:{ConnectionStringName}' is missing.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<AuditableEntityInterceptor>();

        services.AddDbContext<AccessControlDbContext>((serviceProvider, options) =>
            options
                .UseSqlServer(connectionString)
                .AddInterceptors(serviceProvider.GetRequiredService<AuditableEntityInterceptor>()));

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<ICityRepository, CityRepository>();
        services.AddScoped<ISecurityLevelRepository, SecurityLevelRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<ILocationUsageLock, LocationUsageLock>();
        services.AddScoped<IScpRepository, ScpRepository>();
        services.AddScoped<IScpProvisioningRepository, ScpProvisioningRepository>();
        services.AddScoped<IPendingScpRepository, PendingScpRepository>();
        services.AddScoped<IDriverSettingsRepository, DriverSettingsRepository>();
        services.AddScoped<IScpHardwareStatusRepository, ScpHardwareStatusRepository>();
        services.AddScoped<IControllerCommandRepository, ControllerCommandRepository>();
        services.AddScoped<ICardFormatRepository, CardFormatRepository>();
        services.AddScoped<ICardReadRepository, CardReadRepository>();
        services.AddScoped<IControllerActivityRepository, ControllerActivityRepository>();

        return services;
    }
}
