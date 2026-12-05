using System;
using System.Linq;
using ButeoPDF.Core.Jobs;
using ButeoPDF.Core.Records;
using NLog;

namespace ButeoPDF.Core.Actions
{
    /// <summary>
    ///     Writes the metadata file of the record and enters the conversion in the audit trail. It runs before the
    ///     actions that deliver the documents, so that the metadata file can be delivered with them. The delivery
    ///     itself is audited by the job after every action (see <see cref="AuditEvents.Delivery" />).
    /// </summary>
    public class RecordMetadataAction : IAction
    {
        private const int ActionId = 20;
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public ActionResult ProcessJob(IJob job)
        {
            var settings = job.Profile.RecordMetadata;
            if (!settings.Enabled)
                return new ActionResult();

            var files = job.OutputFiles.ToList();
            if (files.Count == 0)
                return new ActionResult();

            var now = DateTime.UtcNow;
            if (string.IsNullOrEmpty(job.JobInfo.Metadata.RecordId))
                job.JobInfo.Metadata.RecordId = Guid.NewGuid().ToString("D");

            string sidecar;
            try
            {
                sidecar = RecordSidecar.Write(job, job.JobInfo.Metadata.RecordId, now);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "The metadata file could not be written");
                return new ActionResult(ActionId, 100);
            }

            if (settings.DeliverWithDocument && !job.OutputFiles.Contains(sidecar))
                job.OutputFiles.Add(sidecar);

            try
            {
                AuditEvents.Conversion(job, files, true, null, now);
                job.JobInfo.Metadata.ConversionAudited = true;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "The audit trail could not be written");
                return new ActionResult(ActionId, 101);
            }

            return new ActionResult();
        }

        /// <summary>
        ///     Enters a failed conversion in the audit trail. Never throws.
        /// </summary>
        public static void AuditFailure(IJob job, string error)
        {
            try
            {
                if (!job.Profile.RecordMetadata.Enabled) return;
                AuditEvents.Conversion(job, null, false, error ?? "", DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "The failure could not be written to the audit trail");
            }
        }

        /// <summary>
        ///     Enters the result of a delivery action in the audit trail. Never throws.
        /// </summary>
        public static void AuditDelivery(IJob job, IAction action, ActionResult result)
        {
            try
            {
                if (!job.Profile.RecordMetadata.Enabled) return;
                AuditEvents.Delivery(job, action, result, DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "The delivery could not be written to the audit trail");
            }
        }
    }
}
