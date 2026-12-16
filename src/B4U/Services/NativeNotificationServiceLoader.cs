using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using B4U.Configuration;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Loads optional platform-native notification implementations without making the main app platform-specific.
/// </summary>
public static class NativeNotificationServiceLoader
{
    private const string WindowsAssemblyName = "B4U.Platform.Windows";
    private const string WindowsFactoryTypeName = "B4U.Platform.Windows.WindowsNativeNotificationServiceFactory";
    private static readonly object ResolverLock = new();
    private static readonly List<string> PlatformAssemblyDirectories = [];
    private static bool platformResolverRegistered;

    /// <summary>
    /// Creates the best available native notification service for the current platform.
    /// </summary>
    public static INativeNotificationService Create(UserSettings userSettings, ILogger logger)
    {
        if (OperatingSystem.IsWindows())
        {
            INativeNotificationService? windowsService = TryCreate(
                WindowsAssemblyName,
                WindowsFactoryTypeName,
                userSettings,
                logger);

            if (windowsService != null)
            {
                return windowsService;
            }
        }

        return new UnsupportedNativeNotificationService();
    }

    private static INativeNotificationService? TryCreate(
        string assemblyName,
        string factoryTypeName,
        UserSettings userSettings,
        ILogger logger)
    {
        try
        {
            Assembly assembly = LoadPlatformAssembly(assemblyName, logger);
            Type? factoryType = assembly.GetType(factoryTypeName, throwOnError: false);
            if (factoryType == null)
            {
                logger.Warning("Native notification platform assembly {AssemblyName} did not contain {FactoryType}", assemblyName, factoryTypeName);
                return null;
            }

            if (Activator.CreateInstance(factoryType) is not INativeNotificationServiceFactory factory)
            {
                logger.Warning("Native notification factory {FactoryType} does not implement {Interface}", factoryTypeName, nameof(INativeNotificationServiceFactory));
                return null;
            }

            return factory.Create(logger);
        }
        catch (Exception ex)
        {
            logger.Information(ex, "Native notification platform assembly {AssemblyName} is unavailable", assemblyName);
            return null;
        }
    }

    private static Assembly LoadPlatformAssembly(string assemblyName, ILogger logger)
    {
        try
        {
            return Assembly.Load(assemblyName);
        }
        catch (FileNotFoundException)
        {
            string assemblyFileName = assemblyName + ".dll";
            string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Platform", "Windows", assemblyFileName);
            if (!File.Exists(assemblyPath))
            {
                assemblyPath = Path.Combine(AppContext.BaseDirectory, assemblyFileName);
            }
            if (!File.Exists(assemblyPath))
            {
                throw;
            }

            RegisterPlatformAssemblyDirectory(Path.GetDirectoryName(assemblyPath)!, logger);
            logger.Information("Loading native notification platform assembly from {AssemblyPath}", assemblyPath);
            return AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
        }
    }

    private static void RegisterPlatformAssemblyDirectory(string assemblyDirectory, ILogger logger)
    {
        lock (ResolverLock)
        {
            if (!ContainsPlatformAssemblyDirectory(assemblyDirectory))
            {
                PlatformAssemblyDirectories.Add(assemblyDirectory);
            }

            if (platformResolverRegistered)
            {
                return;
            }

            AssemblyLoadContext.Default.Resolving += (_, assemblyName) =>
            {
                lock (ResolverLock)
                {
                    foreach (string directory in PlatformAssemblyDirectories)
                    {
                        string candidatePath = Path.Combine(directory, assemblyName.Name + ".dll");
                        if (!File.Exists(candidatePath))
                        {
                            continue;
                        }

                        logger.Debug("Resolved native notification dependency {AssemblyName} from {AssemblyPath}", assemblyName.Name, candidatePath);
                        return AssemblyLoadContext.Default.LoadFromAssemblyPath(candidatePath);
                    }
                }

                return null;
            };

            platformResolverRegistered = true;
        }
    }

    private static bool ContainsPlatformAssemblyDirectory(string assemblyDirectory)
    {
        foreach (string existingDirectory in PlatformAssemblyDirectories)
        {
            if (string.Equals(existingDirectory, assemblyDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
