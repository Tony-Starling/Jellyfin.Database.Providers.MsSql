using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;


namespace Jellyfin.Database.Providers.MsSql
{
    internal class RuntimeDependencyLoader : AssemblyLoadContext
    {
        private readonly string _runtimeBasePath;

        public RuntimeDependencyLoader(string runtimeBasePath)
            : base("RuntimeDependencyLoader", isCollectible: true)
        {
            _runtimeBasePath = runtimeBasePath ?? throw new ArgumentNullException(nameof(runtimeBasePath));

            // Set up resolving for both managed and native dependencies
            Resolving += OnResolving;
            ResolvingUnmanagedDll += OnResolvingUnmanagedDll;
        }

        private nint OnResolvingUnmanagedDll(Assembly assembly, string arg2)
        {
            string runtimeIdentifier = GetRuntimeIdentifier();
            string[] searchPaths = new[]
            {
            Path.Combine(_runtimeBasePath, "runtimes", runtimeIdentifier, "native"),
            Path.Combine(_runtimeBasePath, "native")
        };

            foreach (var path in searchPaths)
            {
                string libraryPath = Path.Combine(path, $"{assembly.GetName().Name}.dll");
                if (File.Exists(libraryPath))
                {
                    return LoadUnmanagedDllFromPath(libraryPath);
                }

                // Try with platform-specific extensions
#pragma warning disable CS8604 // Possible null reference argument.
                string platformLibraryPath = GetPlatformSpecificLibraryPath(path, assembly.GetName().Name);
#pragma warning restore CS8604 // Possible null reference argument.
                if (File.Exists(platformLibraryPath))
                {
                    return LoadUnmanagedDllFromPath(platformLibraryPath);
                }
            }

            return IntPtr.Zero;
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            return null; // Let the default context try first
        }

        private Assembly? OnResolving(AssemblyLoadContext context, AssemblyName assemblyName)
        {
            // Try to load from runtime-specific folders
            string runtimeIdentifier = GetRuntimeIdentifier();
            string[] searchPaths = new[]
            {
                Path.Combine(_runtimeBasePath, "runtimes", runtimeIdentifier, "lib", "net9.0"),
                Path.Combine(_runtimeBasePath, "runtimes", runtimeIdentifier, "lib"),
                Path.Combine(_runtimeBasePath, "lib", "net9.0"),
                Path.Combine(_runtimeBasePath, "lib")
            };

            foreach (var path in searchPaths)
            {
                string assemblyPath = Path.Combine(path, $"{assemblyName.Name}.dll");
                if (File.Exists(assemblyPath))
                {
                    return context.LoadFromAssemblyPath(assemblyPath);
                }
            }

            return null;
        }



        private string GetRuntimeIdentifier()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.X64 => "win-x64",
                    Architecture.X86 => "win-x86",
                    Architecture.Arm64 => "win-arm64",
                    _ => "win"
                };
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.X64 => "linux-x64",
                    Architecture.X86 => "linux-x86",
                    Architecture.Arm => "linux-arm",
                    Architecture.Arm64 => "linux-arm64",
                    _ => "linux"
                };
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.X64 => "osx-x64",
                    Architecture.Arm64 => "osx-arm64",
                    _ => "osx"
                };
            }

            return "any";
        }

        private string GetPlatformSpecificLibraryPath(string basePath, string libraryName)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return Path.Combine(basePath, $"{libraryName}.dll");
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return Path.Combine(basePath, $"lib{libraryName}.so");
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return Path.Combine(basePath, $"lib{libraryName}.dylib");
            }

            return Path.Combine(basePath, $"{libraryName}.dll");
        }
    }
}
