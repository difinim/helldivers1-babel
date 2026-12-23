using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Babel.App.Services;
using Babel.App.ViewModels;
using Babel.App.Views;
using Babel.Core.Models;
using Babel.Core.Services;
using Babel.Core.Utilities;

namespace Babel.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _layoutSaveDebounceTimer;
    private GlobalHotkeyService? _hotkeyService;
    private ControllerInputService? _controllerInputService;
    private TrayIconService? _trayIconService;
    private UpdateRelaunchCoordinator? _updateCoordinator;
    private bool _isKeyVisible;
    private bool _isExplicitExit;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        _viewModel.PresetLoaded += OnViewModelPresetLoaded;
        DataContext = _viewModel;

        MainRadialDialer.AllLayersProvider = () => _viewModel.QuickChatLayers;
        MainRadialDialer.LayerLookup = id => _viewModel.QuickChatLayers.FirstOrDefault(l => l.Id == id);
        MainRadialDialer.ShortcutLookup = dir => _viewModel.Config.GetRadialSliceShortcut(dir);

        _layoutSaveDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1.5)
        };
        _layoutSaveDebounceTimer.Tick += (_, _) =>
        {
            _layoutSaveDebounceTimer.Stop();
            SaveWindowAndGridConfiguration();
        };

        RestoreWindowConfiguration();
        RestoreLogColumnWidths();

        LocalizationService.Instance.LanguageChanged += (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                BtnShowHideKey.Content = LocalizationService.Instance.GetString(_isKeyVisible ? "Settings_Btn_Hide" : "Settings_Btn_Show");
            });
        };

        Loaded += OnWindowLoaded;
        Closing += OnWindowClosing;
        StateChanged += OnWindowStateChanged;
        LocationChanged += (_, _) => ScheduleLayoutSave();
        SizeChanged += (_, _) => ScheduleLayoutSave();
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;

        // Initialize Global Hotkeys
        _hotkeyService = new GlobalHotkeyService
        {
            IsPipeConnected = () => _viewModel.PipeServer.IsClientConnected,
            GetTargetGameProcessId = () => _viewModel.ProcessMonitor.TargetProcessId,
            IsDialerPreviewOpen = () => RadialDialerOverlayService.IsPreviewOpen
        };
        _hotkeyService.Initialize(hwnd);
        _hotkeyService.RegisterPauseHotkey(_viewModel.PauseHotkey);
        _hotkeyService.RegisterToggleTranslationHotkey(_viewModel.ToggleTranslationHotkey);
        _hotkeyService.RegisterToggleQuickChatHotkey(_viewModel.ToggleQuickChatHotkey);
        _hotkeyService.RegisterQuickChatOverlayHotkey(_viewModel.QuickChatOverlayHotkey);
        _hotkeyService.RegisterMacroHotkeys(_viewModel.Config.QuickChatMacros);

        _viewModel.MacroHotkeysChanged += () =>
        {
            _hotkeyService?.RegisterMacroHotkeys(_viewModel.Config.QuickChatMacros);
        };

        _viewModel.RadialDialerSliceShortcutsChanged += () =>
        {
            _hotkeyService?.RegisterRadialDialerSliceShortcuts(_viewModel.Config.RadialDialerSliceShortcuts);
            MainRadialDialer.Redraw();
        };

        _viewModel.PropertyChanged += (s, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.PauseHotkey))
            {
                _hotkeyService?.RegisterPauseHotkey(_viewModel.PauseHotkey);
            }
            else if (args.PropertyName == nameof(MainViewModel.ToggleTranslationHotkey))
            {
                _hotkeyService?.RegisterToggleTranslationHotkey(_viewModel.ToggleTranslationHotkey);
            }
            else if (args.PropertyName == nameof(MainViewModel.ToggleQuickChatHotkey))
            {
                _hotkeyService?.RegisterToggleQuickChatHotkey(_viewModel.ToggleQuickChatHotkey);
            }
            else if (args.PropertyName == nameof(MainViewModel.QuickChatOverlayHotkey))
            {
                _hotkeyService?.RegisterQuickChatOverlayHotkey(_viewModel.QuickChatOverlayHotkey);
            }
            else if (args.PropertyName == nameof(MainViewModel.QuickChatUseLayers))
            {
                if (_hotkeyService != null)
                {
                    _hotkeyService.UseLayers = _viewModel.QuickChatUseLayers;
                }
                if (_controllerInputService != null)
                {
                    _controllerInputService.UseLayers = _viewModel.QuickChatUseLayers;
                }
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerShortcut))
            {
                _hotkeyService?.RegisterRadialDialerHotkey(_viewModel.RadialDialerShortcut);
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerMouseEnabled))
            {
                if (_hotkeyService != null)
                {
                    _hotkeyService.RadialDialerMouseEnabled = _viewModel.RadialDialerMouseEnabled;
                }
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerSelectShortcut))
            {
                _hotkeyService?.RegisterRadialDialerSelectHotkey(_viewModel.RadialDialerSelectShortcut);
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerSwallowInput))
            {
                if (_hotkeyService != null)
                {
                    _hotkeyService.RadialDialerSwallowInput = _viewModel.RadialDialerSwallowInput;
                }
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerControllerEnabled))
            {
                if (_controllerInputService != null)
                {
                    _controllerInputService.IsEnabled = _viewModel.RadialDialerControllerEnabled;
                }
            }
            else if (args.PropertyName == nameof(MainViewModel.RadialDialerControllerCombo))
            {
                if (_controllerInputService != null)
                {
                    _controllerInputService.TriggerCombo = _viewModel.RadialDialerControllerCombo;
                }
            }
        };

        _hotkeyService.PauseHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() => _viewModel.TogglePause());
        };

        _hotkeyService.ToggleTranslationHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() => _viewModel.ToggleTranslation());
        };

        _hotkeyService.ToggleQuickChatHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() => _viewModel.ToggleQuickChat());
        };

        _hotkeyService.QuickChatOverlayHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_viewModel.QuickChatUseLayers)
                {
                    _viewModel.CycleActiveDialerPreset();
                }
                else
                {
                    _viewModel.ToggleQuickChatOverlay();
                }
            });
        };

        _hotkeyService.CycleDialerPresetHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() => _viewModel.CycleActiveDialerPreset());
        };

        _hotkeyService.MacroHotkeyPressed += slotId =>
        {
            Dispatcher.BeginInvoke(async () =>
            {
                await _viewModel.TestSendMacroAsync(slotId);
            });
        };

        _hotkeyService.UseLayers = _viewModel.QuickChatUseLayers;
        _hotkeyService.RadialDialerMouseEnabled = _viewModel.RadialDialerMouseEnabled;
        _hotkeyService.RadialDialerSwallowInput = _viewModel.RadialDialerSwallowInput;
        _hotkeyService.RegisterRadialDialerHotkey(_viewModel.RadialDialerShortcut);
        _hotkeyService.RegisterRadialDialerSelectHotkey(_viewModel.RadialDialerSelectShortcut);
        _hotkeyService.RegisterRadialDialerSliceShortcuts(_viewModel.Config.RadialDialerSliceShortcuts);

        RadialDialerOverlayService.StateResetRequired += () =>
        {
            _hotkeyService?.ResetMouseNavigation();
        };

        RadialDialerOverlayService.ControllerInputSuppressionChanged += (suppressB, suppressRightStick) =>
        {
            _viewModel.SetControllerInputSuppression(suppressB, suppressRightStick);
        };

        _hotkeyService.RadialDialerHotkeyPressed += () =>
        {
            Dispatcher.BeginInvoke(() => RadialDialerOverlayService.OpenOrNavigateBack(_viewModel.GetActiveDialerLayers()));
        };

        _hotkeyService.RadialSliceTriggered += dir =>
        {
            Dispatcher.BeginInvoke(async () =>
            {
                await _viewModel.ExecuteRadialSliceAsync(dir);
            });
        };

        _hotkeyService.RadialSliceHighlightChanged += dir =>
        {
            RadialDialerOverlayService.SetHighlightedDirection(dir);
        };

        _hotkeyService.RadialMouseSliceSelected += dir =>
        {
            Dispatcher.BeginInvoke(async () =>
            {
                await _viewModel.ExecuteRadialSliceAsync(dir);
            });
        };

        // Initialize XInput Controller support for Radial Dialer
        _controllerInputService = new ControllerInputService
        {
            UseLayers = _viewModel.QuickChatUseLayers,
            IsEnabled = _viewModel.RadialDialerControllerEnabled,
            TriggerCombo = _viewModel.RadialDialerControllerCombo,
            IsPipeConnected = () => _viewModel.PipeServer.IsClientConnected,
            GetTargetGameProcessId = () => _viewModel.ProcessMonitor.TargetProcessId,
            IsDialerPreviewOpen = () => RadialDialerOverlayService.IsPreviewOpen
        };
        _controllerInputService.RadialDialerToggleRequested += () =>
        {
            Dispatcher.BeginInvoke(() => RadialDialerOverlayService.OpenOrNavigateBack(
                _viewModel.GetActiveDialerLayers(),
                openedByController: true,
                controllerCombo: _viewModel.RadialDialerControllerCombo));
        };
        _controllerInputService.RadialDialerInstantDismissRequested += () =>
        {
            Dispatcher.BeginInvoke(RadialDialerOverlayService.DismissInstant);
        };
        _controllerInputService.RadialSliceHighlightChanged += dir =>
        {
            RadialDialerOverlayService.SetHighlightedDirection(dir);
        };
        _controllerInputService.RadialSliceSelected += dir =>
        {
            Dispatcher.BeginInvoke(async () =>
            {
                await _viewModel.ExecuteRadialSliceAsync(dir);
            });
        };
        _controllerInputService.Initialize(hwnd);

        // Track column width changes dynamically
        foreach (var col in HistoryDataGrid.Columns)
        {
            var desc = DependencyPropertyDescriptor.FromProperty(DataGridColumn.WidthProperty, typeof(DataGridColumn));
            desc?.AddValueChanged(col, (_, _) => ScheduleLayoutSave());
        }

        // Initialize System Tray
        _trayIconService = new TrayIconService(this);
        _trayIconService.Initialize();
        _trayIconService.OpenRequested += RestoreWindow;
        _trayIconService.TogglePauseRequested += () => _viewModel.TogglePause();
        _trayIconService.ExitRequested += OnExitRequested;

        if (Application.Current != null)
        {
            Application.Current.SessionEnding += (_, _) => _isExplicitExit = true;
        }

        // Initialize PasswordBox from config
        GeminiPasswordBox.Password = _viewModel.GeminiApiKey;
        GeminiPlainTextBox.Text = _viewModel.GeminiApiKey;

        // Start background pipe and monitor services
        _viewModel.StartServices();

        // Option B: Start background auto-update coordinator
        _updateCoordinator = new UpdateRelaunchCoordinator(
            new AutoUpdateService(),
            _viewModel.ProcessMonitor,
            TriggerSilentRestartAndExit);
        _updateCoordinator.Start();

        Loaded += (_, _) => UpdateEditorLayerDisplay();
    }

    private void TriggerSilentRestartAndExit()
    {
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var currentPid = Environment.ProcessId;
                var exePath = Environment.ProcessPath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "HD1-Babel.exe");

                var startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = $"--wait-pid {currentPid}",
                    UseShellExecute = true,
                    WorkingDirectory = AppContext.BaseDirectory
                };

                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                BabelLog.Error("MainWindow", "Failed to launch updated binary during silent restart", ex);
                return;
            }

            OnExitRequested();
        });
    }

    private void OnExitRequested()
    {
        if (_isExplicitExit) return;
        _isExplicitExit = true;

        SaveWindowAndGridConfiguration();
        FlushPendingLogs();

        ToastNotificationService.CloseCurrent();
        QuickChatOverlayService.Hide();
        RadialDialerOverlayService.Dismiss();

        _controllerInputService?.Dispose();
        _hotkeyService?.Dispose();

        _updateCoordinator?.Dispose();
        _viewModel.StopServices();

        _trayIconService?.Dispose();

        Close();
        Application.Current?.Shutdown();
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            SaveWindowAndGridConfiguration();
            Hide();
            _trayIconService?.UpdateStatus($"Helldivers 1 Babel - {_viewModel.StatusBadgeText} [{_viewModel.TargetLanguage}]");
            ToastNotificationService.Show("Helldivers 1 Babel", "Minimized to System Tray (Active in background)", ToastType.Info);
        }
        else
        {
            ScheduleLayoutSave();
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_isExplicitExit)
        {
            return;
        }

        SaveWindowAndGridConfiguration();

        // Minimize to tray instead of closing unless explicitly exiting
        e.Cancel = true;
        Hide();
        _trayIconService?.UpdateStatus($"Helldivers 1 Babel - {_viewModel.StatusBadgeText} [{_viewModel.TargetLanguage}]");
        ToastNotificationService.Show("Helldivers 1 Babel", "Minimized to System Tray (Active in background)", ToastType.Info);
    }

    public void RestoreAndBringToForeground()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();

        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        if (hwnd != IntPtr.Zero)
        {
            NativeWindowMethods.BringWindowToForeground(hwnd);
        }
    }

    private void RestoreWindow()
    {
        RestoreAndBringToForeground();
    }

    private void OnTogglePauseClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.TogglePause();
    }

    private void OnExportLogsClicked(object sender, RoutedEventArgs e)
    {
        ExportLogsToFile(null);
    }

    private void OnExportSelectedLogsClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count == 0) return;
        ExportLogsToFile(selected);
    }

    private void ExportLogsToFile(IEnumerable<TranslationLogEntry>? entries)
    {
        try
        {
            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export Chat Logs",
                Filter = "Text Documents (*.txt)|*.txt|All Files (*.*)|*.*",
                DefaultExt = ".txt",
                FileName = $"Helldivers_Chat_Logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            };

            if (sfd.ShowDialog(this) == true)
            {
                string text = _viewModel.GenerateLogsExportText(entries);
                System.IO.File.WriteAllText(sfd.FileName, text, System.Text.Encoding.UTF8);
                MessageBox.Show(this, LocalizationService.Instance.Format("Msg_LogsExportSuccess", sfd.FileName), LocalizationService.Instance.GetString("Msg_LogsExportTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            BabelLog.Error("MainWindow", "Failed to export chat logs", ex);
            MessageBox.Show(this, LocalizationService.Instance.Format("Msg_LogsExportError", ex.Message), LocalizationService.Instance.GetString("Msg_LogsExportErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnClearLogsClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearHistory();
    }

    private void OnClearSearchClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearLogSearch();
        LogSearchTextBox.Focus();
    }

    private void LogSearchTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _viewModel.ClearLogSearch();
            e.Handled = true;
        }
    }

    private void HistoryDataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is DataGridRow { Item: TranslationLogEntry entry })
        {
            OpenMessageDetails(entry);
        }
    }

    private void HistoryDataGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && HistoryDataGrid.SelectedItem is TranslationLogEntry entry)
        {
            OpenMessageDetails(entry);
            e.Handled = true;
        }
    }

    private void OnViewDetailsClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            OpenMessageDetails(selected[0]);
        }
    }

    private void OpenMessageDetails(TranslationLogEntry entry)
    {
        var dialog = new Views.LogEntryDetailsDialog(entry)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    private void HistoryDataGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not DataGridRow)
        {
            dep = VisualTreeHelper.GetParent(dep);
        }

        if (dep is DataGridRow row)
        {
            if (!row.IsSelected)
            {
                HistoryDataGrid.SelectedItem = row.Item;
            }
        }
    }

    private void HistoryDataGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not DataGridRow)
        {
            if (dep is System.Windows.Controls.Primitives.DataGridColumnHeader)
            {
                e.Handled = true;
                return;
            }
            dep = VisualTreeHelper.GetParent(dep);
        }

        if (HistoryDataGrid.SelectedItems.Count == 0)
        {
            e.Handled = true;
        }
    }

    private List<TranslationLogEntry> GetSelectedOrCurrentLogEntries()
    {
        var selectedSet = HistoryDataGrid.SelectedItems.OfType<TranslationLogEntry>().ToHashSet();
        if (selectedSet.Count == 0 && HistoryDataGrid.SelectedItem is TranslationLogEntry current)
        {
            selectedSet.Add(current);
        }

        if (selectedSet.Count == 0)
        {
            return new List<TranslationLogEntry>();
        }

        var ordered = new List<TranslationLogEntry>();
        foreach (var item in HistoryDataGrid.Items)
        {
            if (item is TranslationLogEntry entry && selectedSet.Contains(entry))
            {
                ordered.Add(entry);
            }
        }

        return ordered.Count > 0 ? ordered : selectedSet.ToList();
    }

    private void OnCopyRowClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ApplicationCommands.Copy.CanExecute(null, HistoryDataGrid))
            {
                ApplicationCommands.Copy.Execute(null, HistoryDataGrid);
                return;
            }
        }
        catch (Exception ex)
        {
            BabelLog.Warn("MainWindow", $"Native DataGrid copy failed, falling back to manual copy: {ex.Message}");
        }

        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            SafeSetClipboardText(LogClipboardFormatter.FormatTabSeparatedRows(selected));
        }
    }

    private void OnCopyFormattedLineClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            SafeSetClipboardText(LogClipboardFormatter.FormatSingleLines(selected));
        }
    }

    private void OnCopyPlayerNameClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            SafeSetClipboardText(LogClipboardFormatter.FormatPlayerNames(selected));
        }
    }

    private void OnCopyOriginalMessageClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            SafeSetClipboardText(LogClipboardFormatter.FormatOriginalMessages(selected));
        }
    }

    private void OnCopyTranslatedMessageClicked(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedOrCurrentLogEntries();
        if (selected.Count > 0)
        {
            SafeSetClipboardText(LogClipboardFormatter.FormatTranslatedMessages(selected));
        }
    }

    internal static void SafeSetClipboardText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        for (int i = 0; i < 3; i++)
        {
            try
            {
                Clipboard.SetText(text);
                return;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                System.Threading.Thread.Sleep(25);
            }
            catch (Exception ex)
            {
                BabelLog.Warn("MainWindow", $"Failed to set clipboard text: {ex.Message}");
                break;
            }
        }
    }

    private async void OnClearLogsMemoryClicked(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            this,
            LocalizationService.Instance.GetString("Msg_ClearPersistentConfirm"),
            LocalizationService.Instance.GetString("Msg_ClearLogsMemoryTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            await _viewModel.ClearPersistentLogsAsync();
            MessageBox.Show(this, LocalizationService.Instance.GetString("Msg_ClearPersistentSuccess"), LocalizationService.Instance.GetString("Msg_ClearLogsMemoryTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public void FlushPendingLogs()
    {
        try
        {
            Task.Run(async () => await _viewModel.FlushPersistentLogsAsync().ConfigureAwait(false))
                .Wait(TimeSpan.FromSeconds(3));
        }
        catch (Exception ex)
        {
            BabelLog.Error("MainWindow", "Failed to flush pending persistent logs during shutdown", ex);
        }
    }

    private async void OnTestSendMacroClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int slotId)
        {
            await _viewModel.TestSendMacroAsync(slotId);
        }
    }

    private async void OnTestSendWelcomeMessageClicked(object sender, RoutedEventArgs e)
    {
        await _viewModel.TestSendWelcomeMessageAsync();
    }

    private void OnImportQuickChatClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import Quick Chat Messages",
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                DefaultExt = ".json"
            };

            if (ofd.ShowDialog(this) == true)
            {
                string json = System.IO.File.ReadAllText(ofd.FileName, System.Text.Encoding.UTF8);
                int count = _viewModel.ImportQuickChatMessagesJson(json);
                _hotkeyService?.RegisterMacroHotkeys(_viewModel.Config.QuickChatMacros);

                ToastNotificationService.Show("Quick Chat", LocalizationService.Instance.Format("Toast_QcImported", count), ToastType.Success);
                MessageBox.Show(
                    this,
                    LocalizationService.Instance.Format("Msg_QcImportSuccess", count),
                    LocalizationService.Instance.GetString("Msg_QcImportTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            BabelLog.Error("MainWindow", "Failed to import quick chat messages", ex);
            MessageBox.Show(
                this,
                LocalizationService.Instance.Format("Msg_QcImportError", ex.Message),
                LocalizationService.Instance.GetString("Msg_QcImportTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnExportQuickChatClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Title = LocalizationService.Instance.GetString("Msg_QcExportTitle"),
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                DefaultExt = ".json",
                FileName = $"QuickChat_Messages_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (sfd.ShowDialog(this) == true)
            {
                string json = _viewModel.ExportQuickChatMessagesJson();
                System.IO.File.WriteAllText(sfd.FileName, json, System.Text.Encoding.UTF8);

                ToastNotificationService.Show("Quick Chat", LocalizationService.Instance.GetString("Toast_QcExported"), ToastType.Success);
                MessageBox.Show(
                    this,
                    LocalizationService.Instance.Format("Msg_QcExportSuccess", sfd.FileName),
                    LocalizationService.Instance.GetString("Msg_QcExportTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            BabelLog.Error("MainWindow", "Failed to export quick chat messages", ex);
            MessageBox.Show(
                this,
                LocalizationService.Instance.Format("Msg_QcExportError", ex.Message),
                LocalizationService.Instance.GetString("Msg_QcExportTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnTestQuickChatOverlayClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.ToggleQuickChatOverlay();
    }

    private void OnTestRadialDialerOverlayClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.ToggleRadialDialerOverlay();
    }

    private readonly List<string> _editorNavStack = new();

    private QuickChatLayer CurrentEditorLayer
    {
        get
        {
            if (_editorNavStack.Count == 0)
            {
                var root = _viewModel.QuickChatLayers.FirstOrDefault(l => l.IsRoot) ?? BabelConfig.EnsureRootLayerMigrated(_viewModel.QuickChatLayers.ToList());
                _editorNavStack.Add(root.Id);
                return root;
            }
            string currentId = _editorNavStack[^1];
            return _viewModel.QuickChatLayers.FirstOrDefault(l => l.Id == currentId)
                ?? _viewModel.QuickChatLayers.FirstOrDefault(l => l.IsRoot)
                ?? _viewModel.QuickChatLayers.FirstOrDefault()
                ?? QuickChatLayer.CreateRootLayer();
        }
    }

    private void UpdateEditorLayerDisplay()
    {
        var current = CurrentEditorLayer;

        if (EditorBackButton != null)
        {
            bool showBack = _editorNavStack.Count > 1 && !current.IsRoot;
            EditorBackButton.Visibility = showBack ? Visibility.Visible : Visibility.Collapsed;
            EditorBackButton.IsEnabled = showBack;
        }

        if (EditorBreadcrumbText != null)
        {
            var segments = new List<string>();
            foreach (var id in _editorNavStack)
            {
                var layer = _viewModel.QuickChatLayers.FirstOrDefault(l => l.Id == id);
                if (layer != null)
                {
                    segments.Add(layer.Name);
                }
            }
            if (segments.Count == 0) segments.Add(current.Name);
            EditorBreadcrumbText.Text = string.Join("  ›  ", segments);

            try
            {
                if (ColorHelper.TryParseHex(current.Color, out byte r, out byte g, out byte b))
                {
                    EditorBreadcrumbText.Foreground = new SolidColorBrush(Color.FromRgb(r, g, b));
                }
            }
            catch { }
        }

        if (MainRadialDialer != null)
        {
            MainRadialDialer.Layer = current;
            MainRadialDialer.CenterTitleText = current.Name;
            MainRadialDialer.CenterInstructionText = "Click slice to edit\nDrag to swap";
            MainRadialDialer.LayerLookup = id => _viewModel.QuickChatLayers.FirstOrDefault(l => l.Id == id);
            MainRadialDialer.AllLayersProvider = () => _viewModel.QuickChatLayers;
            MainRadialDialer.Redraw();
        }
    }

    private void OnEditorBackClicked(object sender, RoutedEventArgs e)
    {
        if (_editorNavStack.Count > 1)
        {
            _editorNavStack.RemoveAt(_editorNavStack.Count - 1);
            UpdateEditorLayerDisplay();
        }
    }

    private void OnViewModelPresetLoaded(object? sender, EventArgs e)
    {
        _editorNavStack.Clear();
        UpdateEditorLayerDisplay();
    }

    private void OnManagePresetsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new PresetManagementDialog(_viewModel.QuickChatPresets, _viewModel.SelectedPreset?.Id, _viewModel.DefaultPreset?.Id)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            _viewModel.ApplyPresets(dlg.ResultPresets, dlg.SelectedPresetId, dlg.DefaultPresetId);
        }
    }

    private void OnManageLayersClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new LayerManagementDialog(_viewModel.QuickChatLayers)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            var resultLayers = dlg.ResultLayers;

            // Ensure root layer exists
            BabelConfig.EnsureRootLayerMigrated(resultLayers);

            var deletedLayerIds = _viewModel.QuickChatLayers
                .Where(oldLayer => resultLayers.All(r => r.Id != oldLayer.Id))
                .Select(oldLayer => oldLayer.Id)
                .ToHashSet();

            if (deletedLayerIds.Count > 0)
            {
                foreach (var layer in resultLayers)
                {
                    foreach (var slice in layer.Slices)
                    {
                        if (slice.SlotType == RadialSlotType.Layer && slice.TargetLayerId != null && deletedLayerIds.Contains(slice.TargetLayerId))
                        {
                            slice.Clear();
                        }
                    }
                }
            }

            // Synchronize updated names/colors for all layer slices
            var layerMap = resultLayers.ToDictionary(l => l.Id);
            foreach (var layer in resultLayers)
            {
                foreach (var slice in layer.Slices)
                {
                    if (slice.SlotType == RadialSlotType.Layer && slice.TargetLayerId != null && layerMap.TryGetValue(slice.TargetLayerId, out var targetLayer))
                    {
                        slice.TargetLayerName = targetLayer.Name;
                        slice.TargetLayerColor = targetLayer.Color;
                    }
                }
            }

            _viewModel.QuickChatLayers.Clear();
            foreach (var layer in resultLayers)
            {
                _viewModel.QuickChatLayers.Add(layer);
            }

            _editorNavStack.RemoveAll(id => deletedLayerIds.Contains(id));
            if (_editorNavStack.Count == 0 || !_viewModel.QuickChatLayers.Any(l => l.Id == _editorNavStack[0]))
            {
                _editorNavStack.Clear();
                var root = _viewModel.QuickChatLayers.FirstOrDefault(l => l.IsRoot) ?? _viewModel.QuickChatLayers.FirstOrDefault();
                if (root != null) _editorNavStack.Add(root.Id);
            }

            _viewModel.SaveConfig();
            UpdateEditorLayerDisplay();
        }
    }

    private void OnSliceClicked(RadialSlice slice)
    {
        var current = CurrentEditorLayer;
        int depth = _editorNavStack.Count;
        var ancestorIds = _editorNavStack.Take(_editorNavStack.Count - 1).ToList();

        var dlg = new SliceEditDialog(
            slice,
            depth,
            current,
            _viewModel.QuickChatLayers,
            ancestorIds,
            _viewModel.Config.GetRadialSliceShortcut(slice.Direction))
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            if (dlg.NewlyCreatedLayer != null)
            {
                _viewModel.QuickChatLayers.Add(dlg.NewlyCreatedLayer);
            }

            if (dlg.ResultSlotType == RadialSlotType.Empty)
            {
                slice.Clear();
            }
            else if (dlg.ResultSlotType == RadialSlotType.Layer)
            {
                slice.SetLayer(dlg.TargetLayerId!, dlg.TargetLayerName!, dlg.TargetLayerColor);
            }
            else if (dlg.ResultSlotType == RadialSlotType.Message)
            {
                slice.SetMessage(dlg.MessageText, dlg.SliceName, dlg.DoNotTranslate);
            }

            _viewModel.SaveConfig();

            if (dlg.RequestNavigateIntoLayer && !string.IsNullOrWhiteSpace(slice.TargetLayerId))
            {
                if (!_editorNavStack.Contains(slice.TargetLayerId, StringComparer.OrdinalIgnoreCase))
                {
                    _editorNavStack.Add(slice.TargetLayerId);
                }
            }

            UpdateEditorLayerDisplay();
        }
    }

    private void OnSlicesSwapped(RadialSlice source, RadialSlice target)
    {
        _viewModel.SaveConfig();
        UpdateEditorLayerDisplay();
    }

    private void OnOpenLayerRequested(RadialSlice slice)
    {
        if (slice.SlotType == RadialSlotType.Layer && !string.IsNullOrWhiteSpace(slice.TargetLayerId))
        {
            var targetLayer = _viewModel.QuickChatLayers.FirstOrDefault(l => l.Id == slice.TargetLayerId);
            if (targetLayer != null && !_editorNavStack.Contains(targetLayer.Id, StringComparer.OrdinalIgnoreCase))
            {
                _editorNavStack.Add(targetLayer.Id);
                UpdateEditorLayerDisplay();
            }
        }
    }

    private void OnSlotModified()
    {
        _viewModel.SaveConfig();
        UpdateEditorLayerDisplay();
    }

    private void OnQuickChatMessageTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            string current = textBox.Text;
            string sanitized = QuickChatSanitizer.SanitizeInput(current);
            if (sanitized != current)
            {
                int caret = textBox.CaretIndex;
                int diff = current.Length - sanitized.Length;
                textBox.Text = sanitized;
                textBox.CaretIndex = Math.Clamp(caret - diff, 0, sanitized.Length);
            }
        }
    }

    private void OnGeminiPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!_isKeyVisible)
        {
            _viewModel.GeminiApiKey = GeminiPasswordBox.Password;
            GeminiPlainTextBox.Text = GeminiPasswordBox.Password;
        }
    }

    private void OnToggleShowApiKeyClicked(object sender, RoutedEventArgs e)
    {
        _isKeyVisible = !_isKeyVisible;
        if (_isKeyVisible)
        {
            GeminiPlainTextBox.Text = GeminiPasswordBox.Password;
            GeminiPasswordBox.Visibility = Visibility.Collapsed;
            GeminiPlainTextBox.Visibility = Visibility.Visible;
            BtnShowHideKey.Content = LocalizationService.Instance.GetString("Settings_Btn_Hide");
        }
        else
        {
            GeminiPasswordBox.Password = GeminiPlainTextBox.Text;
            GeminiPlainTextBox.Visibility = Visibility.Collapsed;
            GeminiPasswordBox.Visibility = Visibility.Visible;
            BtnShowHideKey.Content = LocalizationService.Instance.GetString("Settings_Btn_Show");
        }
    }

    private async void OnTestApiClicked(object sender, RoutedEventArgs e)
    {
        await _viewModel.TestApiConnectionAsync();
    }

    private void OnTestToastClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.ShowTestToast();
    }

    private void OnConfigureSliceShortcutsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new DialerSliceShortcutsDialog(_viewModel.Config.RadialDialerSliceShortcuts, _viewModel.RadialDialerShortcut)
        {
            Owner = this
        };

        if (dlg.ShowDialog() == true)
        {
            _viewModel.SetRadialDialerSliceShortcuts(dlg.SliceShortcuts);
        }
    }

    private void OnSelectToastPositionClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new Views.PositionSelectorDialog(
            LocalizationService.Instance.GetString("PosSelect_ConfigureToastTitle"),
            _viewModel.ToastPosition)
        {
            Owner = this,
            PreviewCallback = pos => _viewModel.TriggerToastPositionPreview(pos, _viewModel.TargetDisplay)
        };

        if (dialog.ShowDialog() == true)
        {
            _viewModel.ToastPosition = dialog.SelectedPosition;
        }
    }

    private void OnSelectQuickChatPositionClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new Views.PositionSelectorDialog(
            LocalizationService.Instance.GetString("PosSelect_ConfigureQuickChatTitle"),
            _viewModel.QuickChatOverlayPosition)
        {
            Owner = this,
            PreviewCallback = pos => _viewModel.TriggerQuickChatPositionPreview(pos, _viewModel.TargetDisplay)
        };

        if (dialog.ShowDialog() == true)
        {
            _viewModel.QuickChatOverlayPosition = dialog.SelectedPosition;
        }
    }

    private void OnOverlaySliderMouseDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.TriggerOverlayPreview();
    }

    private void OnResetDialerPresetsClicked(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            this,
            LocalizationService.Instance.GetString("Msg_ResetDialerPresetsConfirm"),
            LocalizationService.Instance.GetString("Msg_ResetDialerPresetsTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            _viewModel.ResetDialerPresetsToDefaults();
            ToastNotificationService.Show(
                LocalizationService.Instance.GetString("Toast_DialerPresetsResetTitle"),
                LocalizationService.Instance.GetString("Toast_DialerPresetsResetBody"),
                ToastType.Info);
        }
    }

    private void OnResetAllSettingsClicked(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            this,
            LocalizationService.Instance.GetString("Msg_ResetSettingsConfirm"),
            LocalizationService.Instance.GetString("Msg_ResetSettingsTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            _viewModel.ResetSettingsToDefaults();

            // Re-register default hotkeys
            _hotkeyService?.RegisterPauseHotkey(_viewModel.PauseHotkey);
            _hotkeyService?.RegisterToggleTranslationHotkey(_viewModel.ToggleTranslationHotkey);
            _hotkeyService?.RegisterToggleQuickChatHotkey(_viewModel.ToggleQuickChatHotkey);
            _hotkeyService?.RegisterQuickChatOverlayHotkey(_viewModel.QuickChatOverlayHotkey);

            // Synchronize API key UI
            GeminiPasswordBox.Password = _viewModel.GeminiApiKey;
            GeminiPlainTextBox.Text = _viewModel.GeminiApiKey;

            ToastNotificationService.Show(LocalizationService.Instance.GetString("Toast_SettingsResetTitle"), LocalizationService.Instance.GetString("Toast_SettingsResetBody"), ToastType.Info);
        }
    }

    private void OnSaveSettingsClicked(object sender, RoutedEventArgs e)
    {
        SaveWindowAndGridConfiguration();
        _viewModel.SaveConfig();

        // Update hotkey registration
        _hotkeyService?.RegisterPauseHotkey(_viewModel.PauseHotkey);
        _hotkeyService?.RegisterToggleTranslationHotkey(_viewModel.ToggleTranslationHotkey);
        _hotkeyService?.RegisterToggleQuickChatHotkey(_viewModel.ToggleQuickChatHotkey);
        _hotkeyService?.RegisterQuickChatOverlayHotkey(_viewModel.QuickChatOverlayHotkey);
        _hotkeyService?.RegisterMacroHotkeys(_viewModel.Config.QuickChatMacros);

        MessageBox.Show(this, LocalizationService.Instance.GetString("Msg_SettingsSaved"), "Babel", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RestoreWindowConfiguration()
    {
        // Restore window dimensions if valid
        if (_viewModel.Config.WindowWidth.HasValue && _viewModel.Config.WindowWidth.Value >= MinWidth)
        {
            Width = _viewModel.Config.WindowWidth.Value;
        }
        if (_viewModel.Config.WindowHeight.HasValue && _viewModel.Config.WindowHeight.Value >= MinHeight)
        {
            Height = _viewModel.Config.WindowHeight.Value;
        }

        // Restore window position with virtual screen bounds verification
        if (_viewModel.Config.WindowLeft.HasValue && _viewModel.Config.WindowTop.HasValue)
        {
            double savedLeft = _viewModel.Config.WindowLeft.Value;
            double savedTop = _viewModel.Config.WindowTop.Value;

            var virtualRect = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);

            var windowRect = new Rect(savedLeft, savedTop, Width, Height);
            var intersection = Rect.Intersect(virtualRect, windowRect);

            // Verify at least a 100x50 area of the window is visible on screen
            if (!intersection.IsEmpty && intersection.Width >= 100 && intersection.Height >= 50)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(savedLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100));
                Top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(savedTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 50));
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        if (_viewModel.Config.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void RestoreLogColumnWidths()
    {
        if (_viewModel.Config.LogColumnWidths == null || _viewModel.Config.LogColumnWidths.Count == 0)
        {
            return;
        }

        foreach (var col in HistoryDataGrid.Columns)
        {
            var header = col.Header?.ToString();
            if (!string.IsNullOrEmpty(header) &&
                _viewModel.Config.LogColumnWidths.TryGetValue(header, out double savedWidth))
            {
                if (savedWidth > 0)
                {
                    col.Width = new DataGridLength(savedWidth, DataGridLengthUnitType.Pixel);
                }
                else if (savedWidth < 0)
                {
                    col.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
                }
            }
        }
    }

    private void ScheduleLayoutSave()
    {
        if (!IsLoaded) return;
        _layoutSaveDebounceTimer.Stop();
        _layoutSaveDebounceTimer.Start();
    }

    public void SaveWindowAndGridConfiguration()
    {
        try
        {
            _layoutSaveDebounceTimer.Stop();

            if (WindowState == WindowState.Maximized)
            {
                _viewModel.Config.WindowMaximized = true;
                if (!RestoreBounds.IsEmpty)
                {
                    _viewModel.Config.WindowWidth = RestoreBounds.Width;
                    _viewModel.Config.WindowHeight = RestoreBounds.Height;
                    _viewModel.Config.WindowLeft = RestoreBounds.Left;
                    _viewModel.Config.WindowTop = RestoreBounds.Top;
                }
            }
            else if (WindowState == WindowState.Normal)
            {
                _viewModel.Config.WindowMaximized = false;
                _viewModel.Config.WindowWidth = ActualWidth > 0 ? ActualWidth : Width;
                _viewModel.Config.WindowHeight = ActualHeight > 0 ? ActualHeight : Height;
                _viewModel.Config.WindowLeft = Left;
                _viewModel.Config.WindowTop = Top;
            }
            else if (WindowState == WindowState.Minimized && !RestoreBounds.IsEmpty)
            {
                _viewModel.Config.WindowWidth = RestoreBounds.Width;
                _viewModel.Config.WindowHeight = RestoreBounds.Height;
                _viewModel.Config.WindowLeft = RestoreBounds.Left;
                _viewModel.Config.WindowTop = RestoreBounds.Top;
            }

            if (HistoryDataGrid != null)
            {
                _viewModel.Config.LogColumnWidths ??= new(StringComparer.OrdinalIgnoreCase);
                foreach (var col in HistoryDataGrid.Columns)
                {
                    var header = col.Header?.ToString();
                    if (string.IsNullOrEmpty(header)) continue;

                    if (col.Width.IsStar)
                    {
                        _viewModel.Config.LogColumnWidths[header] = -1;
                    }
                    else if (col.Width.IsAbsolute)
                    {
                        double width = col.ActualWidth > 0 ? col.ActualWidth : col.Width.Value;
                        if (width > 20)
                        {
                            _viewModel.Config.LogColumnWidths[header] = Math.Round(width, 1);
                        }
                    }
                }
            }

            _viewModel.SaveConfig();
        }
        catch (Exception ex)
        {
            BabelLog.Warn("MainWindow", $"Failed to save window and grid configuration: {ex.Message}");
        }
    }

    private void OnOpenLogsClicked(object sender, RoutedEventArgs e)
    {
        _viewModel.OpenLogsFolder();
    }

    private void OnAboutClicked(object sender, RoutedEventArgs e)
    {
        var aboutDialog = new AboutDialog
        {
            Owner = this
        };
        aboutDialog.ShowDialog();
    }

    private void OnGitHubLinkClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/difinim/helldivers1-babel",
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore if default browser cannot be opened
        }
    }
}