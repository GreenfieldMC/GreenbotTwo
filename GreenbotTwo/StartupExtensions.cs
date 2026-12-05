using GreenbotTwo.Commands;
using GreenbotTwo.Commands.ApplicationCommands;
using GreenbotTwo.Commands.RedblockCommands;
using GreenbotTwo.Configuration.Models;
using GreenbotTwo.Configuration.Models.CommandPermissions;
using GreenbotTwo.Configuration.Models.CommandPermissions.Commands;
using GreenbotTwo.Configuration.Models.Commands;
using GreenbotTwo.Configuration.Models.Endpoints;
using GreenbotTwo.Interactions;
using GreenbotTwo.Interactions.AccountLink;
using GreenbotTwo.Interactions.BuildApplications;
using GreenbotTwo.Interactions.Redblocks;
using GreenbotTwo.Models.Forms;
using GreenbotTwo.NetCordSupport.Preconditions;
using GreenbotTwo.Services;
using GreenbotTwo.Services.Credentials;
using GreenbotTwo.Services.Interfaces;
using GreenbotTwo.Services.Outbox;
using GreenbotTwo.Services.Outbox.Handlers.Redblocks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetCord;
using NetCord.Gateway;
using NetCord.Hosting.Gateway;
using NetCord.Hosting.Rest;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services;
using NetCord.Services.ApplicationCommands;
using NetCord.Services.ComponentInteractions;
using Serilog;
using Serilog.Exceptions;
using Application = GreenbotTwo.Models.GreenfieldApi.Application;

namespace GreenbotTwo;

public static class StartupExtensions
{
    
    internal static void ConfigureSerilog(this HostApplicationBuilder hostBuilder)
    {
        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.WithExceptionDetails()
            .ReadFrom.Configuration(hostBuilder.Configuration)
            .CreateLogger();
        
        hostBuilder.Logging.AddSerilog(logger: Log.Logger);
    }
    
    /// <summary>
    /// Loads configuration files into the configuration builder.
    /// </summary>
    /// <param name="configBuilder"></param>
    /// <param name="env"></param>
    internal static void LoadConfigurationFiles(this IConfigurationBuilder configBuilder, IHostEnvironment env)
    {
        configBuilder.SetBasePath(env.ContentRootPath)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: false, reloadOnChange: true);
        
        //if there is a setting in the startup to --use-local-appsettings, also load the appsettings.local.json file
        if (Environment.GetCommandLineArgs().Contains("--use-local-appsettings")) 
            configBuilder.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);

        configBuilder.AddEnvironmentVariables();
    }

    /// <summary>
    /// Loads configuration options into the service collection.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="config"></param>
    /// <returns></returns>
    internal static IServiceCollection LoadConfigurationOptions(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<ApplicationSettings>(config);
        services.Configure<ApiEndpointSettings>(config.GetSection("ApiEndpoints"));
        services.Configure<BetapackCommandSettings>(config.GetSection("CommandSettings:BetapackCommand"));
        services.Configure<InstallCommandSettings>(config.GetSection("CommandSettings:InstallCommand"));
        services.Configure<RedblockSettings>(config.GetSection("RedblockSettings"));
        services.Configure<OutboxSettings>(config.GetSection("OutboxSettings"));
        services.AddOptionsWithValidateOnStart<BuilderApplicationSettings>()
            .BindConfiguration("BuilderApplicationSettings");
        services.Configure<CommandPermissionSettings>(config.GetSection("CommandPermissions"));
        services.Configure<ApplicationCommandSettings>(config.GetSection("CommandPermissions:ApplicationCommand"));
        services.Configure<AccountCommandSettings>(config.GetSection("CommandPermissions:AccountCommand"));
        return services;
    }

    /// <summary>
    /// Configures application services into the service collection.
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    internal static IServiceCollection ConfigureServices(this IServiceCollection services)
    {
        services.AddTransient<OAuthClientCredentialsHandler>();
        services.AddTransient<IApplicationService, ApplicationService>();
        services.AddTransient<IAccountLinkService, AccountLinkService>();
        services.AddTransient<IRedblockListService, RedblockListService>();
        services.AddTransient<IRedblockSearchService, RedblockSearchService>();
        services.AddTransient<IRedblockInfoService, RedblockInfoService>();

        // outbox: the poller takes messages of every registered handler's type from the api
        services.AddHostedService<OutboxPollingService>();
        services.AddTransient<IOutboxMessageHandler, RedblockAssignedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockUnassignedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockDeletedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockCompletedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockApprovedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockDeniedHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockNotifySingleHandler>();
        services.AddTransient<IOutboxMessageHandler, RedblockNotifyAllHandler>();
        return services;
    }
    
    /// <summary>
    /// Configures API client services into the service collection.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="apiEndpointSettings"></param>
    /// <returns></returns>
    internal static IServiceCollection ConfigureClientServices(this IServiceCollection services, ApiEndpointSettings apiEndpointSettings)
    {
        services.AddHttpClient<IGreenfieldApiService, GreenfieldApiService>(client =>
            {
                client.BaseAddress = new Uri(apiEndpointSettings.GreenfieldCoreApi.BaseAddress);
            })
            .AddHttpMessageHandler<OAuthClientCredentialsHandler>();

        // the outbox is polled every few seconds, so its requests skip the http client's request logging
        services.AddHttpClient(GreenfieldApiService.QuietClientName, client =>
            {
                client.BaseAddress = new Uri(apiEndpointSettings.GreenfieldCoreApi.BaseAddress);
            })
            .AddHttpMessageHandler<OAuthClientCredentialsHandler>()
            .RemoveAllLoggers();

        services.AddHttpClient<IMojangService, MojangService>(client =>
        {
            client.BaseAddress = new Uri(apiEndpointSettings.MojangApi.BaseAddress);
        });
        services.AddHttpClient<IAuthenticationHubService, AuthenticationHubService>(client =>
        {
            client.BaseAddress = new Uri(apiEndpointSettings.AuthenticationHubApi.BaseAddress);
        });
        return services;
    }

    /// <summary>
    /// Configures Discord services into the service collection.
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    internal static IServiceCollection ConfigureDiscordServices(this IServiceCollection services)
    {
        services
            .AddSerilog(Log.Logger)
            .AddDiscordRest()
            .AddDiscordGateway()
            .AddApplicationCommands(o => o.ResultHandler = new CommandPreconditionResponseHandler())
            .AddComponentInteractions<ButtonInteraction, ButtonInteractionContext>()
            .AddComponentInteractions<ModalInteraction, ModalInteractionContext>()
            .AddComponentInteractions<StringMenuInteraction, StringMenuInteractionContext>();
        
        return services;
    }
        

    /// <summary>
    /// Configures application commands into the host.
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    internal static IHost ConfigureCommands(this IHost app)
    {
        app.AddApplicationCommandModule<InstallCommand>();
        app.AddApplicationCommandModule<CodesCommand>();
        app.AddApplicationCommandModule<BetapackCommand>();
        app.AddApplicationCommandModule<ApplyCommand>();
        app.AddApplicationCommandModule<AccountsCommand>();
        app.AddApplicationCommandModule<ApplicationsCommand>();
        app.AddApplicationCommandModule<RedblockListCommand>();
        return app;
    }
    
    /// <summary>
    /// Configures component interactions into the host.
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    internal static IHost ConfigureInteractions(this IHost app)
    {
        app.AddComponentInteractionModule<ButtonInteractionContext, ApplyInteractions.ApplyMessageButtonInteractions>();
        app.AddComponentInteractionModule<ButtonInteractionContext, ReviewInteractions.ReviewButtonInteractions>();
        app.AddComponentInteractionModule<ModalInteractionContext, ApplyInteractions.ApplyModalInteractions>();
        app.AddComponentInteractionModule<ModalInteractionContext, ReviewInteractions.ReviewModalInteractions>();
        app.AddComponentInteractionModule<StringMenuInteractionContext, ApplyInteractions.ApplyUserSelectionInteractions>();
        app.AddComponentInteractionModule<ButtonInteractionContext, AccountLinkInteractions.AccountLinkButtonInteractions>();
        app.AddComponentInteractionModule<ModalInteractionContext, AccountLinkInteractions.AuthCodeModalInteractions>();
        app.AddComponentInteractionModule<StringMenuInteractionContext, AccountLinkInteractions.AccountLinkSelectUserInteractions>();
        app.AddComponentInteractionModule<ButtonInteractionContext, RedblockListInteractions>();
        app.AddComponentInteractionModule<ModalInteractionContext, RedblockListModalInteractions>();
        app.AddComponentInteractionModule<ButtonInteractionContext, RedblockSearchInteractions>();
        app.AddComponentInteractionModule<ModalInteractionContext, RedblockSearchModalInteractions>();
        return app;
    }
    
}