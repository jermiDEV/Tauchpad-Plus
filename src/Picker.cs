using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Tauchpad;
public partial class MainWindow
{
    private RunningApp[] apps = [];
    private int refreshId;
    private bool loading;
    private string? loadError;
    private void Choose(object sender, RoutedEventArgs e)
    {
        gesture.Cancel();
        if(index<0)return;
        PickerCorner.Text = ZoneName(index);
        Dim(true); Fade(Picker);
        Picker.Visibility = Visibility.Visible;
        Search.Clear();
        Search.Focus();
        ReloadApps(sender,e);
    }
    private async void ReloadApps(object sender, RoutedEventArgs e)
    {
        int request = ++refreshId;
        loading = true;
        loadError = null;
        apps = [];
        Filter();
        RunningApp[]? result;
        try { result = await Task.Run(RunningApp.List).ConfigureAwait(false); }
        catch (Exception) { result = null; }
        if (Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (request != refreshId) return;
            if (result == null) loadError = "Список недоступен. Обновите его или выберите файл.";
            apps = result ?? [];
            loading = false;
            Filter();
        });
    }

    private void SearchChanged(object sender, TextChangedEventArgs args) => Filter();
    private void Filter()
    {
        string query = Search.Text.Trim();
        SearchHint.Visibility = Search.Text.Length==0 ? Visibility.Visible : Visibility.Hidden;
        var matches = apps.Where(a => a.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase) ||
            (!a.Packaged && a.Detail.Contains(query,StringComparison.CurrentCultureIgnoreCase))).ToArray();
        Choices.ItemsSource = matches;
        NoApps.Text = loading ? "Ищем открытые окна…" : loadError ?? (matches.Length != 0 ? "" :
            query.Length>0 ? "Совпадений нет. Попробуйте другое название." : "Откройте приложение и обновите список.");
        ListScroll.ScrollToTop();
    }
    private void ClosePicker()
    {
        refreshId++;
        Picker.Visibility = Visibility.Collapsed;
        Dim(false);
        Choices.ItemsSource = null;
        apps = [];
        gesture.Cancel();
        ChooseApp.Focus();
    }
    private void Dismiss(object sender,RoutedEventArgs args) => ClosePicker();
    private void OutsidePicker(object sender,MouseButtonEventArgs e) { e.Handled=true; ClosePicker(); }
    private void PickApp(object sender,RoutedEventArgs args)
    {
        if (sender is Button { DataContext: RunningApp app }) Assign(app);
    }
    internal void Assign(RunningApp app)
    {
        ClosePicker();
        if(index<0)return;
        Remember();
        Current.Path = app.Target;
        Current.Enabled = true;
        Pad.Apps[index] = app;
        Select(index);
        ScheduleSave();
    }
    private void PickerKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Escape) { e.Handled=true; ClosePicker(); }
        else if (e.Key==Key.Enter && Search.IsKeyboardFocusWithin &&
            Choices.Items.Count>0 && Choices.Items[0] is RunningApp first)
        {
            e.Handled=true;
            Assign(first);
        }
        else if (e.Key==Key.Down && Search.IsKeyboardFocusWithin)
        {
            e.Handled=true;
            Search.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
    }
}
