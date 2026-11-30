namespace NasConnector.Core.Services;

public enum LogLevel
{
    Info,
    Warning,
    Error
}

/// <summary>
/// Service de journalisation sécurisée avec rotation de fichiers et assainissement strict.
/// </summary>
public interface ILoggerService
{
    void Log(LogLevel level, string message, Exception? exception = null);
    void Info(string message);
    void Warning(string message);
    void Error(string message, Exception? exception = null);
    string GetLogFilePath();
}

