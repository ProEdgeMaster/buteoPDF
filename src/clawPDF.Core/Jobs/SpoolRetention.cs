using System;
using System.Collections.Generic;
using System.IO;
using ButeoPDF.Core.Records;
using NLog;

namespace ButeoPDF.Core.Jobs
{
    /// <summary>
    ///     Removes the print jobs that stayed in the spool folder of the user (the application was closed, crashed or
    ///     failed before it could finish them). They hold the content of the printed documents, so they must not stay
    ///     for ever. The removal is written to the log and to the Windows Event Log.
    /// </summary>
    public static class SpoolRetention
    {
        /// <summary>Days after which an unfinished job is removed when no policy says otherwise.</summary>
        public const int DefaultDays = 7;

        public const int EventId = 1200;

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     Removes the files under <paramref name="folder" /> that were last changed more than
        ///     <paramref name="days" /> days before <paramref name="utcNow" />, then the folders left empty (never the
        ///     folder itself). 0 or less keeps everything. Links are never followed. Returns the number of files removed.
        /// </summary>
        public static int Purge(string folder, int days, DateTime utcNow)
        {
            if (days <= 0 || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 0;

            var removed = PurgeFolder(folder, utcNow.AddDays(-days), true);
            return removed;
        }

        /// <summary>Same as <see cref="Purge" />, and records the result when something was removed.</summary>
        public static int PurgeAndReport(string folder, int days)
        {
            try
            {
                var now = DateTime.UtcNow;
                var removed = Purge(folder, days, now);
                if (removed > 0)
                {
                    Logger.Info("Removed {0} file(s) older than {1} day(s) from the spool folder '{2}'", removed, days, folder);
                    var data = new Dictionary<string, object>
                    {
                        { "@timestamp", now.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") },
                        { "event.action", "spool-cleanup" },
                        { "event.outcome", "success" },
                        { "host.name", Environment.MachineName },
                        { "user.name", Environment.UserName },
                        { "files.removed", removed },
                        { "retention.days", days }
                    };
                    EventLogSink.TryWrite(EventId, true, MiniJson.Write(data, false));
                }

                return removed;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The spool folder could not be cleaned");
                return 0;
            }
        }

        private static int PurgeFolder(string folder, DateTime limitUtc, bool isRoot)
        {
            var removed = 0;

            foreach (var file in Directory.GetFiles(folder))
                try
                {
                    var info = new FileInfo(file);
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (info.LastWriteTimeUtc >= limitUtc) continue;
                    info.IsReadOnly = false;
                    info.Delete();
                    removed++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // in use or not ours: it is tried again next time
                }

            foreach (var sub in Directory.GetDirectories(folder))
                try
                {
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                    removed += PurgeFolder(sub, limitUtc, false);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }

            if (!isRoot)
                try
                {
                    if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }

            return removed;
        }
    }
}
