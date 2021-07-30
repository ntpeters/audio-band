using System.Reflection;

namespace AudioBand.Extensions
{
    /// <summary>
    /// Extensions for <see cref="AssemblyInformationalVersionAttribute"/>.
    /// </summary>
    public static class AssemblyInformationalVersionAttributeExtensions
    {
        private const string VersionToken = "$version$";

        /// <summary>
        /// Gets version information or composes a descriptive development version if the version is not present.
        /// </summary>
        /// <remarks>
        /// When the value returned by the <see cref="AssemblyInformationalVersionAttribute.InformationalVersion"/>
        /// property is still the version token we assume this is a development build since an official build is
        /// expected to replace the version token with a real version value. In this case, a descriptive development
        /// version is instead composed and returned of the form:
        /// <c>Development_[BuildConfiguration]_[BuildDateTime]</c>.
        /// </remarks>
        /// <param name="assemblyInformationalVersionAttribute">Assembly attribute to get the version from.</param>
        /// <returns>
        /// A string containing the version information if a version is present; otherwise, a string describing
        /// a development build.
        /// </returns>
        public static string GetInformationalOrDevelopmentVersion(this AssemblyInformationalVersionAttribute assemblyInformationalVersionAttribute)
        {
            var assemblyInformationalVersion = assemblyInformationalVersionAttribute.InformationalVersion;

            // If the version token hasn't been replaced (as it is in official builds) then assume
            // this is a development build and return a developmental version string containing
            // the build configuration and the date and time of the build.
            if (assemblyInformationalVersion == VersionToken)
            {
                var buildConfiguration = "Release";
#if DEBUG
                buildConfiguration = "Debug";
#endif

                // The BuildInfo class is generated at compile time by a pre-build target (BuildDateTime) defined in the project file
                return $"Development_{buildConfiguration}_{BuildInfo.BuildDateTime:yyyy-MM-ddTHH:mm:ssZ}";
            }

            return assemblyInformationalVersion;
        }
    }
}
