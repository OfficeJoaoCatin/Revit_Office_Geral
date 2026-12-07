using System.Collections.Generic;
using System.Linq;
using System.Windows;
using WpfMessageBox = System.Windows.MessageBox;

namespace RevitFamilyImporter.LinkedViews
{
    public partial class LinkedViewsWindow : Window
    {
        private readonly List<LinkRow> _rows;
        internal LinkedViewsWindow(List<LinkRow> rows, string activeViewName)
        {
            InitializeComponent(); _rows = rows;
            ActiveViewText.Text = "Vista ativa: " + activeViewName;
            Links.ItemsSource = rows.OrderBy(row => row.Name).ToList();
        }
        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            Links.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true);
            Links.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
            var selected = _rows.Where(row => row.Selected).ToList();
            if (selected.Count == 0) { WpfMessageBox.Show(this, "Marque pelo menos uma instância de link."); return; }
            if (selected.Any(row => row.SelectedView == null)) { WpfMessageBox.Show(this, "Escolha uma vista para cada link marcado."); return; }
            DialogResult = true;
        }
        private void Links_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            var selected = Links.SelectedItems.Cast<LinkRow>().ToList();
            string? previous = CommonView.SelectedItem as string;
            if (selected.Count == 0) { CommonView.ItemsSource = null; return; }
            var common = CommonLinkedViewNames.Find(selected.Select(row => row.Views.Select(view => view.Label)));
            CommonView.ItemsSource = common;
            CommonView.SelectedItem = previous != null && common.Contains(previous) ? previous : null;
        }
        private void ApplyCommon_Click(object sender, RoutedEventArgs e)
        {
            var selected = Links.SelectedItems.Cast<LinkRow>().ToList();
            if (selected.Count == 0) { WpfMessageBox.Show(this, "Selecione as linhas dos links usando Ctrl."); return; }
            if (!(CommonView.SelectedItem is string name)) { WpfMessageBox.Show(this, "Selecione uma vista comum aos links selecionados."); return; }
            foreach (var row in selected)
            {
                var match = row.Views.Single(view => string.Equals(view.Label, name, System.StringComparison.Ordinal));
                row.SelectedView = match;
                row.Selected = true;
            }
        }
    }
}
