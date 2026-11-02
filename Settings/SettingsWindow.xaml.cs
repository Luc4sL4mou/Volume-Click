using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VolumeClick.Input;
using VolumeClick.Native;
using VolumeClick.Overlay;
using VolumeClick.Services;

namespace VolumeClick.Settings;

public partial class SettingsWindow : Window
{
    /// <summary>Uma linha da tela: "Aumentar volume  [ atalho ]  [Alterar]".</summary>
    private sealed class ShortcutRow
    {
        public required InputTrigger Trigger { get; set; }
        public required InputTrigger Default { get; init; }
        public required TextBlock Text { get; init; }
    }

    private readonly AppSettings _working;
    private readonly InputHook _hook;
    private readonly Action<AppSettings> _onSave;
    private readonly DispatcherTimer _captureTimeout = new() { Interval = TimeSpan.FromSeconds(15) };

    private readonly ShortcutRow _mouseUp, _mouseDown, _keyUp, _keyDown;
    private ShortcutRow[] Rows => new[] { _mouseUp, _mouseDown, _keyUp, _keyDown };
    private ShortcutRow? _capturing; // linha que está esperando uma tecla/botão

    public SettingsWindow(AppSettings current, InputHook hook, Action<AppSettings> onSave)
    {
        InitializeComponent();
        _working = current.Clone(); // edita uma cópia: "Cancelar" não altera nada
        _hook = hook;
        _onSave = onSave;

        // A janela nunca passa do tamanho da tela útil; o conteúdo rola se precisar.
        MaxHeight = SystemParameters.WorkArea.Height - 24;

        PositionBox.ItemsSource = new[]
        {
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.BottomCenter, "Embaixo, centro"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.TopCenter, "Em cima, centro"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.Center, "Centro da tela"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.BottomLeft, "Embaixo, esquerda"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.BottomRight, "Embaixo, direita"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.TopLeft, "Em cima, esquerda"),
            new KeyValuePair<OverlayPosition, string>(OverlayPosition.TopRight, "Em cima, direita"),
        };

        // Trocar aqui já aplica (prévia); só fica gravado ao Salvar.
        ThemeBox.ItemsSource = new[]
        {
            new KeyValuePair<bool, string>(true, "Escuro"),
            new KeyValuePair<bool, string>(false, "Claro"),
        };
        ThemeBox.SelectedValue = _working.DarkMode;
        Theme.Apply(this, _working.DarkMode);

        StepSlider.Value = Math.Min(_working.StepPercent, 10);
        DurationSlider.Value = Math.Clamp(_working.OverlayDisplayMs / 1000.0, 0.5, 6);
        PositionBox.SelectedValue = _working.OverlayPosition;
        MouseCheck.IsChecked = _working.MouseEnabled;
        KeyboardCheck.IsChecked = _working.KeyboardEnabled;

        _mouseUp = AddRow(MouseRows, "Aumentar volume", _working.MouseUp, InputTrigger.DefaultUp);
        _mouseDown = AddRow(MouseRows, "Diminuir volume", _working.MouseDown, InputTrigger.DefaultDown);
        _keyUp = AddRow(KeyboardRows, "Aumentar volume", _working.KeyboardUp, InputTrigger.DefaultKeyUp);
        _keyDown = AddRow(KeyboardRows, "Diminuir volume", _working.KeyboardDown, InputTrigger.DefaultKeyDown);
        RefreshShortcuts();

        _captureTimeout.Tick += (_, _) =>
        {
            _hook.CancelCapture();
            _capturing = null;
            _captureTimeout.Stop();
            RefreshShortcuts();
            SetStatus("Tempo esgotado. Clique em Alterar para tentar de novo.", error: false);
        };
        Closed += (_, _) => { _captureTimeout.Stop(); _hook.CancelCapture(); }; // nunca deixa a captura ligada
    }

    /// <summary>Traz a janela para frente, mesmo se estiver minimizada ou atrás de outra.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Topmost = true;   // truque: força para cima...
        Activate();
        Topmost = false;  // ...e volta ao normal
    }

    private ShortcutRow AddRow(Panel parent, string label, InputTrigger trigger, InputTrigger def)
    {
        var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        var box = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Child = text,
        };
        // Cores do tema (Theme.cs): acompanham a troca claro/escuro.
        box.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        box.SetResourceReference(Border.BorderBrushProperty, "ControlBorderBrush");
        var button = new Button { Content = "Alterar", Height = 32 };
        var row = new ShortcutRow { Trigger = trigger, Default = def, Text = text };
        button.Click += (_, _) => StartCapture(row);

        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        var labelBlock = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(box, 1);
        Grid.SetColumn(button, 2);
        grid.Children.Add(labelBlock);
        grid.Children.Add(box);
        grid.Children.Add(button);
        parent.Children.Add(grid);
        return row;
    }

    private void RefreshShortcuts()
    {
        foreach (var r in Rows)
        {
            r.Text.Text = r == _capturing
                ? "Aguardando…"
                : r.Trigger == r.Default ? r.Trigger.Describe() + "  (padrão)" : r.Trigger.Describe();
        }
    }

    private void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "ErrorBrush" : "SubtleTextBrush");
    }

    private void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeBox.SelectedValue is bool dark) Theme.Apply(this, dark);
    }

    private void StartCapture(ShortcutRow row)
    {
        _capturing = row;
        RefreshShortcuts();
        SetStatus("Pressione agora o botão do mouse, a tecla ou a combinação… (Esc cancela)", error: false);

        // O callback roda na thread do hook; passamos para a thread da interface.
        _hook.BeginCapture(t => Dispatcher.BeginInvoke(() => OnCaptured(row, t)));
        _captureTimeout.Stop();
        _captureTimeout.Start();
    }

    private void OnCaptured(ShortcutRow row, InputTrigger? t)
    {
        if (_capturing != row) return; // captura antiga/cancelada
        _capturing = null;
        _captureTimeout.Stop();

        if (t == null) SetStatus("", error: false);
        else if (!t.IsValid(out var reason)) SetStatus(reason, error: true);
        else if (Rows.Any(r => r != row && r.Trigger.Conflicts(t)))
            SetStatus("Esse atalho já está sendo usado em outra ação.", error: true);
        else
        {
            row.Trigger = t;
            SetStatus("", error: false);
        }
        RefreshShortcuts();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _hook.CancelCapture();
        _capturing = null;
        _captureTimeout.Stop();
        foreach (var r in Rows) r.Trigger = r.Default;
        MouseCheck.IsChecked = true;
        KeyboardCheck.IsChecked = true;
        RefreshShortcuts();
        SetStatus("Atalhos restaurados para o padrão.", error: false);
    }

    // A janela é aberta com Show() (não é diálogo), então IsCancel não fecha: fechamos "na mão".
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Esc fecha a janela (durante a captura de atalho o Esc é tratado pelo hook e nem chega aqui).
        if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; Close(); }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _hook.CancelCapture();
        _working.StepPercent = (int)StepSlider.Value;
        _working.OverlayDisplayMs = (int)Math.Round(DurationSlider.Value * 1000);
        _working.OverlayPosition = (OverlayPosition)PositionBox.SelectedValue;
        _working.DarkMode = ThemeBox.SelectedValue is not false;
        _working.MouseEnabled = MouseCheck.IsChecked == true;
        _working.KeyboardEnabled = KeyboardCheck.IsChecked == true;
        _working.MouseUp = _mouseUp.Trigger;
        _working.MouseDown = _mouseDown.Trigger;
        _working.KeyboardUp = _keyUp.Trigger;
        _working.KeyboardDown = _keyDown.Trigger;
        _onSave(_working.Normalize());
        Close();
    }
}
