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

// Controller activity log (docs/plans/step-9a-part1-controller-activity-log.md): every transaction and every other driver
// reply is queued by ActivityRecorder and stored by ActivityWriterService. The writer is the FIRST hosted service so it
// stops LAST (hosted services stop in reverse): it still stores the driver-stopped row and drains the queue.
builder.Services.AddSingleton<ActivityRecorder>();
builder.Services.AddHostedService<ActivityWriterService>();

// IP Server controllers (step 4e): connected by DriverLifetimeService before the IP Client listener opens, then kept
// equal to the records every 10 s. Same singleton-plus-hosted-service pattern.
builder.Services.AddSingleton<IpServerConnectionService>();

// Order matters: the driver starts before replies are processed and stops after (hosted services stop in reverse).
builder.Services.AddHostedService<DriverLifetimeService>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<IpServerConnectionService>());
builder.Services.AddHostedService<ReplyProcessingService>();

// Live hardware state for the Web's controller workspace: 404 / 407 every 30 s and after change-of-state events (step 4c).
// One instance serves both as hosted service (polling) and as the reply handler ReplyProcessingService calls.
builder.Services.AddSingleton<HardwareStatusService>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<HardwareStatusService>());

// Card transactions (3:x raw, 5:x / 6:x formatted) → CardReads, for the Web's Card reads page (spec §7.4).
builder.Services.AddSingleton<CardReadRecorder>();

// Command outbox (spec §3.3): posts operational commands queued in the Web (e.g. OSDP reader linking, 308 mode 29) to
// online controllers and completes them from the command status. Same singleton-plus-hosted-service pattern.
builder.Services.AddSingleton<CommandDispatchService>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<CommandDispatchService>());

// Shows the driver's start values (appsettings.json "Aero") on the Web's Gateway driver page, plus a heartbeat.
builder.Services.AddHostedService<DriverStateReportingService>();

// Needs only the database: published versions get their command list even while no controller is connected.
builder.Services.AddHostedService<ConfigurationCompileService>();

// Apply engine (milestone 4c): sessions are handed over by ControllerProvisioningService; also a hosted service (5 s loop).
builder.Services.AddSingleton<ConfigurationApplyService>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<ConfigurationApplyService>());

var host = builder.Build();
host.Run();
