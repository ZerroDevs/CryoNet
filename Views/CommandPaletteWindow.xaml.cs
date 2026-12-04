using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CryoNet.Services;

namespace CryoNet.Views
{
    public partial class CommandPaletteWindow : Window
    {
        public string? ExecutedCommandText { get; private set; }

        public CommandPaletteWindow()
        {
            InitializeComponent();
            LstSuggestions.ItemsSource = CommandPaletteService.DefaultSuggestions;
            if (LstSuggestions.Items.Count > 0) LstSuggestions.SelectedIndex = 0;
            Loaded += (_, _) =>
            {
                TxtPaletteQuery.Focus();
                Keyboard.Focus(TxtPaletteQuery);
            };
        }

        private void TxtPaletteQuery_TextChanged(object sender, TextChangedEventArgs e)
        {
            LstSuggestions.ItemsSource = CommandPaletteService.FilterSuggestions(TxtPaletteQuery.Text);
            if (LstSuggestions.Items.Count > 0) LstSuggestions.SelectedIndex = 0;
        }

        private void TxtPaletteQuery_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Down && LstSuggestions.Items.Count > 0)
            {
                LstSuggestions.SelectedIndex = Math.Min(LstSuggestions.Items.Count - 1, LstSuggestions.SelectedIndex + 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Up && LstSuggestions.Items.Count > 0)
            {
                LstSuggestions.SelectedIndex = Math.Max(0, LstSuggestions.SelectedIndex - 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                CommitExecution();
                e.Handled = true;
            }
        }

        private void LstSuggestions_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        private void LstSuggestions_MouseDoubleClick(object sender, MouseButtonEventArgs e) => CommitExecution();

        private void CommitExecution()
        {
            string raw = TxtPaletteQuery.Text.Trim();
            if (string.IsNullOrEmpty(raw) && LstSuggestions.SelectedItem is PaletteSuggestion sel)
            {
                raw = sel.CommandText;
            }
            else if (CommandPaletteService.ParseCommand(raw).Kind == PaletteActionKind.None && LstSuggestions.SelectedItem is PaletteSuggestion match)
            {
                raw = match.CommandText;
            }

            if (!string.IsNullOrWhiteSpace(raw))
            {
                ExecutedCommandText = raw;
                DialogResult = true;
                Close();
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        }
    }
}
