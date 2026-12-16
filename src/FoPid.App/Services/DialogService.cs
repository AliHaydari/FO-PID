using FoPid.App.Localization;
using FoPid.Core.Model;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace FoPid.App.Services;

public sealed class DialogService(ILocalizer loc) : IDialogService
{
    private XamlRoot? _xamlRoot;

    public void SetXamlRoot(XamlRoot xamlRoot) => _xamlRoot = xamlRoot;

    public async Task<bool> ShowConfirmationAsync(
        string title,
        string body,
        string confirmLabel,
        string closeLabel)
    {
        var dialog = CreateDialog(title, confirmLabel, closeLabel);
        dialog.Content = new TextBlock { Text = body, TextWrapping = TextWrapping.WrapWholeWords };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public async Task<bool> ShowRemediationAsync(RemediationDialogRequest request)
    {
        var dialog = CreateDialog(request.Title, request.ConfirmLabel, request.CloseLabel);
        dialog.Content = BuildRemediationContent(request);

        if (request.Option.Risk == RemediationRisk.High)
        {
            dialog.DefaultButton = ContentDialogButton.Close;
            dialog.IsPrimaryButtonEnabled = false;
            _ = EnablePrimaryAfterDelayAsync(dialog);
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public async Task ShowMessageAsync(string title, string body, string closeLabel)
    {
        var dialog = CreateDialog(title, primary: null, closeLabel);
        dialog.Content = new TextBlock { Text = body, TextWrapping = TextWrapping.WrapWholeWords };
        await dialog.ShowAsync();
    }

    public async Task ShowExceptionAsync(string title, string message, string copyLabel, string closeLabel)
    {
        var dialog = CreateDialog(title, primary: null, closeLabel);
        var messageBlock = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            MaxHeight = 320,
        };

        var copyButton = new Button
        {
            Content = copyLabel,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        copyButton.Click += (_, _) => CopyToClipboard(message);

        dialog.Content = new StackPanel
        {
            Spacing = 12,
            Children = { messageBlock, copyButton },
        };

        await dialog.ShowAsync();
    }

    public async Task<string?> PromptTextAsync(
        string title,
        string body,
        string defaultText,
        string confirmLabel,
        string closeLabel)
    {
        var dialog = CreateDialog(title, confirmLabel, closeLabel);
        var textBox = new TextBox
        {
            Text = defaultText,
            PlaceholderText = defaultText,
            SelectionStart = 0,
            SelectionLength = defaultText.Length,
        };

        dialog.Content = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = body, TextWrapping = TextWrapping.WrapWholeWords },
                textBox,
            },
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? textBox.Text.Trim() : null;
    }

    public async Task<string?> PickProjectFolderAsync()
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(App.MainWindow!.AppWindow.Id);
        return (await picker.PickSingleFolderAsync())?.Path;
    }

    public async Task<bool> PreviewImportAsync(ProjectProfile draft, int skipped, IReadOnlySet<string> existingNames)
    {
        var dialog = CreateDialog(loc["Import.Title"], loc["Import.Save"], loc["Dialog.Cancel"]);
        dialog.FlowDirection = loc.FlowDirection;
        var name = new TextBox { Header = loc["Profile.NamePrompt"], Text = draft.Name };
        var duplicate = new TextBlock { Text = loc["Import.Duplicate"], TextWrapping = TextWrapping.Wrap };
        var list = new StackPanel();
        var choices = new List<CheckBox>();
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
        void Refresh()
        {
            var count = choices.Count(c => c.IsChecked == true);
            var taken = existingNames.Contains(name.Text.Trim());
            duplicate.Visibility = taken ? Visibility.Visible : Visibility.Collapsed;
            dialog.IsPrimaryButtonEnabled = count > 0 && !taken && !string.IsNullOrWhiteSpace(name.Text);
            summary.Text = loc.Format("Import.Summary", count, choices.Count);
        }

        foreach (var port in draft.Ports)
        {
            var label = $"{port} · {port.ServiceName}";
            var choice = new CheckBox
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                IsChecked = true,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            AutomationProperties.SetName(choice, label);
            choice.Click += (_, _) => Refresh();
            list.Children.Add(choice);
            choices.Add(choice);
        }

        name.TextChanged += (_, _) => Refresh();
        Refresh();
        var panel = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                name, duplicate, summary,
                new ScrollViewer { Content = list, MaxHeight = 280 },
                new TextBlock { Text = loc["Import.Hint"], TextWrapping = TextWrapping.Wrap }
            }
        };
        if (skipped > 0)
            panel.Children.Add(new TextBlock { Text = loc.Format("Import.Skipped", skipped), TextWrapping = TextWrapping.Wrap });
        dialog.Content = panel;
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return false;

        draft.Name = name.Text.Trim();
        draft.Ports = draft.Ports.Where((_, i) => choices[i].IsChecked == true).ToList();
        return true;
    }

    public async Task<bool> ConfigureProjectHealthAsync(ProjectProfile draft)
    {
        var dialog = CreateDialog(draft.Name, loc["Health.Save"], loc["Dialog.Cancel"]);
        dialog.FlowDirection = loc.FlowDirection;
        var rows = new StackPanel { Spacing = 12 };
        rows.Children.Add(new TextBlock { Text = loc["Health.Hint"], TextWrapping = TextWrapping.Wrap });
        var options = Enum.GetValues<PortExpectation>();
        void ValidatePaths() => dialog.IsPrimaryButtonEnabled = draft.Ports.All(p =>
            !HttpHealthCheck.Enabled(p) || HttpHealthCheck.ValidPath(p.HttpHealthPath.Trim()));

        foreach (var port in draft.Ports)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = port.ToString(), FlowDirection = FlowDirection.LeftToRight,
                VerticalAlignment = VerticalAlignment.Center
            });

            var name = new TextBox { Text = port.ServiceName, PlaceholderText = loc["Health.Service"] };
            AutomationProperties.SetName(name, $"{port} · {loc["Health.Service"]}");
            name.TextChanged += (_, _) => port.ServiceName = name.Text.Trim();
            Grid.SetColumn(name, 1);
            row.Children.Add(name);

            var expectation = new ComboBox
            {
                ItemsSource = options.Select(option => loc[$"Health.{option}"]).ToArray(),
                SelectedIndex = Array.IndexOf(options, port.Expectation),
                MinWidth = 136
            };
            AutomationProperties.SetName(expectation, $"{port} · {loc["Health.Expectation"]}");
            var details = new StackPanel
            {
                Spacing = 4,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = port.Expectation == PortExpectation.Listening ? Visibility.Visible : Visibility.Collapsed
            };
            var process = new TextBox
            {
                Header = loc["Health.ExpectedProcess"],
                PlaceholderText = "Orders.Api.dll",
                Text = port.ExpectedProcess ?? string.Empty
            };
            AutomationProperties.SetName(process, $"{port} · {loc["Health.ExpectedProcess"]}");
            process.TextChanged += (_, _) => port.ExpectedProcess = process.Text.Trim();
            details.Children.Add(process);
            if (port.Protocol == PortProtocol.Tcp)
                details.Children.Add(BuildHttpHealthFields(port, ValidatePaths));
            expectation.SelectionChanged += (_, _) =>
            {
                if (expectation.SelectedIndex >= 0)
                {
                    port.Expectation = options[expectation.SelectedIndex];
                    details.Visibility = port.Expectation == PortExpectation.Listening ? Visibility.Visible : Visibility.Collapsed;
                    ValidatePaths();
                }
            };
            Grid.SetColumn(expectation, 2);
            row.Children.Add(expectation);
            Grid.SetRow(details, 1);
            Grid.SetColumn(details, 1);
            Grid.SetColumnSpan(details, 2);
            row.Children.Add(details);
            rows.Children.Add(row);
        }

        ValidatePaths();
        dialog.Content = new ScrollViewer { Content = rows, MaxHeight = 380 };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private StackPanel BuildHttpHealthFields(ProfilePort port, Action validate)
    {
        var path = new TextBox
        {
            Text = port.HttpHealthPath ?? "",
            PlaceholderText = "/health",
            FlowDirection = FlowDirection.LeftToRight
        };
        AutomationProperties.SetName(path, $"{port} · {loc["HttpHealth.Path"]}");
        var https = new CheckBox { Content = "HTTPS", IsChecked = port.HttpHealthUseHttps, MinWidth = 0 };
        AutomationProperties.SetName(https, $"{port} · HTTPS");
        https.Click += (_, _) => port.HttpHealthUseHttps = https.IsChecked == true;
        var inputs = new Grid { ColumnSpacing = 8 };
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(https, 1);
        inputs.Children.Add(path);
        inputs.Children.Add(https);

        var error = new TextBlock { Text = loc["HttpHealth.InvalidPath"], TextWrapping = TextWrapping.Wrap };
        void ShowValidation() =>
            error.Visibility = path.Text.Trim().Length > 0 && !HttpHealthCheck.ValidPath(path.Text.Trim())
                ? Visibility.Visible : Visibility.Collapsed;
        ShowValidation();
        path.TextChanged += (_, _) =>
        {
            port.HttpHealthPath = path.Text.Trim();
            ShowValidation();
            validate();
        };
        return new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = loc["HttpHealth.Path"], TextWrapping = TextWrapping.Wrap },
                inputs, error
            }
        };
    }

    private ContentDialog CreateDialog(string title, string? primary, string close)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            PrimaryButtonText = primary,
            CloseButtonText = close,
            XamlRoot = RequireXamlRoot(),
        };

        if (primary is null)
            dialog.PrimaryButtonText = null;

        return dialog;
    }

    private UIElement BuildRemediationContent(RemediationDialogRequest request)
    {
        var root = new StackPanel { Spacing = 12 };

        root.Children.Add(new TextBlock
        {
            Text = request.Body,
            TextWrapping = TextWrapping.WrapWholeWords,
        });

        if (request.ShowProtectedWarning && !string.IsNullOrEmpty(request.ProtectedWarningText))
        {
            root.Children.Add(new TextBlock
            {
                Text = request.ProtectedWarningText,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red),
                TextWrapping = TextWrapping.WrapWholeWords,
            });
        }

        if (!string.IsNullOrEmpty(request.HighRiskText))
        {
            root.Children.Add(new TextBlock
            {
                Text = request.HighRiskText,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.OrangeRed),
                TextWrapping = TextWrapping.WrapWholeWords,
            });
        }

        if (request.Option.EquivalentCommands.Count > 0)
        {
            var commandsText = string.Join(Environment.NewLine, request.Option.EquivalentCommands);
            var commandsBlock = new TextBlock
            {
                Text = commandsText,
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
                FlowDirection = FlowDirection.LeftToRight,
                IsTextSelectionEnabled = true,
                TextWrapping = TextWrapping.Wrap,
            };

            var expander = new Expander
            {
                Header = request.CommandsHeader,
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        commandsBlock,
                        new Button
                        {
                            Content = request.CopyLabel,
                            HorizontalAlignment = HorizontalAlignment.Left,
                        },
                    },
                },
            };

            if (expander.Content is StackPanel panel && panel.Children[1] is Button copyButton)
            {
                copyButton.Click += (_, _) => CopyToClipboard(commandsText);
            }

            root.Children.Add(expander);
        }

        return root;
    }

    private static void CopyToClipboard(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
    }

    private async Task EnablePrimaryAfterDelayAsync(ContentDialog dialog)
    {
        await Task.Delay(1000);
        var dispatcher = dialog.DispatcherQueue ?? DispatcherQueue.GetForCurrentThread();
        dispatcher?.TryEnqueue(() => dialog.IsPrimaryButtonEnabled = true);
    }

    private XamlRoot RequireXamlRoot() =>
        _xamlRoot ?? throw new InvalidOperationException("DialogService.XamlRoot has not been set.");
}
