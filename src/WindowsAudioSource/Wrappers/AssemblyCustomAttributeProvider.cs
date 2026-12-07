using System;
using System.Collections.Generic;
using System.Reflection;

namespace WindowsAudioSource.Wrappers
{
    /// <inheritdoc cref="IAssemblyCustomAttributeProvider"/>
    public class AssemblyCustomAttributeProvider : IAssemblyCustomAttributeProvider
    {
        public T GetCustomAttribute<T>(Assembly element) where T : Attribute => element.GetCustomAttribute<T>();

        public Attribute GetCustomAttribute(Assembly element, Type attributeType) => element.GetCustomAttribute(attributeType);

        public IEnumerable<T> GetCustomAttributes<T>(Assembly element) where T : Attribute => element.GetCustomAttributes<T>();

        public IEnumerable<Attribute> GetCustomAttributes(Assembly element, Type attributeType) => element.GetCustomAttributes(attributeType);

        public bool IsDefined(Assembly element, Type attributeType) => element.IsDefined(attributeType);
    }
}
