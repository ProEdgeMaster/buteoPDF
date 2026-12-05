using System;
using System.Collections.Generic;
using System.Linq;
using ButeoPDF.Core.Jobs;
using ButeoPDF.Core.Settings;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Access to the record fields of the job metadata, their defaults and the check of the required ones.
    /// </summary>
    public static class RecordFields
    {
        public static string Get(Metadata metadata, string field)
        {
            switch (field)
            {
                case "RecordType": return metadata.RecordType;
                case "Reference": return metadata.Reference;
                case "Department": return metadata.Department;
                case "Classification": return metadata.Classification;
                case "AccessLevel": return metadata.AccessLevel;
                default: return "";
            }
        }

        public static void Set(Metadata metadata, string field, string value)
        {
            switch (field)
            {
                case "RecordType": metadata.RecordType = value; break;
                case "Reference": metadata.Reference = value; break;
                case "Department": metadata.Department = value; break;
                case "Classification": metadata.Classification = value; break;
                case "AccessLevel": metadata.AccessLevel = value; break;
            }
        }

        /// <summary>
        ///     Replaces the tokens of every record field and fills the empty ones with the default of the profile.
        /// </summary>
        public static void Apply(Metadata metadata, RecordMetadataSettings settings, Func<string, string> replaceTokens)
        {
            foreach (var field in RecordMetadataSettings.FieldNames)
            {
                var value = (Get(metadata, field) ?? "").Trim();
                if (value.Length == 0)
                    value = settings.GetDefault(field) ?? "";
                Set(metadata, field, (replaceTokens(value) ?? "").Trim());
            }
        }

        /// <summary>
        ///     The required fields that are still empty after the defaults were applied (see <see cref="Apply" />).
        /// </summary>
        public static IList<string> MissingAfterApply(RecordMetadataSettings settings, Metadata metadata)
        {
            if (settings == null || !settings.Enabled)
                return new List<string>();

            return RecordMetadataSettings.FieldNames
                .Where(f => settings.IsRequired(f) && string.IsNullOrWhiteSpace(Get(metadata, f)))
                .ToList();
        }

        /// <summary>
        ///     The required fields that are empty. A field with a default counts as filled, because the default is applied
        ///     when the job runs.
        /// </summary>
        public static IList<string> MissingRequired(RecordMetadataSettings settings, Metadata metadata)
        {
            if (settings == null || !settings.Enabled)
                return new List<string>();

            return RecordMetadataSettings.FieldNames
                .Where(f => settings.IsRequired(f)
                            && string.IsNullOrWhiteSpace(Get(metadata, f))
                            && string.IsNullOrWhiteSpace(settings.GetDefault(f)))
                .ToList();
        }
    }
}
