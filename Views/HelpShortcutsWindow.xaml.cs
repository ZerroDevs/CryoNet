using System.Windows;
using System.Windows.Input;

namespace CryoNet.Views
{
    public partial class HelpShortcutsWindow : Window
    {
        public HelpShortcutsWindow()
        {
            InitializeComponent();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Escape or Key.F1) Close();
        }
    }
}
