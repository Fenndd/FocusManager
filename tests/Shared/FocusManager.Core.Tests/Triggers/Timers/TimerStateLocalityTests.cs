using System.Reflection;
using FocusManager.Core.Models;
using FocusManager.Core.Triggers.Timers;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Timers;

/// <summary>Timer state stays device-local and Core stays BCL-only (T088 acceptance criterion 4).</summary>
public sealed class TimerStateLocalityTests
{
    private static readonly Assembly Core = typeof(SessionTimerEngine).Assembly;

    [Fact]
    public void SynchronizedProfileTypes_DoNotReferenceTimerOrClockTypes()
    {
        var synchronized = Core.GetTypes()
            .Where(t => t.Namespace is "FocusManager.Core.Models" or "FocusManager.Core.Profiles")
            .Where(t => t == typeof(StoredProfile) || t.Namespace == "FocusManager.Core.Profiles");

        foreach (var type in synchronized)
        {
            var referenced = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SelectMany(ReferencedTypes);

            Assert.DoesNotContain(referenced, t => t.Namespace is "FocusManager.Core.Time" or "FocusManager.Core.Triggers.Timers");
        }
    }

    [Fact]
    public void CoreAssembly_ReferencesOnlyTheBaseClassLibrary()
    {
        Assert.All(Core.GetReferencedAssemblies(), name => Assert.True(
            name.Name!.StartsWith("System", StringComparison.Ordinal) || name.Name == "netstandard",
            $"{name.Name} is not part of the BCL"));
    }

    private static IEnumerable<Type> ReferencedTypes(MemberInfo member) => member switch
    {
        PropertyInfo property => [property.PropertyType],
        FieldInfo field => [field.FieldType],
        MethodInfo method => method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType),
        ConstructorInfo constructor => constructor.GetParameters().Select(p => p.ParameterType),
        _ => []
    };
}
