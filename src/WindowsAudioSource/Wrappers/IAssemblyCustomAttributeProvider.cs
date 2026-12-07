using System;
using System.Collections.Generic;
using System.Reflection;

namespace WindowsAudioSource.Wrappers
{
    /// <summary>
    /// Provides methods to retrieve custom attributes from a given <see cref="Assembly"/>.
    /// </summary>
    /// <remarks>
    /// This is a thin wrapper around the <see cref="Assembly"/> methods of <see cref="CustomAttributeExtensions"/> to support mocking.
    /// </remarks>
    public interface IAssemblyCustomAttributeProvider
    {
        /// <inheritdoc cref="CustomAttributeExtensions.GetCustomAttribute(Assembly, Type)"/>
        Attribute GetCustomAttribute(Assembly element, Type attributeType);

        /// <inheritdoc cref="CustomAttributeExtensions.GetCustomAttribute{T}(Assembly)"/>
        T GetCustomAttribute<T>(Assembly element) where T : Attribute;

        /// <inheritdoc cref="CustomAttributeExtensions.GetCustomAttributes(Assembly)"/>
        IEnumerable<T> GetCustomAttributes<T>(Assembly element) where T : Attribute;

        /// <inheritdoc cref="CustomAttributeExtensions.GetCustomAttributes(Assembly, Type)"/>
        IEnumerable<Attribute> GetCustomAttributes(Assembly element, Type attributeType);

        /// <inheritdoc cref="CustomAttributeExtensions.IsDefined(Assembly, Type)"/>
        bool IsDefined(Assembly element, Type attributeType);
    }
}
