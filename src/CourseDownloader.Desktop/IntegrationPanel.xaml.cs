using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CourseDownloader.Core;

namespace CourseDownloader.Desktop;
public partial class IntegrationPanel : UserControl
{
    private CourseManifest? pending;
    private InboxItem? message;
    internal Func<CourseManifest, bool>? Import { get; set; }
    public IntegrationPanel() { InitializeComponent(); }
    private void RefreshClick(object sender, RoutedEventArgs e)
    {
        Safe(() => {
            var entries = NativeInbox.Read();
            Messages.ItemsSource = entries;
            Messages.SelectedIndex = entries.Count > 0 ? 0 : -1;
            if (entries.Count == 0) Show(null, null);
            Status.Text = $"{entries.Count} mensagens disponíveis. Native Messaging precisa de registro autorizado.";
        });
    }
    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Messages.SelectedItem is InboxItem item) Show(item.Manifest, item);
        else Show(null, null);
    }
    private void FileClick(object sender, RoutedEventArgs e) => Safe(() => {
        var dialog = new OpenFileDialog { Filter = "Listas|*.json;*.txt" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) { Messages.SelectedIndex = -1; Show(CourseManifest.Import(dialog.FileName), null); }
    });
    private void RemoveClick(object sender, RoutedEventArgs e) => Safe(() => {
        if (message == null) return;
        if (MessageBox.Show("Excluir esta mensagem da caixa de entrada?", "Extensão", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        NativeInbox.Remove(message); RefreshClick(sender, e);
    });
    private void Show(CourseManifest? manifest, InboxItem? item)
    {
        pending = manifest; message = item; Preview.ItemsSource = manifest?.Aulas;
        Accept.IsEnabled = manifest != null; Status.Text = manifest == null ? "Nenhuma lista selecionada." : $"{manifest.Curso}: {manifest.Aulas.Count} aulas prontas para revisão.";
    }
    private void AcceptClick(object sender, RoutedEventArgs e) => Safe(() => {
        if (pending == null || Import?.Invoke(pending) != true) return;
        if (message != null) NativeInbox.Remove(message);
        Show(null,null); Messages.ItemsSource = NativeInbox.Read(); Status.Text = "Lista importada.";
    });
    private void Safe(Action action) { try { action(); } catch (Exception ex) { Status.Text = ex is FormatException ? "Lista inválida. Confira os campos." : "Não foi possível concluir a operação."; } }
}