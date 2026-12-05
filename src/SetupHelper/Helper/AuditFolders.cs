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
    ///         <item>
    ///             <description>ProgramData\ButeoPDF\Queue: the queue of the events to send (users can change it).</description>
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
            var queue = Path.Combine(root, "Queue");
            Directory.CreateDirectory(audit);
            Directory.CreateDirectory(queue);

            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            var ownerRights = new SecurityIdentifier("S-1-3-4");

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

            // Queue: users can change it
            var queueSecurity = new DirectorySecurity();
            queueSecurity.SetAccessRuleProtection(true, false);
            AddFull(queueSecurity, system);
            AddFull(queueSecurity, administrators);
            queueSecurity.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Modify,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Allow));
            new DirectoryInfo(queue).SetAccessControl(queueSecurity);

            Console.WriteLine("Audit folders ready: " + root);
        }

        private static void AddFull(DirectorySecurity security, SecurityIdentifier identity)
        {
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Allow));
        }
    }
}
