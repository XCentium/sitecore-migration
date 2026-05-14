using Nevnet.Sitecore.Migration.Runtime.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime.Plugins
{
    public static class MigrationPluginInvoker
    {
        private static readonly object resolveLock = new object();
        private static readonly HashSet<string> probeDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool assemblyResolveHooked;

        public sealed class ResolvedEntryPoint
        {
            public ResolvedEntryPoint(string name, Func<IMigrationBuilder, Task> configure)
            {
                Name = name;
                Configure = configure;
            }

            public string Name { get; }
            public Func<IMigrationBuilder, Task> Configure { get; }
        }

        public static Task<Func<IMigrationBuilder, Task>> ResolveAsync(string assemblyPath = null, string entryPoint = null)
        {
            var assemblies = ResolveAssemblies(assemblyPath).ToList();
            if (assemblies.Count == 0)
            {
                throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, entryPoint));
            }

            var candidateMethods = assemblies
                .Where(assembly => assembly != null)
                .SelectMany(assembly => FindCandidateMethods(assembly, entryPoint))
                .ToList();

            if (candidateMethods.Count == 0)
            {
                throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, entryPoint));
            }

            if (candidateMethods.Count > 1 && string.IsNullOrWhiteSpace(entryPoint))
            {
                var names = string.Join(", ", candidateMethods.Select(method => method.DeclaringType.FullName + "." + method.Name));
                throw new InvalidOperationException($"Multiple migration entry points were found. Specify --entry-point. Matches: {names}");
            }

            var method = candidateMethods[0];
            return Task.FromResult(CreateConfigurator(method));
        }

        public static Task<IReadOnlyList<ResolvedEntryPoint>> ResolveManyAsync(string assemblyPath, IEnumerable<string> entryPoints)
        {
            if (entryPoints == null)
                throw new ArgumentNullException(nameof(entryPoints));

            var requestedEntryPoints = entryPoints
                .Where(entryPoint => !string.IsNullOrWhiteSpace(entryPoint))
                .Select(entryPoint => entryPoint.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (requestedEntryPoints.Length == 0)
                throw new ArgumentException("At least one migration entry point is required.", nameof(entryPoints));

            var assemblies = ResolveAssemblies(assemblyPath).ToList();
            if (assemblies.Count == 0)
            {
                throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, null));
            }

            var candidateMethods = assemblies
                .Where(assembly => assembly != null)
                .SelectMany(assembly => FindCandidateMethods(assembly, null))
                .ToList();

            if (candidateMethods.Count == 0)
            {
                throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, null));
            }

            var resolved = new List<ResolvedEntryPoint>(requestedEntryPoints.Length);
            foreach (var requestedEntryPoint in requestedEntryPoints)
            {
                var matches = candidateMethods
                    .Where(method => IsMatch(GetMigrationEntryAttribute(method), method, requestedEntryPoint))
                    .ToList();

                if (matches.Count == 0)
                    throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, requestedEntryPoint));

                if (matches.Count > 1)
                {
                    var names = string.Join(", ", matches.Select(method => method.DeclaringType.FullName + "." + method.Name));
                    throw new InvalidOperationException($"Multiple migration entry points were found for '{requestedEntryPoint}'. Specify a more specific name. Matches: {names}");
                }

                var method = matches[0];
                var attribute = GetMigrationEntryAttribute(method);
                resolved.Add(new ResolvedEntryPoint(attribute.Name, CreateConfigurator(method)));
            }

            return Task.FromResult((IReadOnlyList<ResolvedEntryPoint>)resolved);
        }

        private static string BuildNoEntryPointMessage(string assemblyPath, string entryPoint)
        {
            if (!string.IsNullOrWhiteSpace(assemblyPath))
            {
                var pluginPath = Path.GetFullPath(assemblyPath);
                var target = string.IsNullOrWhiteSpace(entryPoint)
                    ? "a migration entry point"
                    : $"migration entry point '{entryPoint}'";

                return $"No {target} was found in '{pluginPath}'.";
            }

            return "No migration entry point was found. Specify --plugin-assembly and --entry-point, or place a plugin DLL in the local plugins folder.";
        }

        private static Func<IMigrationBuilder, Task> CreateConfigurator(MethodInfo method)
        {
            return async builder =>
            {
                if (builder == null)
                    throw new ArgumentNullException(nameof(builder));

                var targetInstance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType);
                var invoked = method.Invoke(targetInstance, new object[] { builder });

                if (method.ReturnType == typeof(void))
                    return;

                if (method.ReturnType == typeof(Task))
                {
                    var task = invoked as Task;
                    if (task == null)
                        throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' did not return a Task instance.");

                    await task.ConfigureAwait(false);
                    return;
                }

                if (method.ReturnType == typeof(InstructionGenerator) || method.ReturnType == typeof(IMigrationBuilder))
                    return;

                if (IsTaskOfSupportedType(method.ReturnType))
                {
                    var task = invoked as Task;
                    if (task == null)
                        throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' did not return a compatible Task instance.");

                    await task.ConfigureAwait(false);
                    return;
                }

                throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' returned an unsupported type.");
            };
        }

        private static IEnumerable<Assembly> ResolveAssemblies(string assemblyPath)
        {
            if (!string.IsNullOrWhiteSpace(assemblyPath))
            {
                var pluginPath = Path.GetFullPath(assemblyPath);
                if (!File.Exists(pluginPath))
                    throw new FileNotFoundException("The plugin assembly could not be found.", pluginPath);

                RegisterProbeDirectory(Path.GetDirectoryName(pluginPath));
                yield return Assembly.LoadFrom(pluginPath);
                yield break;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly == null || assembly.IsDynamic)
                    continue;

                if (seen.Add(assembly.FullName))
                    yield return assembly;
            }

            var baseDir = AppContext.BaseDirectory;
            if (!Directory.Exists(baseDir))
                yield break;

            var pluginDir = Path.Combine(baseDir, "plugins");
            if (!Directory.Exists(pluginDir))
                yield break;

            foreach (var file in Directory.EnumerateFiles(pluginDir, "*.dll", SearchOption.TopDirectoryOnly))
            {
                Assembly assembly;
                try
                {
                    RegisterProbeDirectory(Path.GetDirectoryName(file));
                    assembly = Assembly.LoadFrom(file);
                }
                catch
                {
                    continue;
                }

                if (assembly == null || assembly.IsDynamic)
                    continue;

                if (seen.Add(assembly.FullName))
                    yield return assembly;
            }
        }

        private static void RegisterProbeDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                return;

            lock (resolveLock)
            {
                if (!probeDirectories.Add(Path.GetFullPath(directory)))
                    return;

                if (assemblyResolveHooked)
                    return;

                AppDomain.CurrentDomain.AssemblyResolve += ResolveMissingAssembly;
                assemblyResolveHooked = true;
            }
        }

        private static Assembly ResolveMissingAssembly(object sender, ResolveEventArgs args)
        {
            var assemblyName = new AssemblyName(args.Name).Name;
            if (string.IsNullOrWhiteSpace(assemblyName))
                return null;

            if (IsFrameworkOnlyAssembly(assemblyName) && !IsDotNetFrameworkRuntime())
            {
                throw new InvalidOperationException(
                    $"The plugin references '{assemblyName}', which is only available when the CLI runs on the .NET Framework host. " +
                    "Use the net481 build of Migrate.exe or remove that dependency from the plugin.");
            }

            var candidateDirectories = new List<string>();
            var requestingAssembly = args.RequestingAssembly;
            var requestingDirectory = requestingAssembly == null
                ? null
                : Path.GetDirectoryName(requestingAssembly.Location);

            lock (resolveLock)
            {
                if (!string.IsNullOrWhiteSpace(requestingDirectory))
                    candidateDirectories.Add(Path.GetFullPath(requestingDirectory));

                candidateDirectories.AddRange(probeDirectories);
            }

            foreach (var directory in candidateDirectories.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var candidatePath = Path.Combine(directory, assemblyName + ".dll");
                if (!File.Exists(candidatePath))
                    continue;

                try
                {
                    return Assembly.LoadFrom(candidatePath);
                }
                catch
                {
                    continue;
                }
            }

            return null;
        }

        private static bool IsFrameworkOnlyAssembly(string assemblyName)
        {
            return string.Equals(assemblyName, "System.Web", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assemblyName, "System.Web.Extensions", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDotNetFrameworkRuntime()
        {
            return RuntimeInformation.FrameworkDescription.IndexOf(".NET Framework", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IEnumerable<MethodInfo> FindCandidateMethods(Assembly assembly, string entryPoint)
        {
            foreach (var type in SafeGetTypes(assembly))
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                {
                    var attribute = method.GetCustomAttributes(typeof(MigrationEntryAttribute), false)
                        .OfType<MigrationEntryAttribute>()
                        .FirstOrDefault();

                    if (attribute == null)
                        continue;

                    if (!IsMatch(attribute, method, entryPoint))
                        continue;

                    if (!IsValidSignature(method))
                        continue;

                    yield return method;
                }
            }
        }

        private static MigrationEntryAttribute GetMigrationEntryAttribute(MethodInfo method)
        {
            return method.GetCustomAttributes(typeof(MigrationEntryAttribute), false)
                .OfType<MigrationEntryAttribute>()
                .FirstOrDefault();
        }

        private static bool IsMatch(MigrationEntryAttribute attribute, MethodInfo method, string entryPoint)
        {
            if (string.IsNullOrWhiteSpace(entryPoint))
                return true;

            if (attribute.Name.Equals(entryPoint, StringComparison.OrdinalIgnoreCase))
                return true;

            if (method.Name.Equals(entryPoint, StringComparison.OrdinalIgnoreCase))
                return true;

            return string.Equals(method.DeclaringType.FullName + "." + method.Name, entryPoint, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsValidSignature(MethodInfo method)
        {
            return method.GetParameters().Length == 1
                && method.GetParameters()[0].ParameterType == typeof(IMigrationBuilder)
                && (method.ReturnType == typeof(void)
                    || method.ReturnType == typeof(Task)
                    || method.ReturnType == typeof(InstructionGenerator)
                    || method.ReturnType == typeof(IMigrationBuilder)
                    || IsTaskOfSupportedType(method.ReturnType));
        }

        private static bool IsTaskOfSupportedType(Type returnType)
        {
            return returnType != null
                && returnType.IsGenericType
                && returnType.GetGenericTypeDefinition() == typeof(Task<>)
                && (returnType.GetGenericArguments()[0] == typeof(InstructionGenerator)
                    || returnType.GetGenericArguments()[0] == typeof(IMigrationBuilder));
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(type => type != null);
            }
        }
    }
}
