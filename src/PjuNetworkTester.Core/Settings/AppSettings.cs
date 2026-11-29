namespace PjuNetworkTester.Core.Settings;

public enum AppLanguage
{
    German,
    English
}

public enum AppTheme
{
    Dark,
    Light
}

public sealed record AppSettings(AppLanguage Language, bool ShowOfflineAddresses, AppTheme Theme = AppTheme.Dark)
{
    public static AppSettings Default { get; } = new(AppLanguage.German, ShowOfflineAddresses: false);
}
