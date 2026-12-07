using System;
using System.Reflection;
using WindowsAudioSource.Extensions;
using Xunit;

namespace WindowsAudioSource.Test
{
    public class AssemblyInformationalVersionAttributeExtensionsTests
    {
#if DEBUG
        private const string ExpectedBuildConfiguration = "Debug";
#else
        private const string ExpectedBuildConfiguration = "Release";
#endif
        private const string ExpectedDevelopmentBuildType = "Development";
        private const string ExpectedUnknownBuildType = "Unknown";
        private const string ExpectedInformationalVersion = "1.2.3.4";
        private const string DefaultVersionTag = "$version$";

        [Fact]
        public void GetInformationalOrDevelopmentVersion_WithInformationalVersionDefined_ReturnsInformationalVersion()
        {
            var testInformationalVersionAttribute = new AssemblyInformationalVersionAttribute(ExpectedInformationalVersion);
            var actualInformationalVersion = testInformationalVersionAttribute.GetInformationalOrDevelopmentVersion();

            Assert.Equal(ExpectedInformationalVersion, actualInformationalVersion);
        }

        [Fact]
        public void GetInformationalOrDevelopmentVersion_WithDefaultVersionTag_ReturnsDevelopmentVersion()
        {
            var testInformationalVersionAttribute = new AssemblyInformationalVersionAttribute(DefaultVersionTag);
            var actualInformationalVersion = testInformationalVersionAttribute.GetInformationalOrDevelopmentVersion();

            var actualInformationalVersionComponents = actualInformationalVersion.Split('_');
            Assert.Equal(3, actualInformationalVersionComponents.Length);

            var actualBuildType = actualInformationalVersionComponents[0];
            var actualBuildConfig = actualInformationalVersionComponents[1];
            var actualBuildDateTime = actualInformationalVersionComponents[2];
            Assert.Equal(ExpectedDevelopmentBuildType, actualBuildType);
            Assert.Equal(ExpectedBuildConfiguration, actualBuildConfig);
            Assert.True(DateTime.TryParse(actualBuildDateTime, out _));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void GetInformationalOrDevelopmentVersion_WithInvalidInformationalVersion_ReturnsUnknownVersion(string invalidInformationalVersion)
        {
            var testInformationalVersionAttribute = new AssemblyInformationalVersionAttribute(invalidInformationalVersion);
            var actualInformationalVersion = testInformationalVersionAttribute.GetInformationalOrDevelopmentVersion();

            var actualInformationalVersionComponents = actualInformationalVersion.Split('_');
            Assert.Equal(3, actualInformationalVersionComponents.Length);

            var actualBuildType = actualInformationalVersionComponents[0];
            var actualBuildConfig = actualInformationalVersionComponents[1];
            var actualBuildDateTime = actualInformationalVersionComponents[2];
            Assert.Equal(ExpectedUnknownBuildType, actualBuildType);
            Assert.Equal(ExpectedBuildConfiguration, actualBuildConfig);
            Assert.True(DateTime.TryParse(actualBuildDateTime, out _));
        }

        [Fact]
        public void GetInformationalOrDevelopmentVersion_WithNoInformationalVersion_ReturnsUnknownVersion()
        {
            AssemblyInformationalVersionAttribute testInformationalVersionAttribute = null;
            var actualInformationalVersion = testInformationalVersionAttribute.GetInformationalOrDevelopmentVersion();

            var actualInformationalVersionComponents = actualInformationalVersion.Split('_');
            Assert.Equal(3, actualInformationalVersionComponents.Length);

            var actualBuildType = actualInformationalVersionComponents[0];
            var actualBuildConfig = actualInformationalVersionComponents[1];
            var actualBuildDateTime = actualInformationalVersionComponents[2];
            Assert.Equal(ExpectedUnknownBuildType, actualBuildType);
            Assert.Equal(ExpectedBuildConfiguration, actualBuildConfig);
            Assert.True(DateTime.TryParse(actualBuildDateTime, out _));
        }
    }
}
