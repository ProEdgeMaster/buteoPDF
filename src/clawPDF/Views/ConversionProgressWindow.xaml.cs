using System;
using System.Timers;
using System.Windows;
using System.Windows.Automation;
using clawSoft.clawPDF.Core.Jobs;
using clawSoft.clawPDF.Shared.Helper;

namespace clawSoft.clawPDF.Views
{
    /// <summary>
    ///     Small, accessible progress dialog shown while a job is being converted.
    ///     Shows a text status (read by screen readers), a progress bar and the percentage.
    /// </summary>
    internal partial class ConversionProgressWindow : Window
    {
        private const string TranslationSection = "ConversionProgressWindow";

        private readonly Timer _timer = new Timer(500);

        // Respect the Windows "show animations" setting (WCAG 2.2.2 / 2.3.3)
        private readonly bool _animationsEnabled = SystemParameters.ClientAreaAnimation;

        public ConversionProgressWindow()
        {
            InitializeComponent();

            var translator = TranslationHelper.Instance.TranslatorInstance;

            StatusText.Text = translator.GetTranslation(TranslationSection, "Converting", "Converting document…");
            DetailText.Text = translator.GetTranslation(TranslationSection, "PleaseWait", "Please wait.");
            AutomationProperties.SetName(Progress,
                translator.GetTranslation(TranslationSection, "ProgressName", "Conversion progress"));

            // With animations turned off the indeterminate marquee is replaced by a static bar;
            // the text above still communicates the state.
            if (!_animationsEnabled)
                Progress.IsIndeterminate = false;
        }

        public void ApplyJob(IJob job)
        {
            job.OnJobCompleted += job_OnJobCompleted;
            job.OnJobProgressChanged += job_OnJobProgressChanged;

            // Backup timer to close window if the event should not be fired for some reason
            _timer.Elapsed += (sender, args) =>
            {
                if (job.Completed) job_OnJobCompleted(this, null);
            };
            _timer.Start();
        }

        private void job_OnJobProgressChanged(object sender, JobProgressChangedEventArgs e)
        {
            var percent = Math.Max(0, Math.Min(100, e.ProgressPercentage));

            Action update = () =>
            {
                Progress.IsIndeterminate = false;
                Progress.Value = percent;

                var translator = TranslationHelper.Instance.TranslatorInstance;
                DetailText.Text = string.Format(
                    translator.GetTranslation(TranslationSection, "PercentComplete", "{0} % complete"), percent);
            };

            Dispatcher.BeginInvoke(update);
        }

        private void job_OnJobCompleted(object sender, JobCompletedEventArgs e)
        {
            Action closeAction = Close;
            Dispatcher.BeginInvoke(closeAction);

            if (_timer != null)
                _timer.Enabled = false;
        }
    }
}
