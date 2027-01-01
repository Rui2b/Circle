using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace CircleSetup;

public partial class MainWindow : Window
{
    private int page;
    private bool chinese;
    private readonly string defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Circle");

    public MainWindow()
    {
        InitializeComponent();
        PathBox.Text = defaultPath;
        SetLanguage(false);
    }

    private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        SetLanguage(LanguageBox.SelectedIndex == 1);
    }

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
        WelcomePage.Visibility = value == 0 ? Visibility.Visible : Visibility.Collapsed;
        PathPage.Visibility = value == 1 ? Visibility.Visible : Visibility.Collapsed;
        ProgressPage.Visibility = value == 2 ? Visibility.Visible : Visibility.Collapsed;
        FinishPage.Visibility = value == 3 ? Visibility.Visible : Visibility.Collapsed;
        BackButton.IsEnabled = value == 1;
        CancelButton.IsEnabled = value < 3;
        SetLanguage(chinese);
    }

    private async void ContinueButton_Click(object sender, RoutedEventArgs e)
    {
        if (page == 0) { ShowPage(1); return; }
        if (page == 1)
        {
            ShowPage(2);
            try { await InstallAsync(); ShowPage(3); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, chinese ? "安装失败" : "Installation failed", MessageBoxButton.OK, MessageBoxImage.Error);
                ShowPage(1);
            }
            return;
        }
        if (page == 3) Close();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => ShowPage(0);
    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    private async Task InstallAsync()
    {
        string target = Path.GetFullPath(PathBox.Text.Trim());
        await Task.Run(() =>
        {
            Directory.CreateDirectory(target);
            Dispatcher.Invoke(() => { InstallProgress.Value = 25; ProgressText.Text = chinese ? "准备文件…" : "Preparing files…"; });
            string temp = Path.Combine(target, "circle.new.exe");
            using Stream source = OpenPayload();
            using FileStream output = File.Create(temp);
            source.CopyTo(output);
            output.Flush(true);
            string destination = Path.Combine(target, "circle.exe");
            File.Move(temp, destination, true);
            Dispatcher.Invoke(() => { InstallProgress.Value = 75; ProgressText.Text = chinese ? "配置 PATH…" : "Updating PATH…"; });
            if (PathCheck.IsChecked == true)
            {
                string path = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? string.Empty;
                var parts = path.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(p => !string.Equals(p.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();
                parts.Add(target);
                Environment.SetEnvironmentVariable("Path", string.Join(';', parts), EnvironmentVariableTarget.User);
            }
            Dispatcher.Invoke(() => { InstallProgress.Value = 100; ProgressText.Text = chinese ? "安装完成" : "Installation complete"; });
        });
    }

    private static Stream OpenPayload()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        string? name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("circle.exe", StringComparison.OrdinalIgnoreCase));
        if (name is not null && assembly.GetManifestResourceStream(name) is Stream embedded) return embedded;
        string fallback = Path.Combine(AppContext.BaseDirectory, "machine", "circle.exe");
        return File.OpenRead(fallback);
    }
}
