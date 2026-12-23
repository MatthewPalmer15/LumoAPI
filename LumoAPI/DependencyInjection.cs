using System.Data;
using LumoAPI.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LumoAPI;

public static class DependencyInjection
{
    public static IServiceCollection AddLumo(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LumoOptions>(configuration.GetSection("LumoSettings"));
        services.AddScoped<ILumoPromptEngine, LumoPromptEngine>();
        services.AddSingleton<ILumoChatStore, LumoChatStore>();
        services.AddSingleton<ILumoMemoryEngine, LumoMemoryEngine>();
        return services.AddLumoClient();
    }

    public static IServiceCollection AddLumo(this IServiceCollection services, Action<LumoOptions> configure)
    {
        services.Configure(configure);
        services.AddScoped<ILumoPromptEngine, LumoPromptEngine>();
        services.AddSingleton<ILumoChatStore, LumoChatStore>();
        services.AddSingleton<ILumoMemoryEngine, LumoMemoryEngine>();
        return services.AddLumoClient();
    }

    private static IServiceCollection AddLumoClient(this IServiceCollection services)
    {
        services.AddHttpClient<ILumoClient, LumoClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<LumoOptions>>().Value;
            if (string.IsNullOrWhiteSpace(options.BaseUrl))
                throw new NoNullAllowedException("LumoAPI requires a base url defined");
                    
            client.BaseAddress = new Uri(options.BaseUrl.EndsWith("/") ? options.BaseUrl : $"{options.BaseUrl}/");
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });

        return services;
    }
}
