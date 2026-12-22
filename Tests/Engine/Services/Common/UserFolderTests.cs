using System.IO;
using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class UserFolderTests
{
    [Fact]
    public void NamesAFolderOfTheProgramInTheUsersData()
    {
        string folder = UserFolder.Get("Courtyard", "Logs");

        folder.Should().EndWith(Path.Combine("Straylight", "Courtyard", "Logs"));
        Path.IsPathRooted(folder).Should().BeTrue();
    }
}
