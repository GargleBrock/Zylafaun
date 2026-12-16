using System.Runtime.CompilerServices;
using System.Windows;

[assembly: ThemeInfo(
    ResourceDictionaryLocation.None,            //where theme specific resource dictionaries are located
                                                //(used if a resource is not found in the page,
                                                // or application resource dictionaries)
    ResourceDictionaryLocation.SourceAssembly   //where the generic resource dictionary is located
                                                //(used if a resource is not found in the page,
                                                // app, or any theme specific resource dictionaries)
)]

[assembly: InternalsVisibleTo("Zylafaun.Tests")]

// C91: the harmonic-cogency measurement chain (RootTrace and companions) compiles into
// THIS assembly so the corpus battery and the in-app measuring service are one
// implementation; the corpus probe host consumes those internals from here.
[assembly: InternalsVisibleTo("SonoritySequence")]
