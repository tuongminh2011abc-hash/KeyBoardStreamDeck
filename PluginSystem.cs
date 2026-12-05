using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck.Plugins
{

    public interface IMacroActionPlugin
    {
        string Name { get; }
        string Description { get; }

        void Execute(Dictionary<string, string> context);
    }

    public class PluginLoader
    {
        private readonly Dictionary<string, IMacroActionPlugin> _plugins = new(StringComparer.OrdinalIgnoreCase);

        public void LoadPlugins()
        {
            _plugins.Clear();
            string pluginsDir = Path.Combine(AppContext.BaseDirectory, "plugins");

            if (!Directory.Exists(pluginsDir))
            {
                Directory.CreateDirectory(pluginsDir);
                return;
            }

            string[] dllFiles = Directory.GetFiles(pluginsDir, "*.dll");

            foreach (string dllPath in dllFiles)
            {
                try
                {

                    Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dllPath);

                    var pluginTypes = assembly.GetTypes()
                        .Where(t => typeof(IMacroActionPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

                    foreach (var type in pluginTypes)
                    {
                        if (Activator.CreateInstance(type) is IMacroActionPlugin plugin)
                        {
                            _plugins[plugin.Name] = plugin;
                            System.Diagnostics.Debug.WriteLine($"[PluginLoader]  load plugin: {plugin.Name}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[PluginLoader] Li khi load {Path.GetFileName(dllPath)}: {ex.Message}");
                }
            }
        }

        public IMacroActionPlugin? GetPlugin(string name)
        {
            if (_plugins.TryGetValue(name, out var plugin))
                return plugin;
            return null;
        }

        public IEnumerable<IMacroActionPlugin> GetAllPlugins() => _plugins.Values;
    }
}
