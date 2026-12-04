using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CryoNet.Services;

namespace CryoNet.Views
{
    public partial class CommandPaletteWindow : Window
    {
        public string? ExecutedCommandText { get; private set; }
        private readonly IReadOnlyList<string> _activeAppNames;
        private readonly List<string> _recentHistory;
        private int _historyCursor = -1;

        public CommandPaletteWindow()
        {
            InitializeComponent();
            _activeAppNames = (App.CurrentApp?.LatestApps ?? Array.Empty<CryoNet.Models.AppNetworkEntry>())
                .Select(a => a.AppName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            _recentHistory = SettingsService.Instance.Current.CommandPaletteHistory?.ToList() ?? new List<string>();

            LstSuggestions.ItemsSource = CommandPaletteService.FilterSuggestions("", _activeAppNames, _recentHistory);
            if (LstSuggestions.Items.Count > 0) LstSuggestions.SelectedIndex = 0;
            Loaded += (_, _) =>
            {
                TxtPaletteQuery.Focus();
                Keyboard.Focus(TxtPaletteQuery);
            };
        }

        private void TxtPaletteQuery_TextChanged(object sender, TextChangedEventArgs e)
        {
            LstSuggestions.ItemsSource = CommandPaletteService.FilterSuggestions(TxtPaletteQuery.Text, _activeAppNames, _recentHistory);
            if (LstSuggestions.Items.Count > 0) LstSuggestions.SelectedIndex = 0;
        }

        private void TxtPaletteQuery_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && (e.Key == Key.Up || e.Key == Key.Down) && _recentHistory.Count > 0)
            {
                _historyCursor = e.Key == Key.Up
                    ? Math.Min(_recentHistory.Count - 1, _historyCursor + 1)
                    : Math.Max(0, _historyCursor - 1);
                TxtPaletteQuery.Text = _recentHistory[_historyCursor];
                TxtPaletteQuery.CaretIndex = TxtPaletteQuery.Text.Length;
                e.Handled = true;
            }
            else if (e.Key == Key.Down && LstSuggestions.Items.Count > 0)
            {
                LstSuggestions.SelectedIndex = Math.Min(LstSuggestions.Items.Count - 1, LstSuggestions.SelectedIndex + 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Up && LstSuggestions.Items.Count > 0)
            {
                LstSuggestions.SelectedIndex = Math.Max(0, LstSuggestions.SelectedIndex - 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Tab && LstSuggestions.SelectedItem is PaletteSuggestion tabSel)
            {
                TxtPaletteQuery.Text = tabSel.CommandText;
                TxtPaletteQuery.CaretIndex = TxtPaletteQuery.Text.Length;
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
                var hist = SettingsService.Instance.Current.CommandPaletteHistory;
                hist.RemoveAll(x => x.Equals(raw, StringComparison.OrdinalIgnoreCase));
                hist.Insert(0, raw);
                if (hist.Count > 15) hist.RemoveRange(15, hist.Count - 15);
                SettingsService.Instance.Save(notify: false);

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
