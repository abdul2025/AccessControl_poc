using AccessControl.Application.Features.CardFormats;
using AccessControl.Application.Features.CardFormats.Interfaces;
using AccessControl.Application.Features.CardReads;
using AccessControl.Application.Features.CardReads.Interfaces;
using AccessControl.Application.Features.ControllerActivity;
using AccessControl.Application.Features.ControllerActivity.Interfaces;
using AccessControl.Application.Features.ControllerCommands;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Application.Features.DriverSettings;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Application.Features.Cities;
using AccessControl.Application.Features.Cities.Interfaces;
using AccessControl.Application.Features.Locations;
using AccessControl.Application.Features.Locations.Interfaces;
using AccessControl.Application.Features.Organizations;
using AccessControl.Application.Features.Organizations.Interfaces;
using AccessControl.Application.Features.PendingScps;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Application.Features.ScpHardwareStatus;
using AccessControl.Application.Features.ScpHardwareStatus.Interfaces;
using AccessControl.Application.Features.ScpProvisioning;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.Interfaces;
using AccessControl.Application.Features.SecurityLevels;
using AccessControl.Application.Features.SecurityLevels.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccessControl.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<ICityService, CityService>();
        services.AddScoped<ISecurityLevelService, SecurityLevelService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IScpService, ScpService>();
        services.AddScoped<IScpProvisioningService, ScpProvisioningService>();
        services.AddScoped<IPendingScpService, PendingScpService>();
        services.AddScoped<IDriverSettingsService, DriverSettingsService>();
        services.AddScoped<IScpHardwareStatusService, ScpHardwareStatusService>();
        services.AddScoped<IControllerCommandService, ControllerCommandService>();
        services.AddScoped<IControllerCommandDispatchService, ControllerCommandDispatchService>();
        services.AddScoped<ICardFormatService, CardFormatService>();
        services.AddScoped<ICardReadService, CardReadService>();
        services.AddScoped<IControllerActivityService, ControllerActivityService>();

        return services;
    }
}
