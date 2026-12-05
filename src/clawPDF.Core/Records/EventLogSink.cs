using System;
using System.Diagnostics;
using NLog;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Writes the audit events to the Windows Event Log (log Application, source ButeoPDF), where SIEM agents
    ///     (Windows Event Forwarding, Wazuh, Splunk, Microsoft Sentinel, Elastic Agent) collect them.
    ///     Creating the source needs administrator rights, so the installer should create it; without it the events still
    ///     reach the SIEM through the audit files.
    /// </summary>
    public static class EventLogSink
    {
        public const string Source = "ButeoPDF";
        public const string LogName = "Application";

        // Event ids: 1000 conversion succeeded, 1001 conversion failed, 1100 delivery succeeded, 1101 delivery failed
        public const int ConversionSucceeded = 1000;
        public const int ConversionFailed = 1001;
        public const int DeliverySucceeded = 1100;
        public const int DeliveryFailed = 1101;

        private const int MaxMessageLength = 30000;

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private static bool _unavailableReported;

        public static void TryWrite(int eventId, bool success, string json)
        {
            try
            {
                if (!EventLog.SourceExists(Source))
                    EventLog.CreateEventSource(Source, LogName);

                var message = json.Length > MaxMessageLength ? json.Substring(0, MaxMessageLength) : json;
                EventLog.WriteEntry(Source, message, success ? EventLogEntryType.Information : EventLogEntryType.Warning,
                    eventId);
            }
            catch (Exception ex)
            {
                if (_unavailableReported) return;
                _unavailableReported = true;
                Logger.Warn("The Windows Event Log source '{0}' is not available ({1}). The events are only written to " +
                            "the audit files. The installer (or an administrator) must create the source.", Source,
                    ex.Message);
            }
        }
    }
}
