using System.Globalization;
using System.Text;
using ButeoPDF.Utilities.DataStorage;

namespace ButeoPDF.Core.Settings
{
    /// <summary>
    ///     Opens a new e-mail in Outlook (classic) with the converted documents attached. The user only has to
    ///     add the recipient and send.
    /// </summary>
    public class EmailOutlook
    {
        public EmailOutlook()
        {
            Init();
        }

        /// <summary>
        ///     Warn before opening the mail if the attachments are larger than this many megabytes (0 = never)
        /// </summary>
        public int AttachmentWarningMb { get; set; }

        /// <summary>
        ///     Body text of the E-mail (the signature of Outlook is added below it)
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        ///     Enables the Outlook action
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        ///     Recipients that are filled in already, can be empty. i.e. info@someone.com; &lt;UserEmail&gt;
        /// </summary>
        public string Recipients { get; set; }

        /// <summary>
        ///     Mail address of the Outlook account (or shared mailbox) the mail is sent from. Empty = the default
        ///     account of Outlook. i.e. info@company.com
        /// </summary>
        public string SendFrom { get; set; }

        /// <summary>
        ///     Folder where a copy of the documents is kept before Outlook opens. Empty = no copy.
        ///     Environment variables such as %USERPROFILE% are expanded.
        /// </summary>
        public string SaveCopyFolder { get; set; }

        /// <summary>
        ///     Subject line of the E-mail
        /// </summary>
        public string Subject { get; set; }

        private void Init()
        {
            AttachmentWarningMb = 20;
            Content = "";
            Enabled = false;
            Recipients = "";
            SaveCopyFolder = "";
            SendFrom = "";
            Subject = "";
        }

        public void ReadValues(Data data, string path)
        {
            try
            {
                AttachmentWarningMb = int.Parse(data.GetValue(@"" + path + @"AttachmentWarningMb"),
                    CultureInfo.InvariantCulture);
                if (AttachmentWarningMb < 0) AttachmentWarningMb = 0;
            }
            catch
            {
                AttachmentWarningMb = 20;
            }

            try
            {
                Content = Data.UnescapeString(data.GetValue(@"" + path + @"Content"));
            }
            catch
            {
                Content = "";
            }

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
                Recipients = Data.UnescapeString(data.GetValue(@"" + path + @"Recipients"));
            }
            catch
            {
                Recipients = "";
            }

            try
            {
                SaveCopyFolder = Data.UnescapeString(data.GetValue(@"" + path + @"SaveCopyFolder"));
            }
            catch
            {
                SaveCopyFolder = "";
            }

            try
            {
                SendFrom = Data.UnescapeString(data.GetValue(@"" + path + @"SendFrom"));
            }
            catch
            {
                SendFrom = "";
            }

            try
            {
                Subject = Data.UnescapeString(data.GetValue(@"" + path + @"Subject"));
            }
            catch
            {
                Subject = "";
            }
        }

        public void StoreValues(Data data, string path)
        {
            data.SetValue(@"" + path + @"AttachmentWarningMb",
                AttachmentWarningMb.ToString(CultureInfo.InvariantCulture));
            data.SetValue(@"" + path + @"Content", Data.EscapeString(Content));
            data.SetValue(@"" + path + @"Enabled", Enabled.ToString());
            data.SetValue(@"" + path + @"Recipients", Data.EscapeString(Recipients));
            data.SetValue(@"" + path + @"SaveCopyFolder", Data.EscapeString(SaveCopyFolder));
            data.SetValue(@"" + path + @"SendFrom", Data.EscapeString(SendFrom));
            data.SetValue(@"" + path + @"Subject", Data.EscapeString(Subject));
        }

        public EmailOutlook Copy()
        {
            return new EmailOutlook
            {
                AttachmentWarningMb = AttachmentWarningMb,
                Content = Content,
                Enabled = Enabled,
                Recipients = Recipients,
                SaveCopyFolder = SaveCopyFolder,
                SendFrom = SendFrom,
                Subject = Subject
            };
        }

        public override bool Equals(object o)
        {
            var v = o as EmailOutlook;
            if (v == null) return false;

            return AttachmentWarningMb.Equals(v.AttachmentWarningMb) && Content.Equals(v.Content) &&
                   Enabled.Equals(v.Enabled) && Recipients.Equals(v.Recipients) &&
                   SaveCopyFolder.Equals(v.SaveCopyFolder) && SendFrom.Equals(v.SendFrom) && Subject.Equals(v.Subject);
        }

        public override string ToString()
        {
            var sb = new StringBuilder();

            sb.AppendLine("AttachmentWarningMb=" + AttachmentWarningMb);
            sb.AppendLine("Content=" + Content);
            sb.AppendLine("Enabled=" + Enabled);
            sb.AppendLine("Recipients=" + Recipients);
            sb.AppendLine("SaveCopyFolder=" + SaveCopyFolder);
            sb.AppendLine("SendFrom=" + SendFrom);
            sb.AppendLine("Subject=" + Subject);

            return sb.ToString();
        }

        public override int GetHashCode()
        {
            // ReSharper disable once BaseObjectGetHashCodeCallInGetHashCode
            return base.GetHashCode();
        }
    }
}
