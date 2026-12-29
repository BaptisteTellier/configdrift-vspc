using BaptisteTellier.Plugin.ConfigDrift.Alarms;
using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using BaptisteTellier.Plugin.ConfigDrift.Status;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using BaptisteTellier.Plugin.ConfigDrift.Vbr;
using BaptisteTellier.Plugin.ConfigDrift.Vspc;
using BaptisteTellier.Plugin.ConfigDrift.WebUi;
using Microsoft.AspNetCore.Authorization;
using Veeam.VSPC.Plugin.SDK.Alarms;
using Veeam.VSPC.Plugin.SDK.Auth;
using Veeam.VSPC.Plugin.SDK.Configuration;
using Veeam.VSPC.Plugin.SDK.Data;
using Veeam.VSPC.Plugin.SDK.Hosting;
using Veeam.VSPC.Plugin.SDK.Scheduling;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;
using Veeam.VSPC.Plugin.SDK.Status;
using Veeam.VSPC.Plugin.SDK.WebUi;

const string portalAdministratorOnly = "PortalAdministratorOnly";

var builder = WebApplication.CreateBuilder(args);

// The host: port, registration with VSPC, mutual TLS, logs and the typed clients of the VSPC services.
builder.AddVspcPlugin();

builder.Services.AddPluginSettings<DriftSettings>();
builder.Services.AddPluginSettingsConfigurationPart<DriftSettings>();

// The versions of the configuration, the changes and the scans: a SQLite file in the data directory of the plugin.
builder.Services.AddVspcPluginSqliteDb<DriftDbContext>(options => options.DatabaseFileName = "configdrift.db");
builder.Services.AddSingleton<DriftQueries>();

// Backup servers: the list comes from VSPC, and the configuration from the servers themselves through VSPC's REST API proxying.
builder.Services.AddSingleton<IBackupServerDirectory, BackupServerDirectory>();
builder.Services.AddSingleton<IVbrProxy, VbrProxy>();
builder.Services.AddSingleton<ConfigReader>();
builder.Services.AddSingleton<Scanner>();
builder.Services.AddSingleton<ScanQueue>();
builder.Services.AddHostedService<ScanWorker>();

// Not the interval of the scans, which the administrator sets in the plugin: how often the job looks at it.
builder.Services.AddPluginJob<ScheduledScanJob>(TimeSpan.FromMinutes(5), initialDelay: TimeSpan.FromSeconds(30));

builder.Services.AddSingleton<IPluginAlarmTemplateSource, DriftAlarms>();
builder.Services.AddSingleton<DriftAlarmPublisher>();
builder.Services.AddSingleton<IPluginStatusSource, DriftStatusSource>();

builder.Services.AddDriftWebUi();
builder.Services.AddVspcPluginRestConventions(typeof(WebUiRegistration).Assembly);

// VSPC does not check the role of the user, and the proxy reads a backup server with the rights of its management
// agent. So this policy is what keeps every other role away from the servers of all companies.
builder.Services.AddAuthorization(options => options.AddPolicy(
    portalAdministratorOnly,
    new AuthorizationPolicyBuilder(VspcUserAuthenticationOptions.DefaultScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new PluginOwnerScopeRequirement())
        .RequireRole(nameof(VspcUserRole.Administrator))
        .Build()));

var app = builder.Build();

// VSPC calls the service endpoints and fetches the package files itself. Only a call that it forwards for a browser
// carries X-Forwarded-For. The REST specification does not expose these paths; this is the second lock on that door.
app.Use(async (context, next) =>
{
    if (context.Request.Headers.ContainsKey("X-Forwarded-For")
        && (context.Request.Path.StartsWithSegments("/api/v1/service") || context.Request.Path.StartsWithSegments("/content")))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next(context);
});

app.UseVspcPluginRestConventions();
app.UseVspcPlugin();
app.MapControllers().RequireAuthorization(portalAdministratorOnly);

app.RunVspcPlugin(args);
