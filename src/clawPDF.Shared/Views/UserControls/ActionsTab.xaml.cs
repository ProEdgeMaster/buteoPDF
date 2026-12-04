using System.Windows.Controls;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Shared.ViewModels.UserControls;

namespace ButeoPDF.Shared.Views.UserControls
{
    public partial class ActionsTab : UserControl
    {
        public ActionsTab()
        {
            InitializeComponent();
            if (TranslationHelper.Instance.IsInitialized) TranslationHelper.Instance.TranslatorInstance.Translate(this);
        }

        public ActionsTabViewModel ViewModel => (ActionsTabViewModel)DataContext;
    }
}