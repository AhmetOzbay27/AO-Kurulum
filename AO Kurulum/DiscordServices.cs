using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AOKurulum
{
    public interface IDiscordService : IDisposable
    {
        bool IsActive { get; }
        void UpdateStatus(string packageName, string statusTemplate, int progressPercent, string stage);
    }

    public static class DiscordServiceFactory
    {
        public static IDiscordService Create(InstallerConfiguration configuration, string runtimeBaseDirectory)
        {
            DiscordPresenceConfiguration discord = configuration?.Gaming?.DiscordPresence ?? new DiscordPresenceConfiguration();
            if (!discord.Enabled)
                return NullDiscordService.Instance;

            string pluginPath = ResolvePluginPath(discord, runtimeBaseDirectory);
            if (!string.IsNullOrWhiteSpace(pluginPath) && File.Exists(pluginPath))
            {
                try
                {
                    return PluginDiscordService.TryCreate(pluginPath, discord.ApplicationId)
                        ?? new FileDiscordService();
                }
                catch
                {
                    return new FileDiscordService();
                }
            }

            return new FileDiscordService();
        }

        private static string ResolvePluginPath(DiscordPresenceConfiguration discord, string runtimeBaseDirectory)
        {
            string configured = (discord?.PluginPath ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
                return configured;
            string pluginDirectory = Path.Combine(runtimeBaseDirectory ?? AppContext.BaseDirectory, "Plugins");
            string[] candidates = new[]
            {
                Path.Combine(pluginDirectory, "discord_rpc.dll"),
                Path.Combine(pluginDirectory, "AOKurulum.DiscordPlugin.dll"),
                Path.Combine(pluginDirectory, "DiscordPlugin.dll")
            };
            return candidates.FirstOrDefault(File.Exists) ?? string.Empty;
        }
    }

    public sealed class NullDiscordService : IDiscordService
    {
        public static readonly NullDiscordService Instance = new NullDiscordService();
        public bool IsActive => false;
        public void Dispose()
        {
        }
        public void UpdateStatus(string packageName, string statusTemplate, int progressPercent, string stage)
        {
        }
    }

    public sealed class FileDiscordService : IDiscordService
    {
        private readonly string targetPath = Path.Combine(Path.GetTempPath(), "AO_DiscordPresence.txt");
        public bool IsActive => true;

        public void UpdateStatus(string packageName, string statusTemplate, int progressPercent, string stage)
        {
            string template = string.IsNullOrWhiteSpace(statusTemplate)
                ? "{PackageName} kuruluyor (%{Progress})"
                : statusTemplate;
            string status = template
                .Replace("{PackageName}", string.IsNullOrWhiteSpace(packageName) ? "Setup" : packageName)
                .Replace("%{Progress}", progressPercent.ToString())
                .Replace("{Stage}", stage ?? "Installing");
            File.WriteAllText(targetPath, DateTime.Now.ToString("O") + " | " + status);
        }

        public void Dispose()
        {
        }
    }

    public sealed class PluginDiscordService : IDiscordService
    {
        private readonly object pluginInstance;
        private readonly MethodInfo updateMethod;
        private readonly MethodInfo disposeMethod;
        public bool IsActive => pluginInstance != null && updateMethod != null;

        private PluginDiscordService(object instance, MethodInfo update, MethodInfo dispose)
        {
            pluginInstance = instance;
            updateMethod = update;
            disposeMethod = dispose;
        }

        public static IDiscordService TryCreate(string pluginAssemblyPath, string applicationId)
        {
            Assembly assembly = Assembly.LoadFrom(pluginAssemblyPath);
            Type pluginType = assembly
                .GetTypes()
                .FirstOrDefault(t => t.IsClass && !t.IsAbstract && t.GetMethod("UpdateStatus", BindingFlags.Public | BindingFlags.Instance) != null);
            if (pluginType == null)
                return null;

            object instance = Activator.CreateInstance(pluginType);
            MethodInfo initialize = pluginType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance);
            initialize?.Invoke(instance, new object[] { applicationId ?? string.Empty });

            MethodInfo update = pluginType.GetMethod("UpdateStatus", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo dispose = pluginType.GetMethod("Dispose", BindingFlags.Public | BindingFlags.Instance);
            if (update == null)
                return null;

            return new PluginDiscordService(instance, update, dispose);
        }

        public void UpdateStatus(string packageName, string statusTemplate, int progressPercent, string stage)
        {
            updateMethod.Invoke(pluginInstance, new object[]
            {
                packageName ?? string.Empty,
                statusTemplate ?? string.Empty,
                progressPercent,
                stage ?? string.Empty
            });
        }

        public void Dispose()
        {
            disposeMethod?.Invoke(pluginInstance, null);
        }
    }
}
