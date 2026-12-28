using System.Reflection;
using Xunit.Sdk;

namespace ChowkBeram.Template.UnitTests;

internal sealed class ContractValidator(Assembly services, Type? resultDefinition = null)
{
    private const BindingFlags PublicMembers = BindingFlags.DeclaredOnly | BindingFlags.Public |
        BindingFlags.Instance | BindingFlags.Static;

    internal void CheckContract(Type type) => CheckContract(type, [], type.FullName ?? type.Name);

    private void CheckContract(Type type, HashSet<Type> visited, string path)
    {
        if (type.IsByRef)
        {
            CheckContract(type.GetElementType()!, visited, $"{path} -> by-ref element");
            return;
        }

        void Reject(string reason) => throw new XunitException(
            $"Contract violation at {path}: {type.FullName ?? type.ToString()} " +
            $"(assembly: {type.Assembly.FullName}). {reason} Expected an approved scalar or wrapper, " +
            $"or a service interface or sealed DTO from {services.GetName().Name}.");

        if (type.IsPointer || type.IsFunctionPointer || type.IsByRefLike || type.ContainsGenericParameters)
            Reject("Pointers, ref structs and open types are unsupported.");
        if (!visited.Add(type))
            return;
        if (typeof(IQueryable).IsAssignableFrom(type))
            Reject("IQueryable is forbidden.");
        if (type.IsPrimitive || type == typeof(void) || type == typeof(string) || type == typeof(Guid)
            || type == typeof(DateTimeOffset) || type == typeof(decimal) || type == typeof(CancellationToken)
            || type == typeof(Task))
            return;
        if (type.IsArray)
        {
            CheckContract(type.GetElementType()!, visited, $"{path} -> array element");
            return;
        }
        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            if (definition != typeof(Task<>) && definition != resultDefinition && definition != typeof(Nullable<>)
                && definition != typeof(IReadOnlyList<>) && definition != typeof(List<>))
                Reject("Unapproved generic type.");
            foreach (var argument in type.GenericTypeArguments)
                CheckContract(argument, visited, $"{path} -> {definition.Name} argument");
            return;
        }

        if (type.Assembly != services)
            Reject("External type is not permitted.");
        var contract = type.IsInterface && type.Namespace == $"{services.GetName().Name}.Interfaces"
            && type.Name.EndsWith("Service", StringComparison.Ordinal);
        var dto = type.IsSealed && type.BaseType == typeof(object)
            && type.Namespace == $"{services.GetName().Name}.DTOs" && type.Name.EndsWith("Dto", StringComparison.Ordinal);
        if (!contract && !dto)
            Reject("Unapproved service type.");

        foreach (var parent in type.GetInterfaces())
            if (parent != typeof(IEquatable<>).MakeGenericType(type))
                CheckContract(parent, visited, $"{path} -> inherited {parent.FullName}");
        foreach (var field in type.GetFields(PublicMembers))
            CheckContract(field.FieldType, visited, $"{path} -> {type.FullName} field {field.Name}");
        foreach (var property in type.GetProperties(PublicMembers))
            CheckContract(property.PropertyType, visited, $"{path} -> {type.FullName} property {property.Name}");
        foreach (var constructor in type.GetConstructors())
            foreach (var parameter in constructor.GetParameters())
                CheckContract(parameter.ParameterType, visited, $"{path} -> {type.FullName} constructor parameter {parameter.Name}");
        foreach (var method in type.GetMethods(PublicMembers))
        {
            var member = $"{path} -> {type.FullName}.{method.Name}";
            foreach (var argument in method.GetGenericArguments())
                CheckContract(argument, visited, $"{member} generic parameter {argument.Name}");
            CheckContract(method.ReturnType, visited, $"{member} return");
            foreach (var parameter in method.GetParameters())
            {
                // Only the actual object.Equals(object) override may accept object.
                if (dto && parameter.ParameterType == typeof(object) && method.Name == nameof(object.Equals)
                    && method.GetBaseDefinition().DeclaringType == typeof(object))
                    continue;
                CheckContract(parameter.ParameterType, visited, $"{member} parameter {parameter.Name}");
            }
        }
    }
}
