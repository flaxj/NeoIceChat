namespace NeoIceChat.Infrastructure;

public sealed class AppPaths
{
    public AppPaths(string executableDirectory, bool portable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executableDirectory);
        ExecutableDirectory = Path.GetFullPath(executableDirectory);
        IsPortable = portable;
        DataDirectory = portable
            ? Path.Combine(ExecutableDirectory, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NeoIceChat");
        SettingsFile = Path.Combine(DataDirectory, "settings.json");
        CredentialsFile = Path.Combine(DataDirectory, "credentials.json");
        LogsDirectory = Path.Combine(DataDirectory, "Logs");
        PluginsDirectory = Path.Combine(DataDirectory, "Plugins");
        ThemesDirectory = Path.Combine(DataDirectory, "Themes");
    }

    public string ExecutableDirectory { get; }

    public bool IsPortable { get; }

    public string DataDirectory { get; }

    public string SettingsFile { get; }

    public string CredentialsFile { get; }

    public string LogsDirectory { get; }

    public string PluginsDirectory { get; }

    public string ThemesDirectory { get; }

    public static AppPaths FromCommandLine(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var executableDirectory = AppContext.BaseDirectory;
        var portable = arguments.Any(static argument => argument.Equals("--portable", StringComparison.OrdinalIgnoreCase)) ||
            File.Exists(Path.Combine(executableDirectory, "portable.flag"));
        return new AppPaths(executableDirectory, portable);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(PluginsDirectory);
        Directory.CreateDirectory(ThemesDirectory);
    }
}

