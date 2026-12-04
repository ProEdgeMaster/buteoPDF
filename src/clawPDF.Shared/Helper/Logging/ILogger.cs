using NLog;

namespace ButeoPDF.Shared.Helper.Logging
{
    internal interface ILogger
    {
        void ChangeLogLevel(LogLevel logLevel);

        string GetLogPath();
    }
}