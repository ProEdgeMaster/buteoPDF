using System;
using System.DirectoryServices.AccountManagement;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using NLog;

namespace clawSoft.clawPDF.Core.Helper
{
    /// <summary>The name and mail address of the signed-in user, as far as the directory knows them.</summary>
    public class DirectoryUserInfo
    {
        /// <summary>The "mail" attribute of the user in Active Directory (falls back to the user principal name).</summary>
        public string Email { get; set; } = "";

        /// <summary>The user principal name, for example anna@contoso.com.</summary>
        public string Upn { get; set; } = "";

        public string DisplayName { get; set; } = "";
    }

    /// <summary>
    ///     Finds the mail address of the signed-in user in Active Directory, so the sender and recipient of an e-mail
    ///     can be given as &lt;UserEmail&gt; instead of being typed in every profile. Offline or outside a domain the
    ///     lookup returns what Windows knows locally and never blocks for long.
    /// </summary>
    public static class DirectoryUser
    {
        public const string EmailToken = "<UserEmail>";
        public const string UpnToken = "<UserUPN>";
        public const string DisplayNameToken = "<UserDisplayName>";

        private const int NameDisplay = 3;
        private const int NameUserPrincipal = 8;
        private static readonly TimeSpan DirectoryTimeout = TimeSpan.FromSeconds(5);
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private static readonly object Lock = new object();
        private static DirectoryUserInfo _cached;

        /// <summary>Where the information comes from (replaced in tests).</summary>
        public static Func<DirectoryUserInfo> Provider { get; set; } = QueryWindows;

        /// <summary>The signed-in user. The lookup is done once per process.</summary>
        public static DirectoryUserInfo Current
        {
            get
            {
                lock (Lock)
                {
                    if (_cached != null) return _cached;

                    try
                    {
                        _cached = Provider() ?? new DirectoryUserInfo();
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn(ex, "The mail address of the signed-in user could not be looked up");
                        _cached = new DirectoryUserInfo();
                    }

                    return _cached;
                }
            }
        }

        /// <summary>Forgets the cached lookup (used by the tests).</summary>
        public static void Reset()
        {
            lock (Lock)
            {
                _cached = null;
            }
        }

        /// <summary>True if the text contains one of the user tokens.</summary>
        public static bool ContainsToken(string text)
        {
            return !string.IsNullOrEmpty(text) &&
                   (text.IndexOf(EmailToken, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf(UpnToken, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf(DisplayNameToken, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        ///     Replaces &lt;UserEmail&gt;, &lt;UserUPN&gt; and &lt;UserDisplayName&gt;. The directory is only asked if the
        ///     text contains one of them.
        /// </summary>
        public static string ReplaceTokens(string text)
        {
            if (!ContainsToken(text)) return text;

            var user = Current;
            var email = string.IsNullOrEmpty(user.Email) ? user.Upn : user.Email;
            text = Replace(text, EmailToken, email);
            text = Replace(text, UpnToken, user.Upn);
            return Replace(text, DisplayNameToken, user.DisplayName);
        }

        private static string Replace(string text, string token, string value)
        {
            var result = new StringBuilder();
            var position = 0;
            while (true)
            {
                var index = text.IndexOf(token, position, StringComparison.OrdinalIgnoreCase);
                if (index < 0) break;
                result.Append(text, position, index - position).Append(value ?? "");
                position = index + token.Length;
            }

            return result.Append(text, position, text.Length - position).ToString();
        }

        private static DirectoryUserInfo QueryWindows()
        {
            var info = new DirectoryUserInfo
            {
                Upn = GetUserNameEx(NameUserPrincipal),
                DisplayName = GetUserNameEx(NameDisplay)
            };

            var identity = WindowsIdentity.GetCurrent();
            var domainUser = identity.Name.Contains("\\") &&
                             !identity.Name.StartsWith(Environment.MachineName + "\\", StringComparison.OrdinalIgnoreCase);
            if (domainUser && identity.User != null)
            {
                var sid = identity.User.Value;
                var lookup = Task.Run(() => QueryDirectory(sid));
                if (lookup.Wait(DirectoryTimeout))
                {
                    var found = lookup.Result;
                    if (found != null)
                    {
                        if (!string.IsNullOrEmpty(found.Email)) info.Email = found.Email;
                        if (string.IsNullOrEmpty(info.Upn)) info.Upn = found.Upn;
                        if (string.IsNullOrEmpty(info.DisplayName)) info.DisplayName = found.DisplayName;
                    }
                }
                else
                {
                    Logger.Warn("The domain did not answer within {0} s, the user principal name is used as mail address",
                        DirectoryTimeout.TotalSeconds);
                }
            }

            if (string.IsNullOrEmpty(info.Email) && info.Upn.Contains("@")) info.Email = info.Upn;
            return info;
        }

        private static DirectoryUserInfo QueryDirectory(string sid)
        {
            try
            {
                using (var context = new PrincipalContext(ContextType.Domain))
                using (var user = UserPrincipal.FindByIdentity(context, IdentityType.Sid, sid))
                {
                    if (user == null) return null;
                    return new DirectoryUserInfo
                    {
                        Email = user.EmailAddress ?? "",
                        Upn = user.UserPrincipalName ?? "",
                        DisplayName = user.DisplayName ?? ""
                    };
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Active Directory could not be queried for the mail address of the user");
                return null;
            }
        }

        private static string GetUserNameEx(int format)
        {
            var size = 256;
            var name = new StringBuilder(size);
            return GetUserNameExW(format, name, ref size) ? name.ToString() : "";
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetUserNameExW(int nameFormat, StringBuilder name, ref int size);
    }
}
