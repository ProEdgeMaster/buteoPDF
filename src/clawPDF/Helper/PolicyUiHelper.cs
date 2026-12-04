using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using clawSoft.clawPDF.Core.Policies;

namespace clawSoft.clawPDF.Helper
{
    /// <summary>
    ///     Marks controls whose value is set by Group Policy: the control is disabled and explains why
    ///     (tooltip and screen reader help text, WCAG 4.1.2 / 3.3.2).
    /// </summary>
    internal static class PolicyUiHelper
    {
        private static string ManagedText =>
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt"
                ? "Esta definição é gerida pela sua organização."
                : "This setting is managed by your organization.";

        /// <summary>Disables <paramref name="element" /> if the policy is configured.</summary>
        public static void LockIfManaged(FrameworkElement element, string policyName)
        {
            if (element == null || !PolicyManager.Current.IsManaged(policyName)) return;

            element.IsEnabled = false;
            element.ToolTip = ManagedText;
            AutomationProperties.SetHelpText(element, ManagedText);
        }

        /// <summary>Disables <paramref name="element" /> if any of the policies is configured.</summary>
        public static void LockIfAnyManaged(FrameworkElement element, params string[] policyNames)
        {
            foreach (var name in policyNames)
                if (PolicyManager.Current.IsManaged(name))
                {
                    LockIfManaged(element, name);
                    return;
                }
        }
    }
}
