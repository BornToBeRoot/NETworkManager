using System;
using System.IO;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class ApplicationHelperTests
{
    [Fact]
    public void FindsAnApplicationInFullyQualifiedFoldersOnly()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var file = Path.Combine(folder, "nwm-test.exe");

        try
        {
            File.WriteAllText(file, string.Empty);

            Assert.Equal(file, ApplicationHelper.Find("nwm-test.exe", folder));
            Assert.Equal(file, ApplicationHelper.Find("nwm-test", $";.; \"{folder}\" ;"));
            Assert.Null(ApplicationHelper.Find("nwm-other.exe", folder));
            Assert.Null(ApplicationHelper.Find("nwm-test.exe", (string)null));
            Assert.Null(ApplicationHelper.Find("nwm-test.exe", Path.GetRelativePath(Environment.CurrentDirectory, folder)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
