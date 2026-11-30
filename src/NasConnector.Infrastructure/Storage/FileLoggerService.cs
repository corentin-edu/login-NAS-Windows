using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Storage;

public class FileLoggerService : ILoggerService
{
    private readonly string _logFilePath;
    private readonly object _lock = new();
    private const long MaxLogSize = 500 * 1024; // 500 Ko max avant rotation

    public FileLoggerService(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            _logFilePath = customPath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(appData, "NASConnector");
            EnsureDirectorySecure(dir);
            _logFilePath = Path.Combine(dir, "nasconnector.log");
        }
    }

    private static void EnsureDirectorySecure(string dirPath)
    {
        try
        {
            if (!Directory.Exists(dirPath))
            {
                Directory.CreateDirectory(dirPath);
                // Appliquer des permissions NTFS strictes limitées à l'utilisateur courant et SYSTEM
                var di = new DirectoryInfo(dirPath);
                var ds = di.GetAccessControl();
                ds.SetAccessRuleProtection(true, false);

                var currentUser = WindowsIdentity.GetCurrent().User;
                if (currentUser != null)
                {
                    ds.AddAccessRule(new FileSystemAccessRule(
                        currentUser, 
                        FileSystemRights.FullControl, 
                        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, 
                        PropagationFlags.None, 
                        AccessControlType.Allow));
                }

                var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                ds.AddAccessRule(new FileSystemAccessRule(
                    systemSid, 
                    FileSystemRights.FullControl, 
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, 
                    PropagationFlags.None, 
                    AccessControlType.Allow));

                di.SetAccessControl(ds);
            }
        }
        catch
        {
            // Fallback gracieux si les ACLs ne peuvent pas être altérées sur certains systèmes
        }
    }

    public void Log(LogLevel level, string message, Exception? exception = null)
    {
        lock (_lock)
        {
            try
            {
                CheckLogRotation();

                string sanitized = LogSanitizer.Sanitize(message);
                string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level.ToString().ToUpperInvariant()}] {sanitized}";
                
                if (exception != null)
                {
                    string sanitizedEx = LogSanitizer.Sanitize(exception.ToString());
                    line += $"{Environment.NewLine}{sanitizedEx}";
                }

                File.AppendAllText(_logFilePath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Un logger ne doit jamais faire planter l'application
            }
        }
    }

    public void Info(string message) => Log(LogLevel.Info, message);
    public void Warning(string message) => Log(LogLevel.Warning, message);
    public void Error(string message, Exception? exception = null) => Log(LogLevel.Error, message, exception);

    public string GetLogFilePath() => _logFilePath;

    private void CheckLogRotation()
    {
        try
        {
            if (File.Exists(_logFilePath))
            {
                var fi = new FileInfo(_logFilePath);
                if (fi.Length > MaxLogSize)
                {
                    string backupFile = _logFilePath + ".bak";
                    if (File.Exists(backupFile))
                    {
                        File.Delete(backupFile);
                    }
                    File.Move(_logFilePath, backupFile);
                }
            }
        }
        catch
        {
        }
    }
}

