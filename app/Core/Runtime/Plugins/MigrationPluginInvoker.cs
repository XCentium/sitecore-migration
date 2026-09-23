using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Plugins;

namespace Nevnet.Sitecore.Migration.Runtime.Plugins
{
    public static class MigrationPluginInvoker
    {
        private static readonly object ResolveLock = new object();
        private static readonly HashSet<string> ProbeDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool assemblyResolveHooked;

        public sealed class ResolvedEntryPoint
        {
            internal ResolvedEntryPoint(
                string name,
                string description,
                string declaringType,
                string methodName,
                bool signatureValid,
                bool sdkCompatible,
                string diagnostic,
                Func<IMigrationJob, CancellationToken, Task> run)
            {
                Name = name;
                Description = description;
                DeclaringType = declaringType;
                MethodName = methodName;
                SignatureValid = signatureValid;
                SdkCompatible = sdkCompatible;
                Diagnostic = diagnostic;
                Run = run;
            }

            public string Name { get; }
            public string Description { get; }
            public string DeclaringType { get; }
            public string MethodName { get; }
            public bool SignatureValid { get; }
            public bool SdkCompatible { get; }
            public string Diagnostic { get; }
            public Func<IMigrationJob, CancellationToken, Task> Run { get; }
        }

        public static Task<IReadOnlyList<ResolvedEntryPoint>> DiscoverAsync(string assemblyPath = null)
        {
            var entries = ResolveAssemblies(assemblyPath)
                .SelectMany(assembly =>
                {
                    var compatibility = GetSdkCompatibility(assembly);
                    if (!compatibility.referencesSdk)
                        return Enumerable.Empty<ResolvedEntryPoint>();
                    if (!compatibility.compatible)
                        throw new InvalidOperationException(compatibility.diagnostic);
                    return FindAttributedMethods(assembly)
                        .Select(method => CreateEntry(method, compatibility.compatible, compatibility.diagnostic));
                })
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return Task.FromResult((IReadOnlyList<ResolvedEntryPoint>)entries);
        }

        public static async Task<IReadOnlyList<ResolvedEntryPoint>> ResolveManyAsync(string assemblyPath, IEnumerable<string> entryPoints)
        {
            if (entryPoints == null)
                throw new ArgumentNullException(nameof(entryPoints));

            var requested = entryPoints
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .ToArray();
            if (requested.Length == 0)
                throw new ArgumentException("At least one migration entry is required.", nameof(entryPoints));

            var discovered = await DiscoverAsync(assemblyPath).ConfigureAwait(false);
            if (discovered.Count == 0)
                throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, null));

            var result = new List<ResolvedEntryPoint>(requested.Length);
            foreach (var name in requested)
            {
                var matches = discovered.Where(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length == 0)
                    throw new InvalidOperationException(BuildNoEntryPointMessage(assemblyPath, name));
                if (matches.Length > 1)
                    throw new InvalidOperationException($"Multiple migration entries are named '{name}'.");
                if (!matches[0].SdkCompatible || !matches[0].SignatureValid)
                    throw new InvalidOperationException(matches[0].Diagnostic);
                result.Add(matches[0]);
            }

            return result;
        }

        private static ResolvedEntryPoint CreateEntry(MethodInfo method, bool sdkCompatible, string sdkDiagnostic)
        {
            var attribute = method.GetCustomAttributes(typeof(MigrationEntryAttribute), false)
                .OfType<MigrationEntryAttribute>()
                .Single();
            var signatureDiagnostic = ValidateSignature(method);
            var signatureValid = signatureDiagnostic == null;
            var diagnostic = !sdkCompatible ? sdkDiagnostic : signatureDiagnostic;

            return new ResolvedEntryPoint(
                attribute.Name,
                attribute.Description,
                method.DeclaringType?.FullName ?? string.Empty,
                method.Name,
                signatureValid,
                sdkCompatible,
                diagnostic,
                signatureValid && sdkCompatible ? (Func<IMigrationJob, CancellationToken, Task>)(async (job, cancellationToken) =>
                {
                    try
                    {
                        var task = method.Invoke(null, new object[] { job, cancellationToken }) as Task;
                        if (task == null)
                            throw new InvalidOperationException($"Migration entry '{attribute.Name}' returned a null task.");
                        await task.ConfigureAwait(false);
                    }
                    catch (TargetInvocationException exception) when (exception.InnerException != null)
                    {
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                        throw;
                    }
                }) : null);
        }

        private static string ValidateSignature(MethodInfo method)
        {
            var parameters = method.GetParameters();
            if (!method.IsStatic || method.ContainsGenericParameters || method.ReturnType != typeof(Task) ||
                parameters.Length != 2 || parameters[0].ParameterType != typeof(IMigrationJob) ||
                parameters[1].ParameterType != typeof(CancellationToken))
            {
                return $"Migration entry '{method.DeclaringType?.FullName}.{method.Name}' must be a non-generic static method with signature " +
                    "Task Method(IMigrationJob job, CancellationToken cancellationToken).";
            }

            return null;
        }

        private static (bool referencesSdk, bool compatible, string diagnostic) GetSdkCompatibility(Assembly assembly)
        {
            var hostName = typeof(IMigrationJob).Assembly.GetName();
            var reference = assembly.GetReferencedAssemblies()
                .FirstOrDefault(candidate => string.Equals(candidate.Name, hostName.Name, StringComparison.OrdinalIgnoreCase));
            if (reference == null)
                return (false, false, $"Assembly '{assembly.FullName}' does not reference '{hostName.Name}'.");

            if (reference.Version != null && hostName.Version != null && reference.Version != hostName.Version)
            {
                return (true, false,
                    $"Assembly '{assembly.FullName}' references {hostName.Name} {reference.Version}; the host provides {hostName.Version}.");
            }

            return (true, true, null);
        }

        private static IEnumerable<MethodInfo> FindAttributedMethods(Assembly assembly)
        {
            foreach (var type in SafeGetTypes(assembly))
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                if (method.GetCustomAttributes(typeof(MigrationEntryAttribute), false).Length == 1)
                    yield return method;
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
                if (assembly != null && !assembly.IsDynamic && seen.Add(assembly.FullName))
                    yield return assembly;

            var pluginDirectory = Path.Combine(AppContext.BaseDirectory, "plugins");
            if (!Directory.Exists(pluginDirectory))
                yield break;

            foreach (var path in Directory.EnumerateFiles(pluginDirectory, "*.dll", SearchOption.TopDirectoryOnly))
            {
                Assembly assembly;
                try
                {
                    RegisterProbeDirectory(Path.GetDirectoryName(path));
                    assembly = Assembly.LoadFrom(path);
                }
                catch
                {
                    continue;
                }

                if (assembly != null && !assembly.IsDynamic && seen.Add(assembly.FullName))
                    yield return assembly;
            }
        }

        private static void RegisterProbeDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                return;

            lock (ResolveLock)
            {
                ProbeDirectories.Add(Path.GetFullPath(directory));
                if (assemblyResolveHooked)
                    return;
                AppDomain.CurrentDomain.AssemblyResolve += ResolveMissingAssembly;
                assemblyResolveHooked = true;
            }
        }

        private static Assembly ResolveMissingAssembly(object sender, ResolveEventArgs args)
        {
            var requested = new AssemblyName(args.Name);
            var sdk = typeof(IMigrationJob).Assembly;
            if (string.Equals(requested.Name, sdk.GetName().Name, StringComparison.OrdinalIgnoreCase))
                return sdk;

            if (IsFrameworkOnlyAssembly(requested.Name) && !IsDotNetFrameworkRuntime())
                throw new InvalidOperationException($"The plugin references '{requested.Name}', which requires the .NET Framework CLI host.");

            var directories = new List<string>();
            if (args.RequestingAssembly != null && !string.IsNullOrWhiteSpace(args.RequestingAssembly.Location))
                directories.Add(Path.GetDirectoryName(args.RequestingAssembly.Location));
            lock (ResolveLock)
                directories.AddRange(ProbeDirectories);

            foreach (var directory in directories.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var candidate = Path.Combine(directory, requested.Name + ".dll");
                if (!File.Exists(candidate))
                    continue;
                try
                {
                    return Assembly.LoadFrom(candidate);
                }
                catch
                {
                }
            }

            return null;
        }

        private static bool IsFrameworkOnlyAssembly(string name)
        {
            return string.Equals(name, "System.Web", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "System.Web.Extensions", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDotNetFrameworkRuntime()
        {
            return RuntimeInformation.FrameworkDescription.IndexOf(".NET Framework", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }

        private static string BuildNoEntryPointMessage(string assemblyPath, string entryPoint)
        {
            var target = string.IsNullOrWhiteSpace(entryPoint) ? "a migration entry" : $"migration entry '{entryPoint}'";
            return string.IsNullOrWhiteSpace(assemblyPath)
                ? $"No {target} was found in loaded assemblies or the local plugins directory."
                : $"No {target} was found in '{Path.GetFullPath(assemblyPath)}'.";
        }
    }
}
