using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace ButeoPDF.SetupHelper
{
    /// <summary>
    ///     Creates the machine-wide folders of the audit trail with their permissions:
    ///     <list type="bullet">
    ///         <item>
    ///             <description>
    ///                 ProgramData\ButeoPDF\Audit: users can create files and append to them, read them, but cannot
    ///                 overwrite, truncate, rename or delete them, and the owner of a file has no implicit right to change its
    ///                 permissions (OWNER RIGHTS). Administrators and the system have full control (a local administrator can
    ///                 always change the files: send the events to the SIEM, which is the real protection).
    ///             </description>
    ///         </item>
    ///     </list>
    ///     The folders and their content are never removed by the uninstaller.
    /// </summary>
    internal static class AuditFolders
    {
        public static void Create()
        {
            Create(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ButeoPDF"));
        }

        internal static void Create(string root)
        {
            var audit = Path.Combine(root, "Audit");
            var spool = Path.Combine(root, "Spool");
            Directory.CreateDirectory(audit);
            Directory.CreateDirectory(spool);

            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            var ownerRights = new SecurityIdentifier("S-1-3-4");

            // The folder above them: users can list it and enter the folders they are allowed into, but cannot create,
            // rename or replace anything in it (a folder that exists already, made by a user, loses its rights too:
            // the owner has no implicit right to change the permissions).
            var rootSecurity = new DirectorySecurity();
            rootSecurity.SetAccessRuleProtection(true, false);
            AddFull(rootSecurity, system);
            AddFull(rootSecurity, administrators);
            rootSecurity.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.ReadAndExecute,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            rootSecurity.AddAccessRule(new FileSystemAccessRule(ownerRights,
                FileSystemRights.ReadPermissions | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(root).SetAccessControl(rootSecurity);

            // Spool: the files of the jobs that come from the network, written by the print monitor (SYSTEM).
            // Only SYSTEM and the administrators; the account that opens a job gets access to that job's files only.
            var spoolSecurity = new DirectorySecurity();
            spoolSecurity.SetAccessRuleProtection(true, false);
            AddFull(spoolSecurity, system);
            AddFull(spoolSecurity, administrators);
            spoolSecurity.AddAccessRule(new FileSystemAccessRule(ownerRights,
                FileSystemRights.ReadPermissions | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(spool).SetAccessControl(spoolSecurity);

            // Audit: no inheritance from ProgramData (its CREATOR OWNER entry would give the creator full control)
            var auditSecurity = new DirectorySecurity();
            auditSecurity.SetAccessRuleProtection(true, false);
            AddFull(auditSecurity, system);
            AddFull(auditSecurity, administrators);
            // the folder itself: list and create files
            auditSecurity.AddAccessRule(new FileSystemAccessRule(users,
                FileSystemRights.CreateFiles | FileSystemRights.ListDirectory | FileSystemRights.ReadAttributes |
                FileSystemRights.ReadExtendedAttributes | FileSystemRights.ReadPermissions | FileSystemRights.Synchronize,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            // the files in it: read and append, nothing else
            auditSecurity.AddAccessRule(new FileSystemAccessRule(users,
                FileSystemRights.ReadData | FileSystemRights.AppendData | FileSystemRights.ReadAttributes |
                FileSystemRights.ReadExtendedAttributes | FileSystemRights.ReadPermissions | FileSystemRights.Synchronize,
                InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));
            // the owner of a file created by a user has no implicit right to change its permissions
            auditSecurity.AddAccessRule(new FileSystemAccessRule(ownerRights,
                FileSystemRights.ReadPermissions | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
                InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));
            new DirectoryInfo(audit).SetAccessControl(auditSecurity);

            Console.WriteLine("Audit folders ready: " + root);
        }

        /// <summary>
        ///     Empties the spool folder of the print monitor (documents of unfinished jobs) when the program is removed.
        ///     The audit folder is never touched. Links are not followed.
        /// </summary>
        public static void CleanSpool()
        {
            var spool = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "ButeoPDF", "Spool");
            if (!Directory.Exists(spool) || (File.GetAttributes(spool) & FileAttributes.ReparsePoint) != 0)
                return;

            var removed = CleanFolder(spool, true);
            Console.WriteLine("Spool folder emptied: " + removed + " file(s)");
        }

        private static int CleanFolder(string folder, bool isRoot)
        {
            var removed = 0;
            foreach (var file in Directory.GetFiles(folder))
                try
                {
                    var info = new FileInfo(file);
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    info.IsReadOnly = false;
                    info.Delete();
                    removed++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }

            foreach (var sub in Directory.GetDirectories(folder))
                if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0)
                    removed += CleanFolder(sub, false);

            if (!isRoot)
                try
                {
                    Directory.Delete(folder);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }

            return removed;
        }

        private static void AddFull(DirectorySecurity security, SecurityIdentifier identity)
        {
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Allow));
        }
    }
}
