using System.Reflection;

namespace Shuttle.Hopper;

internal static class TypeExtensions
{
    extension(Assembly assembly)
    {
        /// <summary>
        ///     Returns the concrete, non-generic types that implement the given generic interface definition.
        /// </summary>
        internal IEnumerable<Type> FindTypesImplementing(Type genericInterfaceDefinition)
        {
            Type[] types;

            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.OfType<Type>().ToArray();
            }

            return types.Where(type => type is { IsAbstract: false, IsGenericType: false } && type.GetClosedInterfaces(genericInterfaceDefinition).Any());
        }
    }

    extension(Type type)
    {
        /// <summary>
        ///     Returns the closed interfaces of the given generic interface definition that the type implements.
        /// </summary>
        internal IEnumerable<Type> GetClosedInterfaces(Type genericInterfaceDefinition)
        {
            return type.GetInterfaces().Where(item => item.IsGenericTypeOf(genericInterfaceDefinition));
        }

        internal bool IsGenericTypeOf(Type genericTypeDefinition)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition() == genericTypeDefinition;
        }
    }
}
