using System.Runtime.CompilerServices;

// InternalsVisibleTo lives in source (not the csproj ItemGroup) so both build
// paths see it: dotnet/MSBuild compiles this file, and the raw csc.exe scripts
// glob *.cs. The csproj must NOT also declare an InternalsVisibleTo item, or
// the attribute would be emitted twice (CS0579).
[assembly: InternalsVisibleTo("Win7Note.SelfTests")]