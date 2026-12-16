using System;
using System.IO;

namespace Zylafaun.Services.Infrastructure
{
    public static class RepositoryRootLocator
    {
        public static string FindRepositoryRoot(string startDirectory)
        {
            if (string.IsNullOrWhiteSpace(startDirectory))
                startDirectory = AppContext.BaseDirectory;

            var dir = new DirectoryInfo(Path.GetFullPath(startDirectory));
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                    return dir.FullName;

                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }
    }
}
