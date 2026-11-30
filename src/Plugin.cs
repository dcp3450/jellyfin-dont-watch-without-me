using System.Runtime.Loader;
using System.Runtime.InteropServices;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

[assembly: Guid(Jellyfin.Plugin.WatchTogether.Plugin.PluginIdString)]

namespace Jellyfin.Plugin.WatchTogether;

public sealed class Plugin : BasePlugin
{
    public const string PluginIdString = "a670ba03-1c7c-4f64-9466-cfa7c891e61b";
    public static readonly Guid PluginId = new(PluginIdString);

    public Plugin()
    {
        var assembly = typeof(Plugin).Assembly;
        SetAttributes(assembly.Location, Path.GetDirectoryName(assembly.Location)!, assembly.GetName().Version!);
        SetId(PluginId);
    }

    public override string Name => "Don't Watch Without Me";
    public override string Description => "Share requests to watch movies, shows and episodes together.";
}

public sealed class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost applicationHost)
    {
        services.AddSingleton<RequestStore>();
        services.AddHostedService<WebTransformation>();
    }
}

public sealed class WebTransformation(ILogger<WebTransformation> logger) : IHostedService
{
    private const string Script = """
        <script defer src="../WatchTogether/client.js"></script>
        """;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var assembly = AssemblyLoadContext.All.SelectMany(context => context.Assemblies)
                .FirstOrDefault(candidate => candidate.GetName().Name == "Jellyfin.Plugin.FileTransformation");
            var register = assembly?.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface")
                ?.GetMethod("RegisterTransformation");
            if (register is null)
            {
                logger.LogWarning("Don't Watch Without Me requires File Transformation for its web controls.");
                return Task.CompletedTask;
            }

            var payloadType = register.GetParameters()[0].ParameterType;
            var payload = Activator.CreateInstance(payloadType)!;
            var indexer = payloadType.GetProperty("Item", [typeof(string)])!;
            var valueType = payloadType.Assembly.GetType("Newtonsoft.Json.Linq.JValue", throwOnError: true)!;
            var fields = new Dictionary<string, string>
            {
                ["id"] = Plugin.PluginId.ToString(),
                ["fileNamePattern"] = "index.html",
                ["callbackAssembly"] = typeof(WebTransformation).Assembly.FullName!,
                ["callbackClass"] = typeof(WebTransformation).FullName!,
                ["callbackMethod"] = nameof(Transform)
            };

            foreach (var (key, value) in fields)
            {
                indexer.SetValue(payload, Activator.CreateInstance(valueType, [value]), [key]);
            }

            register.Invoke(null, [payload]);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not register the Don't Watch Without Me web controls.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public static string Transform(TransformationPayload payload)
    {
        var index = payload.Contents.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return index < 0 || payload.Contents.Contains(Script, StringComparison.Ordinal)
            ? payload.Contents
            : payload.Contents.Insert(index, Script);
    }

    public sealed class TransformationPayload
    {
        public string Contents { get; set; } = string.Empty;
    }
}
