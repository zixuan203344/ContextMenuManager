using ContextMenuManager.Methods;
using System.Windows.Controls;

namespace ContextMenuManager.Views
{
    public partial class DonateView : UserControl
    {
        public DonateView()
        {
            InitializeComponent();
            RefreshContent();
        }

        public void RefreshContent()
        {
            DonateInfoText.Text = AppString.Other.Donate;
        }
    }
}
