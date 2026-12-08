using System.Collections;
using System.Reflection;
using System.Runtime.Loader;

internal static class Program
{
    private const string NativeHint = "touches a Unity native API — move it to PlayMode or mark [Category(\"RequiresUnity\")]";

    private static readonly List<string> SearchDirectories = new();
    private static int _passed;
    private static int _failed;
    private static int _skipped;
    private static int _discovered;

    private sealed class TestCase
    {
        public MethodInfo Method { get; init; }
        public object[] Arguments { get; init; }
        public object ExpectedResult { get; init; }
        public bool HasExpectedResult { get; init; }
        public string Name { get; init; }
    }

    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Usage: TestRunner <test-assembly.dll> [additional-test-assembly.dll ...]");
            return 2;
        }

        var testPaths = args.Select(Path.GetFullPath).ToArray();
        foreach (var path in testPaths)
        {
            if (!File.Exists(path))
            {
                Console.Error.WriteLine($"Test assembly not found: {path}");
                return 2;
            }
            AddSearchDirectory(Path.GetDirectoryName(path));
        }

        var cache = Environment.GetEnvironmentVariable("SANTARUSH_UNITY_CACHE");
        if (string.IsNullOrWhiteSpace(cache))
            cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "santarush-unity", "6000.3.30f1");
        var managed = Path.Combine(cache, "Managed");
        AddSearchDirectory(managed);
        AddSearchDirectory(Path.Combine(managed, "UnityEngine"));

        var nunitPath = Path.Combine(cache, "BuiltInPackages", "com.unity.ext.nunit", "net40", "unity-custom", "nunit.framework.dll");
        if (!File.Exists(nunitPath))
        {
            Console.Error.WriteLine($"Unity custom NUnit assembly not found: {nunitPath}");
            return 2;
        }
        AddSearchDirectory(Path.GetDirectoryName(nunitPath));
        AssemblyLoadContext.Default.Resolving += ResolveAssembly;
        AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(nunitPath));

        try
        {
            foreach (var path in testPaths)
            {
                var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
                RunAssembly(assembly);
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Runner error: {Unwrap(exception).GetType().Name}: {Unwrap(exception).Message}");
            return 2;
        }

        Console.WriteLine($"Summary: {_passed} passed, {_failed} failed, {_skipped} skipped");
        if (_discovered == 0)
        {
            Console.WriteLine("No tests discovered.");
            return 1;
        }
        return _failed == 0 ? 0 : 1;
    }

    private static void AddSearchDirectory(string directory)
    {
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory) && !SearchDirectories.Contains(directory, StringComparer.Ordinal))
            SearchDirectories.Add(directory);
    }

    private static Assembly ResolveAssembly(AssemblyLoadContext context, AssemblyName name)
    {
        var fileName = name.Name + ".dll";
        foreach (var directory in SearchDirectories)
        {
            var candidate = Path.Combine(directory, fileName);
            if (File.Exists(candidate))
                return context.LoadFromAssemblyPath(Path.GetFullPath(candidate));
        }
        return null;
    }

    private static void RunAssembly(Assembly assembly)
    {
        foreach (var fixtureType in assembly.GetTypes()
                     .Where(type => HasAttribute(type, "NUnit.Framework.TestFixtureAttribute") ||
                                    type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                                        .Any(method => HasAttribute(method, "NUnit.Framework.TestAttribute") || HasAttribute(method, "NUnit.Framework.TestCaseAttribute")))
                     .OrderBy(type => type.FullName, StringComparer.Ordinal))
            RunFixture(fixtureType);
    }

    private static void RunFixture(Type fixtureType)
    {
        var methods = fixtureType.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(method => HasAttribute(method, "NUnit.Framework.TestAttribute") || HasAttribute(method, "NUnit.Framework.TestCaseAttribute"))
            .OrderBy(method => method.Name, StringComparer.Ordinal)
            .ToArray();
        var cases = methods.SelectMany(CreateCases).ToArray();
        if (cases.Length == 0)
            return;

        var fixtureAttributes = fixtureType.GetCustomAttributesData();
        var fixtureIgnore = FindAttribute(fixtureAttributes, "NUnit.Framework.IgnoreAttribute");
        var fixtureExplicit = FindAttribute(fixtureAttributes, "NUnit.Framework.ExplicitAttribute");
        var fixtureRequiresUnity = HasRequiresUnityCategory(fixtureAttributes);
        object instance = null;
        Exception oneTimeSetupFailure = null;

        try
        {
            if (fixtureIgnore == null && fixtureExplicit == null && !fixtureRequiresUnity)
            {
                instance = Activator.CreateInstance(fixtureType, nonPublic: true);
                foreach (var setup in LifecycleMethods(fixtureType, "NUnit.Framework.OneTimeSetUpAttribute", baseFirst: true))
                {
                    oneTimeSetupFailure = Invoke(setup, instance);
                    if (oneTimeSetupFailure != null)
                        break;
                }
            }
        }
        catch (Exception exception)
        {
            oneTimeSetupFailure = Unwrap(exception);
        }

        foreach (var testCase in cases)
        {
            _discovered++;
            var skipReason = fixtureIgnore != null ? AttributeReason(fixtureIgnore, "Ignored on fixture")
                : fixtureExplicit != null ? AttributeReason(fixtureExplicit, "Fixture is explicit")
                : fixtureRequiresUnity ? "Category RequiresUnity"
                : FindSkipReason(testCase.Method);
            if (skipReason != null)
            {
                ReportSkipped(testCase.Name, skipReason);
                continue;
            }
            if (oneTimeSetupFailure != null)
            {
                ReportThrown(testCase.Name, oneTimeSetupFailure);
                continue;
            }

            Exception failure = null;
            var completed = false;
            foreach (var setup in LifecycleMethods(fixtureType, "NUnit.Framework.SetUpAttribute", baseFirst: true))
            {
                failure = Invoke(setup, instance);
                if (failure != null)
                    break;
            }

            if (failure == null)
            {
                try
                {
                    var result = testCase.Method.Invoke(testCase.Method.IsStatic ? null : instance, testCase.Arguments);
                    if (testCase.HasExpectedResult && !Equals(testCase.ExpectedResult, result))
                        failure = new InvalidOperationException($"Expected result {Format(testCase.ExpectedResult)}, got {Format(result)}");
                    else
                        completed = true;
                }
                catch (Exception exception)
                {
                    failure = Unwrap(exception);
                }
            }

            foreach (var teardown in LifecycleMethods(fixtureType, "NUnit.Framework.TearDownAttribute", baseFirst: false))
            {
                var teardownFailure = Invoke(teardown, instance);
                if (teardownFailure != null)
                {
                    failure = teardownFailure;
                    completed = false;
                }
            }

            if (failure != null)
            {
                ReportThrown(testCase.Name, failure);
            }
            else if (completed)
            {
                ReportPassed(testCase.Name);
            }
        }

        if (instance != null)
        {
            foreach (var teardown in LifecycleMethods(fixtureType, "NUnit.Framework.OneTimeTearDownAttribute", baseFirst: false))
            {
                var failure = Invoke(teardown, instance);
                if (failure != null)
                    ReportException(fixtureType.FullName + ".OneTimeTearDown", failure);
            }
        }
    }

    private static IEnumerable<TestCase> CreateCases(MethodInfo method)
    {
        if (typeof(IEnumerator).IsAssignableFrom(method.ReturnType))
            return new[] { new TestCase { Method = method, Name = method.DeclaringType.FullName + "." + method.Name } };

        var attributes = method.GetCustomAttributesData();
        var caseAttributes = attributes.Where(attribute => attribute.AttributeType.FullName == "NUnit.Framework.TestCaseAttribute").ToArray();
        if (caseAttributes.Length == 0)
            return new[] { new TestCase { Method = method, Arguments = Array.Empty<object>(), Name = method.DeclaringType.FullName + "." + method.Name } };

        return caseAttributes.Select((attribute, index) =>
        {
            var arguments = attribute.ConstructorArguments
                .SelectMany(argument => argument.ArgumentType.IsArray && argument.Value is IEnumerable<CustomAttributeTypedArgument> items
                    ? items
                    : new[] { argument })
                .Select(ConvertArgument)
                .ToArray();
            var expected = attribute.NamedArguments.FirstOrDefault(named => named.MemberName == "ExpectedResult");
            var hasExpected = attribute.NamedArguments.Any(named => named.MemberName == "ExpectedResult");
            return new TestCase
            {
                Method = method,
                Arguments = arguments,
                ExpectedResult = hasExpected ? ConvertArgument(expected.TypedValue) : null,
                HasExpectedResult = hasExpected,
                Name = $"{method.DeclaringType.FullName}.{method.Name}({string.Join(", ", arguments.Select(Format))})"
            };
        });
    }

    private static object ConvertArgument(CustomAttributeTypedArgument argument)
    {
        if (argument.Value == null)
            return null;
        if (argument.Value is CustomAttributeTypedArgument nested)
            return ConvertArgument(nested);
        if (argument.Value is IEnumerable<CustomAttributeTypedArgument> values)
            return values.Select(ConvertArgument).ToArray();
        if (argument.ArgumentType.IsEnum)
            return Enum.ToObject(argument.ArgumentType, argument.Value);
        return argument.Value;
    }

    private static IEnumerable<MethodInfo> LifecycleMethods(Type type, string attributeName, bool baseFirst)
    {
        var hierarchy = new List<Type>();
        for (var current = type; current != null && current != typeof(object); current = current.BaseType)
            hierarchy.Add(current);
        if (baseFirst)
            hierarchy.Reverse();

        foreach (var level in hierarchy)
        {
            foreach (var method in level.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                         .Where(candidate => HasAttribute(candidate, attributeName))
                         .OrderBy(candidate => candidate.MetadataToken))
                yield return method;
        }
    }

    private static Exception Invoke(MethodInfo method, object instance)
    {
        try
        {
            method.Invoke(method.IsStatic ? null : instance, Array.Empty<object>());
            return null;
        }
        catch (Exception exception)
        {
            return Unwrap(exception);
        }
    }

    private static string FindSkipReason(MethodInfo method)
    {
        var attributes = method.GetCustomAttributesData();
        if (typeof(IEnumerator).IsAssignableFrom(method.ReturnType))
            return "IEnumerator/UnityTest is not supported offline";
        var ignore = FindAttribute(attributes, "NUnit.Framework.IgnoreAttribute");
        if (ignore != null)
            return AttributeReason(ignore, "Ignored");
        if (FindAttribute(attributes, "NUnit.Framework.ExplicitAttribute") is { } explicitAttribute)
            return AttributeReason(explicitAttribute, "Explicit test");
        if (HasRequiresUnityCategory(attributes))
            return "Category RequiresUnity";
        return null;
    }

    private static bool HasRequiresUnityCategory(IEnumerable<CustomAttributeData> attributes)
    {
        return attributes.Where(attribute => attribute.AttributeType.FullName == "NUnit.Framework.CategoryAttribute")
            .Any(attribute =>
                attribute.ConstructorArguments.Any(argument => Equals(ConvertArgument(argument), "RequiresUnity")) ||
                attribute.NamedArguments.Any(named => named.MemberName == "Name" && Equals(ConvertArgument(named.TypedValue), "RequiresUnity")));
    }

    private static CustomAttributeData FindAttribute(IEnumerable<CustomAttributeData> attributes, string fullName)
    {
        return attributes.FirstOrDefault(attribute => attribute.AttributeType.FullName == fullName);
    }

    private static bool HasAttribute(MemberInfo member, string fullName)
    {
        return member.GetCustomAttributesData().Any(attribute => attribute.AttributeType.FullName == fullName);
    }

    private static string AttributeReason(CustomAttributeData attribute, string fallback)
    {
        var namedReason = attribute.NamedArguments.FirstOrDefault(named => named.MemberName is "Reason" or "IgnoreReason");
        if (namedReason.MemberName != null)
        {
            var value = ConvertArgument(namedReason.TypedValue)?.ToString();
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        var constructorReason = attribute.ConstructorArguments.Select(ConvertArgument).OfType<string>().FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return constructorReason ?? fallback;
    }

    private static void ReportPassed(string name)
    {
        _passed++;
        Console.WriteLine($"PASS {name}");
    }

    private static void ReportSkipped(string name, string reason)
    {
        _skipped++;
        Console.WriteLine($"SKIP {name}: {reason}");
    }

    private static void ReportException(string name, Exception exception)
    {
        _failed++;
        exception = Unwrap(exception);
        Console.WriteLine($"FAIL {name}: {exception.GetType().Name}: {exception.Message}");
        if (LooksLikeUnityNativeFailure(exception))
            Console.WriteLine($"     Hint: {NativeHint}");
    }

    private static void ReportThrown(string name, Exception exception)
    {
        exception = Unwrap(exception);
        var exceptionType = exception.GetType().FullName;
        if (exceptionType == "NUnit.Framework.SuccessException")
            ReportPassed(name);
        else if (exceptionType == "NUnit.Framework.IgnoreException" || exceptionType == "NUnit.Framework.InconclusiveException")
            ReportSkipped(name, exception.Message);
        else
            ReportException(name, exception);
    }

    private static bool LooksLikeUnityNativeFailure(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is System.Security.SecurityException ||
                current is MissingMethodException ||
                current.GetType().Name is "ExecutionEngineException" or "EntryPointNotFoundException" or "DllNotFoundException" or "TypeLoadException" or "PlatformNotSupportedException" or "NotImplementedException")
                return true;
            var message = current.Message;
            if (message.Contains("ECall", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("internal call", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("native method", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static Exception Unwrap(Exception exception)
    {
        while (exception is TargetInvocationException { InnerException: not null } invocation)
            exception = invocation.InnerException;
        return exception;
    }

    private static string Format(object value)
    {
        if (value == null)
            return "null";
        if (value is string text)
            return "\"" + text + "\"";
        return value.ToString();
    }
}
