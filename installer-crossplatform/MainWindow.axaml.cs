using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CircleSetupCrossPlatform;

public partial class MainWindow : Window
{
    private int page;
    private bool chinese;

    public MainWindow()
    {
        InitializeComponent();
        PathBox.Text = DefaultPath();
        SetLanguage(false);
    }

    private static string DefaultPath() => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Circle")
        : OperatingSystem.IsMacOS()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Circle")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "circle");

    private void LanguageChanged(object? sender, SelectionChangedEventArgs e) { if (IsInitialized) SetLanguage(LanguageBox.SelectedIndex == 1); }

    private void SetLanguage(bool zh)
    {
        chinese = zh;
        TitleText.Text = zh ? "圆 安装程序" : "Circle Installer";
        WelcomeText.Text = zh ? "欢迎使用 Circle" : "Welcome to Circle";
        WelcomeSubText.Text = zh ? "简单、快速的系统编程语言。" : "A simple, fast systems programming language.";
        PathTitle.Text = zh ? "安装位置" : "Install location";
        PathCheck.Content = zh ? "将 Circle 添加到 PATH" : "Add Circle to PATH";
        ProgressTitle.Text = zh ? "正在安装 Circle" : "Installing Circle";
        FinishTitle.Text = zh ? "Circle 安装完成" : "Circle is installed";
        FinishSubText.Text = zh ? "打开新终端并运行 circle --help" : "Open a new terminal and run circle --help";
        CancelButton.Content = zh ? "取消" : "Cancel";
        BackButton.Content = zh ? "上一步" : "Back";
        ContinueButton.Content = page == 3 ? (zh ? "完成" : "Done") : (zh ? "继续" : "Continue");
    }

    private void ShowPage(int value)
    {
        page = value;
        WelcomePage.IsVisible = value == 0;
        PathPage.IsVisible = value == 1;
        ProgressPage.IsVisible = value == 2;
        FinishPage.IsVisible = value == 3;
        BackButton.IsEnabled = value == 1;
        CancelButton.IsEnabled = value < 3;
        SetLanguage(chinese);
    }

    private async void ContinueClicked(object? sender, RoutedEventArgs e)
    {
        if (page == 0) { ShowPage(1); return; }
        if (page == 1)
        {
            ShowPage(2);
            try { await InstallAsync(); ShowPage(3); }
            catch (Exception ex) { await MessageBoxAsync(ex.Message); ShowPage(1); }
            return;
        }
        if (page == 3) Close();
    }

    private void BackClicked(object? sender, RoutedEventArgs e) => ShowPage(0);
    private void CancelClicked(object? sender, RoutedEventArgs e) => Close();

    private async Task InstallAsync()
    {
        string target = Path.GetFullPath(PathBox.Text?.Trim() ?? DefaultPath());
        await Task.Run(() =>
        {
            Directory.CreateDirectory(target);
            Dispatcher.UIThread.Post(() => { InstallProgress.Value = 30; ProgressText.Text = chinese ? "准备文件…" : "Preparing files…"; });
            string destination = Path.Combine(target, "circle");
            if (OperatingSystem.IsWindows()) destination += ".exe";
            using Stream source = OpenPayload();
            using FileStream output = File.Create(destination);
            source.CopyTo(output);
            output.Flush(true);
            Dispatcher.UIThread.Post(() => { InstallProgress.Value = 75; ProgressText.Text = chinese ? "配置 PATH…" : "Updating PATH…"; });
            if (PathCheck.IsChecked == true)
            {
                string bin = OperatingSystem.IsWindows() ? target : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin");
                Directory.CreateDirectory(bin);
                string path = Environment.GetEnvironmentVariable("Path") ?? string.Empty;
                var parts = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Where(p => !string.Equals(p.TrimEnd(Path.DirectorySeparatorChar), bin.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)).ToList();
                if (!parts.Contains(bin, StringComparer.OrdinalIgnoreCase)) parts.Add(bin);
                Environment.SetEnvironmentVariable("Path", string.Join(Path.PathSeparator, parts));
            }
            Dispatcher.UIThread.Post(() => { InstallProgress.Value = 100; ProgressText.Text = chinese ? "安装完成" : "Installation complete"; });
        });
    }

    private static Stream OpenPayload()
    {
        var assembly = typeof(MainWindow).Assembly;
        string? name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("circle", StringComparison.OrdinalIgnoreCase));
        if (name is not null && assembly.GetManifestResourceStream(name) is Stream embedded) return embedded;
        string fallback = Path.Combine(AppContext.BaseDirectory, "circle");
        return File.OpenRead(fallback);
    }

    private async Task MessageBoxAsync(string message)
    {
        var dialog = new Window { Width = 420, Height = 180, Title = chinese ? "安装失败" : "Installation failed", Content = new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Avalonia.Thickness(24) } };
        await dialog.ShowDialog(this);
    }
}
