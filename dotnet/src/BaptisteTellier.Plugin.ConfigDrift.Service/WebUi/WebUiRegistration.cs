using BaptisteTellier.Plugin.ConfigDrift.WebUi.Api;

namespace BaptisteTellier.Plugin.ConfigDrift.WebUi;

/// <summary>Registers the classes behind the generated controllers, and marks their assembly.</summary>
public static class WebUiRegistration
{
    public static IServiceCollection AddDriftWebUi(this IServiceCollection services)
    {
        services.AddScoped<DriftControllerImpl>();
        services.AddScoped<ServersControllerImpl>();
        services.AddScoped<SettingsControllerImpl>();
        services.AddScoped<AboutControllerImpl>();
        return services;
    }
}
