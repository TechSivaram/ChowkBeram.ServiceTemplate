using System.Reflection;
using System.Xml.Linq;
using System.Runtime.CompilerServices;
using ChowkBeram.Common.Core.Primitives;
using ChowkBeram.Template.Persistence.Contexts;
using Xunit;

namespace ChowkBeram.Template.UnitTests;

public sealed class ArchitectureTests
{
    private static readonly Assembly Api = typeof(API.Program).Assembly;
    private static readonly Assembly Services = typeof(Service.DependencyInjection).Assembly;
    private static readonly Assembly Storage = typeof(ServiceDbContext).Assembly;

    [Theory]
    [InlineData("API", "Service")]
    [InlineData("Service", "Persistence")]
    [InlineData("Persistence", null)]
    public void ProjectReferencesAreExplicit(string project, string? dependency)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "graph", $"ChowkBeram.Template.{project}.csproj");
        var references = XDocument.Load(path).Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include")).ToArray();
        if (dependency is null)
            Assert.Empty(references);
        else
            Assert.Equal($"../ChowkBeram.Template.{dependency}/ChowkBeram.Template.{dependency}.csproj",
                Assert.Single(references));
    }

    [Fact]
    public void ProductionDependenciesAreOneWay()
    {
        foreach (var assembly in new[] { Api, Services, Storage })
        {
            var allowed = assembly == Api ? Services : assembly == Services ? Storage : null;
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name!.StartsWith("ChowkBeram.Template.", StringComparison.Ordinal))
                    Assert.Equal(allowed?.GetName().Name, reference.Name);
                if (assembly == Api)
                    Assert.False(reference.Name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                        || reference.Name.StartsWith("Npgsql", StringComparison.Ordinal)
                        || reference.Name == "ChowkBeram.Common.Data", reference.Name);
            }
            foreach (var friend in assembly.GetCustomAttributes<InternalsVisibleToAttribute>())
                Assert.False(string.Equals(new AssemblyName(friend.AssemblyName).Name,
                    Api.GetName().Name, StringComparison.OrdinalIgnoreCase));
            foreach (var type in assembly.GetTypes())
                Assert.DoesNotMatch("(?i)Repository|UnitOfWork|^IDbContext", type.Name);
        }
    }

    [Fact]
    public void OnlyServiceInterfacesSealedDtosAndRegistrationArePublic()
    {
        foreach (var implementation in Services.GetTypes().Where(t => t.IsClass && !t.IsAbstract &&
            t.GetInterfaces().Any(i => i.Assembly == Services)))
            Assert.True(implementation.IsNotPublic, implementation.FullName);
        var visited = new HashSet<Type>();
        foreach (var type in Services.GetExportedTypes())
        {
            if (type == typeof(Service.DependencyInjection))
            {
                var registration = Assert.Single(type.GetMethods(BindingFlags.Public | BindingFlags.Static));
                Assert.Equal("AddServiceLayer", registration.Name);
                Assert.Equal(typeof(Microsoft.Extensions.DependencyInjection.IServiceCollection), registration.ReturnType);
                Assert.Equal(new[] { registration.ReturnType, typeof(Microsoft.Extensions.Configuration.IConfiguration) },
                    registration.GetParameters().Select(p => p.ParameterType));
                continue;
            }
            CheckContract(type, visited);
        }
    }

    private static void CheckContract(Type type, HashSet<Type> visited)
    {
        if (!visited.Add(type))
            return;
        Assert.False(typeof(IQueryable).IsAssignableFrom(type), type.FullName);
        if (type.IsPrimitive || type == typeof(void) || type == typeof(string) || type == typeof(Guid)
            || type == typeof(DateTimeOffset) || type == typeof(decimal) || type == typeof(CancellationToken)
            || type == typeof(Task))
            return;
        if (type.IsArray)
        {
            CheckContract(type.GetElementType()!, visited);
            return;
        }
        if (type.IsGenericType)
        {
            Assert.Contains(type.GetGenericTypeDefinition(), new[]
            {
                typeof(Task<>), typeof(Result<>), typeof(Nullable<>), typeof(IReadOnlyList<>), typeof(List<>)
            });
            foreach (var argument in type.GenericTypeArguments)
                CheckContract(argument, visited);
            return;
        }

        Assert.Equal(Services, type.Assembly);
        var contract = type.IsInterface && type.Namespace == "ChowkBeram.Template.Service.Interfaces"
            && type.Name.EndsWith("Service", StringComparison.Ordinal);
        var dto = type.IsSealed && type.BaseType == typeof(object)
            && type.Namespace == "ChowkBeram.Template.Service.DTOs" && type.Name.EndsWith("Dto", StringComparison.Ordinal);
        Assert.True(contract || dto, type.FullName);
        foreach (var parent in type.GetInterfaces())
            if (parent != typeof(IEquatable<>).MakeGenericType(type))
                CheckContract(parent, visited);
        foreach (var field in type.GetFields())
            CheckContract(field.FieldType, visited);
        foreach (var constructor in type.GetConstructors())
            foreach (var parameter in constructor.GetParameters())
                CheckContract(parameter.ParameterType, visited);
        foreach (var method in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public |
            BindingFlags.Instance | BindingFlags.Static))
        {
            CheckContract(method.ReturnType, visited);
            foreach (var parameter in method.GetParameters())
                if (parameter.ParameterType != typeof(object) || method.Name != "Equals" || !dto || method.ReturnType != typeof(bool))
                    CheckContract(parameter.ParameterType, visited);
        }
    }
}
