using System.Collections.Specialized;
using System.Windows.Controls;

namespace ManjarXBridge.App.Views.Pages
{
    public partial class LogsPage : UserControl
    {
        private bool _autoScrollHooked;

        public LogsPage()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => HookAutoScroll(e.NewValue as ManjarXBridge.App.ViewModels.LogsViewModel);
        }

        private void HookAutoScroll(ManjarXBridge.App.ViewModels.LogsViewModel viewModel)
        {
            if (viewModel == null || _autoScrollHooked)
            {
                return;
            }
            _autoScrollHooked = true;
            var list = LogList;
            System.Collections.Specialized.NotifyCollectionChangedEventHandler handler = (sender, args) =>
            {
                if (viewModel.Autoscroll && list.Items.Count > 0)
                {
                    list.ScrollIntoView(list.Items[list.Items.Count - 1]);
                }
            };
            viewModel.Lines.CollectionChanged += handler;
        }
    }
}
