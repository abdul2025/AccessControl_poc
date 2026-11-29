using AccessControl.Application;
using AccessControl.Application.Common.Interfaces;
using AccessControl.Gateway.Auditing;
using AccessControl.Gateway.Services;
using AccessControl.Infrastructure;
using AccessControl.Infrastructure.Aero;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = Host.CreateApplicationBuilder(args);

// Console app in development; Windows Service when installed with sc.exe / New-Service.
builder.Services.AddWindowsService(options => options.ServiceName = "AccessControl Gateway");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAeroDriver(builder.Configuration);

// No HTTP request here: audit columns written by the Gateway are attributed to the service itself.
builder.Services.Replace(ServiceDescriptor.Scoped<ICurrentUser, GatewayCurrentUser>());

// Decides accept / list as available for every controller that calls in (spec §5.0; milestone 4a).
builder.Services.AddSingleton<ControllerProvisioningService>();

// Order matters: the driver starts before replies are processed and stops after (hosted services stop in reverse).
builder.Services.AddHostedService<DriverLifetimeService>();
builder.Services.AddHostedService<ReplyProcessingService>();

// Shows the driver's start values (appsettings.json "Aero") on the Web's Gateway driver page, plus a heartbeat.
builder.Services.AddHostedService<DriverStateReportingService>();

// Needs only the database: published versions get their command list even while no controller is connected.
builder.Services.AddHostedService<ConfigurationCompileService>();

var host = builder.Build();
host.Run();
