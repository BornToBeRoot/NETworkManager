using System;
using System.IO;
using System.Linq;

namespace NETworkManager.Utilities;

/// <summary>
/// Helper class to interact with the applications on the system.
/// </summary>
public static class ApplicationHelper
{
    /// <summary>
    /// Find an application in the system PATH.
    /// This is similar to the `where` command in Windows.
    /// </summary>
    /// <param name="fileName">The name of the application to find (like `notepad` or `notepad.exe`).</param>
    /// <returns>The full path to the application if found, otherwise `null`.</returns>
    public static string Find(string fileName)
    {
        return Find(fileName, Environment.GetEnvironmentVariable("PATH"));
    }

    /// <summary>
    /// Find an application in the folders of a PATH variable. Relative folders (also empty entries) are ignored: they
    /// depend on the current folder, from which no application should be started.
    /// </summary>
    /// <param name="fileName">The name of the application to find (like `notepad` or `notepad.exe`).</param>
    /// <param name="path">Folders separated by `;`, which can be in quotes.</param>
    /// <returns>The full path to the application if found, otherwise `null`.</returns>
    public static string Find(string fileName, string path)
    {
        if (path == null)
            return null;

        if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            fileName += ".exe";

        return path.Split(';')
            .Select(x => x.Trim().Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(x => Path.Combine(x, fileName))
            .FirstOrDefault(File.Exists);
    }
}
