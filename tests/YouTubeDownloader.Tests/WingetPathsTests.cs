using Xunit;

namespace YouTubeDownloader.Tests;

public class WingetPathsTests
{
    private static readonly string Tmp = Path.GetTempPath();
    private static readonly string PackageDir = Path.Combine(Tmp, "WinGet", "Packages",
        AppPaths.WingetPackageId + "_Microsoft.Winget.Source_8wekyb3d8bbwe");
    private static readonly string LinksDir = Path.Combine(Tmp, "WinGet", "Links");
    private static readonly string PlainDir = Path.Combine(Tmp, "Pobrane ąę");

    [Fact]
    public void AppInTheRecordedFolderIsAWingetInstall()
    {
        Assert.True(AppPaths.IsWingetInstall([PackageDir], [PackageDir]));
        Assert.True(AppPaths.IsWingetInstall(
            [PackageDir + Path.DirectorySeparatorChar], [PackageDir]));
        Assert.True(AppPaths.IsWingetInstall([PackageDir], [PackageDir + Path.DirectorySeparatorChar]));
    }

    // Started through the command alias: BaseDirectory/ProcessPath may name the
    // Links folder, the resolved symlink the package folder.
    [Fact]
    public void ResolvedSymlinkTargetCounts()
    {
        Assert.True(AppPaths.IsWingetInstall([PackageDir], [LinksDir, LinksDir, PackageDir]));
        Assert.False(AppPaths.IsWingetInstall([PackageDir], [LinksDir]));
    }

    // The same exe copied elsewhere (or the plain release download) is not managed
    // by winget, even with a winget install of this app on the machine.
    [Fact]
    public void AppElsewhereIsNotAWingetInstall()
    {
        Assert.False(AppPaths.IsWingetInstall([PackageDir], [PlainDir]));
        Assert.False(AppPaths.IsWingetInstall([], [PackageDir]));
        Assert.False(AppPaths.IsWingetInstall(["", PackageDir[..^1]], [PackageDir]));
        Assert.False(AppPaths.IsWingetInstall([PackageDir], ["", Path.Combine(PackageDir, "sub")]));
    }

    [Fact]
    public void WindowsPathsCompareCaseInsensitively()
    {
        if (!OperatingSystem.IsWindows())
            return;

        Assert.True(AppPaths.IsWingetInstall([PackageDir.ToUpperInvariant()], [PackageDir]));
    }

    [Fact]
    public void WingetDownloadsGoToTheDownloadsFolder()
    {
        string home = Path.Combine(Tmp, "home");
        string movedDownloads = Path.Combine(Tmp, "D", "Moje pobrane");

        Assert.Equal(Path.Combine(movedDownloads, "YouTube Downloader"),
            AppPaths.ResolveDownloadsDirectory(false, false, false, PackageDir, null, null, home,
                isWinget: true, knownDownloads: movedDownloads));
        Assert.Equal(Path.Combine(home, "Downloads", "YouTube Downloader"),
            AppPaths.ResolveDownloadsDirectory(false, false, false, PackageDir, null, null, home,
                isWinget: true, knownDownloads: null));
    }

    // The real registry lookup: a child process of this assembly runs from this
    // folder, and an Uninstall entry like winget's (key <id>_<source>,
    // InstallLocation) naming this folder turns it into a winget install.
    [Fact]
    public async Task WingetUninstallEntryForTheAppFolderIsDetected()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string appDirectory = AppContext.BaseDirectory;
        var (isWinget, downloads) = await RunWingetPathsProbe();
        Assert.False(isWinget);
        Assert.Equal(Path.Combine(appDirectory, "downloads"), downloads);

        string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\"
            + AppPaths.WingetPackageId + "_ytd-tests-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(keyPath))
            {
                key.SetValue("WinGetPackageIdentifier", AppPaths.WingetPackageId);
                key.SetValue("WinGetInstallerType", "portable");
                key.SetValue("InstallLocation", Path.TrimEndingDirectorySeparator(appDirectory));
            }

            (isWinget, downloads) = await RunWingetPathsProbe();
            Assert.True(isWinget);
            string? knownDownloads = AppPaths.GetWindowsDownloadsFolder();
            Assert.False(string.IsNullOrEmpty(knownDownloads));
            Assert.Equal(Path.Combine(knownDownloads, "YouTube Downloader"), downloads);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
        }
    }

    private static async Task<(bool IsWinget, string Downloads)> RunWingetPathsProbe()
    {
        var lines = new List<string>();
        var (code, error) = await ProcessRunner.RunAsync(ChildProcess.Command("--winget-paths"), lines.Add,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(code == 0, error);
        string[] values = System.Text.Json.JsonSerializer.Deserialize<string[]>(Assert.Single(lines))!;
        return (bool.Parse(values[0]), values[1]);
    }

    [Fact]
    public void PlainWindowsDownloadsStayNextToTheApp()
    {
        string home = Path.Combine(Tmp, "home");
        Assert.Equal(Path.Combine(PlainDir, "downloads"),
            AppPaths.ResolveDownloadsDirectory(false, false, false, PlainDir, null, null, home,
                isWinget: false, knownDownloads: Path.Combine(home, "Downloads")));
    }
}
