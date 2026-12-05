using System.Globalization;
using System.Text;
using ButeoPDF.Utilities.DataStorage;

namespace ButeoPDF.Core.Settings
{
    /// <summary>
    ///     Settings for the record metadata: the minimum metadata a document needs to be managed as a record
    ///     (ISO 15489, ISO 23081), the sidecar file with that metadata and the audit trail.
    /// </summary>
    public class RecordMetadataSettings
    {
        /// <summary>
        ///     The record fields, in the order they are shown and written.
        /// </summary>
        public static readonly string[] FieldNames =
            {"RecordType", "Reference", "Department", "Classification", "AccessLevel"};

        public RecordMetadataSettings()
        {
            Init();
        }

        /// <summary>
        ///     If true, the record fields are asked and checked, a metadata file is written next to every output file and
        ///     every job is entered in the audit trail.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        ///     Folder of the audit trail. Empty means the folder ButeoPDF\Audit in the local application data of the user.
        /// </summary>
        public string AuditFolder { get; set; }

        /// <summary>
        ///     If true, the metadata file is also delivered with the document (FTP, e-mail), as an output file.
        /// </summary>
        public bool DeliverWithDocument { get; set; }

        /// <summary>
        ///     If true, the audit events are also written to the Windows Event Log (source ButeoPDF), for the SIEM.
        /// </summary>
        public bool WriteEventLog { get; set; }

        /// <summary>If true, the audit events are also sent to a syslog collector (RFC 5424, RFC 5425 over TLS).</summary>
        public bool SyslogEnabled { get; set; }

        /// <summary>Host name or address of the syslog collector.</summary>
        public string SyslogHost { get; set; }

        /// <summary>TCP port of the syslog collector (6514 is the standard port for syslog over TLS).</summary>
        public int SyslogPort { get; set; }

        /// <summary>If true (recommended), the connection uses TLS. Without TLS the events travel in clear text.</summary>
        public bool SyslogUseTls { get; set; }

        /// <summary>Format of the message: "json" (structured, ECS field names) or "cef".</summary>
        public string SyslogFormat { get; set; }

        /// <summary>Framing of the syslog messages: "octet" (octet counting, RFC 5425, the default) or "newline" (one message per line, for collectors that do not read octet counting).</summary>
        public string SyslogFraming { get; set; }

        /// <summary>Optional thumbprint of the certificate of the collector. When set, only that certificate is accepted (for collectors with a self-signed or private certificate); when empty the certificate is validated against the Windows trust store.</summary>
        public string SyslogServerThumbprint { get; set; }

        /// <summary>Optional thumbprint of a client certificate (from the Windows certificate store) for mutual TLS.</summary>
        public string SyslogClientCertificate { get; set; }

        /// <summary>If true, the record information is also written to the XMP metadata of the PDF (Dublin Core properties; PDF/A-1 files are not changed).</summary>
        public bool WriteXmp { get; set; }

        /// <summary>If true, the ButeoPDF properties (reference, department, classification, text recognition) are also written to PDF/A files, declared in an extension schema. Validate the result with a PDF/A validator before using it.</summary>
        public bool XmpCustomSchemaInPdfA { get; set; }

        /// <summary>Default value (may contain tokens) used when the user leaves the field empty.</summary>
        public string RecordTypeDefault { get; set; }

        /// <summary>If true, the job cannot run while the field is empty.</summary>
        public bool RecordTypeRequired { get; set; }

        /// <summary>Default value (may contain tokens) used when the user leaves the field empty.</summary>
        public string ReferenceDefault { get; set; }

        /// <summary>If true, the job cannot run while the field is empty.</summary>
        public bool ReferenceRequired { get; set; }

        /// <summary>Default value (may contain tokens) used when the user leaves the field empty.</summary>
        public string DepartmentDefault { get; set; }

        /// <summary>If true, the job cannot run while the field is empty.</summary>
        public bool DepartmentRequired { get; set; }

        /// <summary>Default value (may contain tokens) used when the user leaves the field empty.</summary>
        public string ClassificationDefault { get; set; }

        /// <summary>If true, the job cannot run while the field is empty.</summary>
        public bool ClassificationRequired { get; set; }

        /// <summary>Default value (may contain tokens) used when the user leaves the field empty.</summary>
        public string AccessLevelDefault { get; set; }

        /// <summary>If true, the job cannot run while the field is empty.</summary>
        public bool AccessLevelRequired { get; set; }

        private void Init()
        {
            Enabled = false;
            AuditFolder = "";
            DeliverWithDocument = false;
            WriteEventLog = true;
            SyslogEnabled = false;
            SyslogHost = "";
            SyslogPort = 6514;
            SyslogUseTls = true;
            SyslogFormat = "json";
            SyslogFraming = "octet";
            SyslogServerThumbprint = "";
            SyslogClientCertificate = "";
            WriteXmp = true;
            XmpCustomSchemaInPdfA = false;
            RecordTypeDefault = "";
            RecordTypeRequired = false;
            ReferenceDefault = "";
            ReferenceRequired = false;
            DepartmentDefault = "";
            DepartmentRequired = false;
            ClassificationDefault = "";
            ClassificationRequired = false;
            AccessLevelDefault = "";
            AccessLevelRequired = false;
        }

        public string GetDefault(string field)
        {
            switch (field)
            {
                case "RecordType": return RecordTypeDefault;
                case "Reference": return ReferenceDefault;
                case "Department": return DepartmentDefault;
                case "Classification": return ClassificationDefault;
                case "AccessLevel": return AccessLevelDefault;
                default: return "";
            }
        }

        public bool IsRequired(string field)
        {
            switch (field)
            {
                case "RecordType": return RecordTypeRequired;
                case "Reference": return ReferenceRequired;
                case "Department": return DepartmentRequired;
                case "Classification": return ClassificationRequired;
                case "AccessLevel": return AccessLevelRequired;
                default: return false;
            }
        }

        public void ReadValues(Data data, string path)
        {
            try
            {
                Enabled = bool.Parse(data.GetValue(@"" + path + @"Enabled"));
            }
            catch
            {
                Enabled = false;
            }

            try
            {
                AuditFolder = Data.UnescapeString(data.GetValue(@"" + path + @"AuditFolder"));
            }
            catch
            {
                AuditFolder = "";
            }

            try
            {
                DeliverWithDocument = bool.Parse(data.GetValue(@"" + path + @"DeliverWithDocument"));
            }
            catch
            {
                DeliverWithDocument = false;
            }

            try
            {
                WriteEventLog = bool.Parse(data.GetValue(@"" + path + @"WriteEventLog"));
            }
            catch
            {
                WriteEventLog = true;
            }

            try
            {
                SyslogEnabled = bool.Parse(data.GetValue(@"" + path + @"SyslogEnabled"));
            }
            catch
            {
                SyslogEnabled = false;
            }

            try
            {
                SyslogHost = Data.UnescapeString(data.GetValue(@"" + path + @"SyslogHost"));
            }
            catch
            {
                SyslogHost = "";
            }

            try
            {
                SyslogPort = int.Parse(data.GetValue(@"" + path + @"SyslogPort"), CultureInfo.InvariantCulture);
            }
            catch
            {
                SyslogPort = 6514;
            }

            try
            {
                SyslogUseTls = bool.Parse(data.GetValue(@"" + path + @"SyslogUseTls"));
            }
            catch
            {
                SyslogUseTls = true;
            }

            try
            {
                SyslogFormat = Data.UnescapeString(data.GetValue(@"" + path + @"SyslogFormat"));
            }
            catch
            {
                SyslogFormat = "json";
            }

            try
            {
                SyslogFraming = Data.UnescapeString(data.GetValue(@"" + path + @"SyslogFraming"));
            }
            catch
            {
                SyslogFraming = "octet";
            }

            try
            {
                SyslogServerThumbprint = Data.UnescapeString(data.GetValue(@"" + path + @"SyslogServerThumbprint"));
            }
            catch
            {
                SyslogServerThumbprint = "";
            }

            try
            {
                SyslogClientCertificate = Data.UnescapeString(data.GetValue(@"" + path + @"SyslogClientCertificate"));
            }
            catch
            {
                SyslogClientCertificate = "";
            }

            try
            {
                WriteXmp = bool.Parse(data.GetValue(@"" + path + @"WriteXmp"));
            }
            catch
            {
                WriteXmp = true;
            }

            try
            {
                XmpCustomSchemaInPdfA = bool.Parse(data.GetValue(@"" + path + @"XmpCustomSchemaInPdfA"));
            }
            catch
            {
                XmpCustomSchemaInPdfA = false;
            }

            try
            {
                RecordTypeDefault = Data.UnescapeString(data.GetValue(@"" + path + @"RecordTypeDefault"));
            }
            catch
            {
                RecordTypeDefault = "";
            }

            try
            {
                RecordTypeRequired = bool.Parse(data.GetValue(@"" + path + @"RecordTypeRequired"));
            }
            catch
            {
                RecordTypeRequired = false;
            }

            try
            {
                ReferenceDefault = Data.UnescapeString(data.GetValue(@"" + path + @"ReferenceDefault"));
            }
            catch
            {
                ReferenceDefault = "";
            }

            try
            {
                ReferenceRequired = bool.Parse(data.GetValue(@"" + path + @"ReferenceRequired"));
            }
            catch
            {
                ReferenceRequired = false;
            }

            try
            {
                DepartmentDefault = Data.UnescapeString(data.GetValue(@"" + path + @"DepartmentDefault"));
            }
            catch
            {
                DepartmentDefault = "";
            }

            try
            {
                DepartmentRequired = bool.Parse(data.GetValue(@"" + path + @"DepartmentRequired"));
            }
            catch
            {
                DepartmentRequired = false;
            }

            try
            {
                ClassificationDefault = Data.UnescapeString(data.GetValue(@"" + path + @"ClassificationDefault"));
            }
            catch
            {
                ClassificationDefault = "";
            }

            try
            {
                ClassificationRequired = bool.Parse(data.GetValue(@"" + path + @"ClassificationRequired"));
            }
            catch
            {
                ClassificationRequired = false;
            }

            try
            {
                AccessLevelDefault = Data.UnescapeString(data.GetValue(@"" + path + @"AccessLevelDefault"));
            }
            catch
            {
                AccessLevelDefault = "";
            }

            try
            {
                AccessLevelRequired = bool.Parse(data.GetValue(@"" + path + @"AccessLevelRequired"));
            }
            catch
            {
                AccessLevelRequired = false;
            }
        }

        public void StoreValues(Data data, string path)
        {
            data.SetValue(@"" + path + @"Enabled", Enabled.ToString());
            data.SetValue(@"" + path + @"AuditFolder", Data.EscapeString(AuditFolder ?? ""));
            data.SetValue(@"" + path + @"DeliverWithDocument", DeliverWithDocument.ToString());
            data.SetValue(@"" + path + @"WriteEventLog", WriteEventLog.ToString());
            data.SetValue(@"" + path + @"SyslogEnabled", SyslogEnabled.ToString());
            data.SetValue(@"" + path + @"SyslogHost", Data.EscapeString(SyslogHost ?? ""));
            data.SetValue(@"" + path + @"SyslogPort", SyslogPort.ToString(CultureInfo.InvariantCulture));
            data.SetValue(@"" + path + @"SyslogUseTls", SyslogUseTls.ToString());
            data.SetValue(@"" + path + @"SyslogFormat", Data.EscapeString(SyslogFormat ?? ""));
            data.SetValue(@"" + path + @"SyslogFraming", Data.EscapeString(SyslogFraming ?? "octet"));
            data.SetValue(@"" + path + @"SyslogServerThumbprint", Data.EscapeString(SyslogServerThumbprint ?? ""));
            data.SetValue(@"" + path + @"SyslogClientCertificate", Data.EscapeString(SyslogClientCertificate ?? ""));
            data.SetValue(@"" + path + @"WriteXmp", WriteXmp.ToString());
            data.SetValue(@"" + path + @"XmpCustomSchemaInPdfA", XmpCustomSchemaInPdfA.ToString());
            data.SetValue(@"" + path + @"RecordTypeDefault", Data.EscapeString(RecordTypeDefault ?? ""));
            data.SetValue(@"" + path + @"RecordTypeRequired", RecordTypeRequired.ToString());
            data.SetValue(@"" + path + @"ReferenceDefault", Data.EscapeString(ReferenceDefault ?? ""));
            data.SetValue(@"" + path + @"ReferenceRequired", ReferenceRequired.ToString());
            data.SetValue(@"" + path + @"DepartmentDefault", Data.EscapeString(DepartmentDefault ?? ""));
            data.SetValue(@"" + path + @"DepartmentRequired", DepartmentRequired.ToString());
            data.SetValue(@"" + path + @"ClassificationDefault", Data.EscapeString(ClassificationDefault ?? ""));
            data.SetValue(@"" + path + @"ClassificationRequired", ClassificationRequired.ToString());
            data.SetValue(@"" + path + @"AccessLevelDefault", Data.EscapeString(AccessLevelDefault ?? ""));
            data.SetValue(@"" + path + @"AccessLevelRequired", AccessLevelRequired.ToString());
        }

        public RecordMetadataSettings Copy()
        {
            var copy = new RecordMetadataSettings();

            copy.Enabled = Enabled;
            copy.AuditFolder = AuditFolder;
            copy.DeliverWithDocument = DeliverWithDocument;
            copy.WriteEventLog = WriteEventLog;
            copy.SyslogEnabled = SyslogEnabled;
            copy.SyslogHost = SyslogHost;
            copy.SyslogPort = SyslogPort;
            copy.SyslogUseTls = SyslogUseTls;
            copy.SyslogFormat = SyslogFormat;
            copy.SyslogFraming = SyslogFraming;
            copy.SyslogServerThumbprint = SyslogServerThumbprint;
            copy.SyslogClientCertificate = SyslogClientCertificate;
            copy.WriteXmp = WriteXmp;
            copy.XmpCustomSchemaInPdfA = XmpCustomSchemaInPdfA;
            copy.RecordTypeDefault = RecordTypeDefault;
            copy.RecordTypeRequired = RecordTypeRequired;
            copy.ReferenceDefault = ReferenceDefault;
            copy.ReferenceRequired = ReferenceRequired;
            copy.DepartmentDefault = DepartmentDefault;
            copy.DepartmentRequired = DepartmentRequired;
            copy.ClassificationDefault = ClassificationDefault;
            copy.ClassificationRequired = ClassificationRequired;
            copy.AccessLevelDefault = AccessLevelDefault;
            copy.AccessLevelRequired = AccessLevelRequired;

            return copy;
        }

        public override bool Equals(object o)
        {
            if (!(o is RecordMetadataSettings)) return false;
            var v = (RecordMetadataSettings) o;

            if (Enabled != v.Enabled) return false;
            if (!(AuditFolder ?? "").Equals(v.AuditFolder ?? "")) return false;
            if (DeliverWithDocument != v.DeliverWithDocument) return false;
            if (WriteEventLog != v.WriteEventLog) return false;
            if (SyslogEnabled != v.SyslogEnabled) return false;
            if (!(SyslogHost ?? "").Equals(v.SyslogHost ?? "")) return false;
            if (SyslogPort != v.SyslogPort) return false;
            if (SyslogUseTls != v.SyslogUseTls) return false;
            if (!(SyslogFormat ?? "").Equals(v.SyslogFormat ?? "")) return false;
            if (!(SyslogFraming ?? "").Equals(v.SyslogFraming ?? "")) return false;
            if (!(SyslogServerThumbprint ?? "").Equals(v.SyslogServerThumbprint ?? "")) return false;
            if (!(SyslogClientCertificate ?? "").Equals(v.SyslogClientCertificate ?? "")) return false;
            if (WriteXmp != v.WriteXmp) return false;
            if (XmpCustomSchemaInPdfA != v.XmpCustomSchemaInPdfA) return false;
            if (!(RecordTypeDefault ?? "").Equals(v.RecordTypeDefault ?? "")) return false;
            if (RecordTypeRequired != v.RecordTypeRequired) return false;
            if (!(ReferenceDefault ?? "").Equals(v.ReferenceDefault ?? "")) return false;
            if (ReferenceRequired != v.ReferenceRequired) return false;
            if (!(DepartmentDefault ?? "").Equals(v.DepartmentDefault ?? "")) return false;
            if (DepartmentRequired != v.DepartmentRequired) return false;
            if (!(ClassificationDefault ?? "").Equals(v.ClassificationDefault ?? "")) return false;
            if (ClassificationRequired != v.ClassificationRequired) return false;
            if (!(AccessLevelDefault ?? "").Equals(v.AccessLevelDefault ?? "")) return false;
            if (AccessLevelRequired != v.AccessLevelRequired) return false;

            return true;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();

            sb.AppendLine("Enabled=" + Enabled);
            sb.AppendLine("AuditFolder=" + AuditFolder);
            sb.AppendLine("DeliverWithDocument=" + DeliverWithDocument);
            sb.AppendLine("WriteEventLog=" + WriteEventLog);
            sb.AppendLine("SyslogEnabled=" + SyslogEnabled);
            sb.AppendLine("SyslogHost=" + SyslogHost);
            sb.AppendLine("SyslogPort=" + SyslogPort);
            sb.AppendLine("SyslogUseTls=" + SyslogUseTls);
            sb.AppendLine("SyslogFormat=" + SyslogFormat);
            sb.AppendLine("SyslogFraming=" + SyslogFraming);
            sb.AppendLine("SyslogServerThumbprint=" + SyslogServerThumbprint);
            sb.AppendLine("SyslogClientCertificate=" + SyslogClientCertificate);
            sb.AppendLine("WriteXmp=" + WriteXmp);
            sb.AppendLine("XmpCustomSchemaInPdfA=" + XmpCustomSchemaInPdfA);
            sb.AppendLine("RecordTypeDefault=" + RecordTypeDefault);
            sb.AppendLine("RecordTypeRequired=" + RecordTypeRequired);
            sb.AppendLine("ReferenceDefault=" + ReferenceDefault);
            sb.AppendLine("ReferenceRequired=" + ReferenceRequired);
            sb.AppendLine("DepartmentDefault=" + DepartmentDefault);
            sb.AppendLine("DepartmentRequired=" + DepartmentRequired);
            sb.AppendLine("ClassificationDefault=" + ClassificationDefault);
            sb.AppendLine("ClassificationRequired=" + ClassificationRequired);
            sb.AppendLine("AccessLevelDefault=" + AccessLevelDefault);
            sb.AppendLine("AccessLevelRequired=" + AccessLevelRequired);

            return sb.ToString();
        }

        public override int GetHashCode()
        {
            // ReSharper disable once BaseObjectGetHashCodeCallInGetHashCode
            return base.GetHashCode();
        }
    }
}
