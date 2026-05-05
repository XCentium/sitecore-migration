using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;

namespace Nevnet.Sitecore.Migration.Plugins
{
    internal static class MigrationPluginInvoker
    {
        internal static async Task<InstructionGenerator> InvokeAsync(InstructionGenerator generator, string assemblyPath = null, string entryPoint = null)
        {
            if (generator == null)
                throw new ArgumentNullException(nameof(generator));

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
            return await InvokeMethodAsync(method, generator).ConfigureAwait(false);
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

        private static async Task<InstructionGenerator> InvokeMethodAsync(MethodInfo method, InstructionGenerator generator)
        {
            var targetInstance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType);
            var invoked = method.Invoke(targetInstance, new object[] { generator });

            if (method.ReturnType == typeof(void))
                return generator;

            if (method.ReturnType == typeof(Task))
            {
                var task = invoked as Task;
                if (task == null)
                    throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' did not return a Task instance.");

                await task.ConfigureAwait(false);
                return generator;
            }

            if (method.ReturnType == typeof(InstructionGenerator) || method.ReturnType == typeof(IMigrationBuilder))
                return generator;

            if (IsTaskOfSupportedType(method.ReturnType))
            {
                var task = invoked as Task;
                if (task == null)
                    throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' did not return a compatible Task instance.");

                await task.ConfigureAwait(false);
                return generator;
            }

            throw new InvalidOperationException($"The migration entry point '{method.DeclaringType.FullName}.{method.Name}' returned an unsupported type.");
        }

        private static IEnumerable<Assembly> ResolveAssemblies(string assemblyPath)
        {
            if (!string.IsNullOrWhiteSpace(assemblyPath))
            {
                var pluginPath = Path.GetFullPath(assemblyPath);
                if (!File.Exists(pluginPath))
                    throw new FileNotFoundException("The plugin assembly could not be found.", pluginPath);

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
