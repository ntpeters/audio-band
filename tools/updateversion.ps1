param(
    [Parameter(Mandatory = $false)]
    [string] $AudioBandVersion = $env:AUDIO_BAND_VERSION
)

$VersionToken = '$version$'
$AudioBandAssemblyInfoFile = $PSScriptRoot + '/../src/AudioBand/Properties/AssemblyInfo.cs'
$WindowsAudioSourceAssemblyInfoFile = $PSScriptRoot + '/../src/WindowsAudioSource/Properties/AssemblyInfo.cs'

if ([string]::IsNullOrWhiteSpace($AudioBandVersion))
{
    throw "No version provided and environment variable AUDIO_BAND_VERSION is undefined"
}

# Update the version for AudioBand
(Get-Content -Encoding UTF8 "$AudioBandAssemblyInfoFile").replace("$VersionToken", "$AudioBandVersion") | Set-Content -Encoding Unicode "$AudioBandAssemblyInfoFile"

# Update the version for WindowsAudioSource
(Get-Content -Encoding UTF8 "$WindowsAudioSourceAssemblyInfoFile").replace("$VersionToken", "$AudioBandVersion") | Set-Content -Encoding Unicode "$WindowsAudioSourceAssemblyInfoFile"
