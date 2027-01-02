using System.Reflection;

// The one place the version is written: Seek and its setup are both built with this file.
[assembly: AssemblyVersion(Seek.Release.Number + ".0")]
[assembly: AssemblyFileVersion(Seek.Release.Number + ".0")]
[assembly: AssemblyInformationalVersion(Seek.Release.Name)]

namespace Seek
{
    static class Release { public const string Number = "1.1.0", Name = "1.10"; }
}
