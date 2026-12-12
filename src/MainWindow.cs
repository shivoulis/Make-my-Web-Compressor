// Main window: drop or add videos and images, choose how small to make them, and compress them one
// after another. Originals are never changed; each result is saved as "name (compressed).ext".

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MakeMyWebCompressor {

class Item {
    public string Source;
    public bool Video;
    public long Size;
    public string State = "waiting";    // waiting, working, done, kept, failed, stopped
    public int Percent = -1;            // video progress while working
    public string Target;               // file being written while working
    public string Output;               // the compressed file, when done
    public long OutSize;
    public string Error;
    public Button Row;
    public TextBlock Status, Badge;
    public ProgressBar Bar;
}

class MainWindow : Window {
    const string Xaml = @"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Margin='14' Background='{StaticResource Bg}' CornerRadius='16' BorderBrush='{StaticResource Line}' BorderThickness='1' AllowDrop='True'>
  <Border.Effect><DropShadowEffect BlurRadius='26' ShadowDepth='4' Opacity='0.45'/></Border.Effect>
  <Grid>
    <StackPanel>
      <Grid x:Name='TitleBar' Height='54' Background='Transparent'>
        <StackPanel Orientation='Horizontal' Margin='20,0,0,0' VerticalAlignment='Center' IsHitTestVisible='False'>
          <Grid Width='20' Height='20'>
            <Rectangle Stroke='{StaticResource Text}' StrokeThickness='2' RadiusX='5' RadiusY='5'/>
            <Path Data='M6,10 L14,10' Stroke='{StaticResource Text}' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>
            <Path Data='M6.8,4.4 L10,7 L13.2,4.4 M6.8,15.6 L10,13 L13.2,15.6' Stroke='{StaticResource Accent}' StrokeThickness='1.8'
                  StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
          </Grid>
          <TextBlock Text='Make my Web' FontWeight='SemiBold' FontSize='14' Margin='10,0,0,0' VerticalAlignment='Center'/>
          <TextBlock Text=' Compressor' FontSize='14' Foreground='{StaticResource Muted}' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,0,10,0'>
          <Button x:Name='BtnSettings' Style='{StaticResource IconButton}' Content='&#xE713;' ToolTip='Settings' AutomationProperties.Name='Settings'/>
          <Button x:Name='BtnMin' Style='{StaticResource IconButton}' Content='&#xE921;' FontSize='10' ToolTip='Minimize' AutomationProperties.Name='Minimize'/>
          <Button x:Name='BtnClose' Style='{StaticResource IconButton}' Content='&#xE8BB;' FontSize='10' ToolTip='Close' AutomationProperties.Name='Close'/>
        </StackPanel>
      </Grid>

      <Border x:Name='UpdateBanner' Visibility='Collapsed' Margin='20,0,20,16' Background='#1B2335' BorderBrush='#2D3B5C' BorderThickness='1' CornerRadius='11' Padding='14,10'>
        <StackPanel>
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition/>
              <ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <TextBlock Style='{StaticResource Icon}' Text='&#xE896;' Foreground='#7EA6FF' Margin='0,0,12,0'/>
            <StackPanel Grid.Column='1' VerticalAlignment='Center'>
              <TextBlock x:Name='UpdateTitle' FontWeight='SemiBold' FontSize='13'/>
              <TextBlock x:Name='UpdateSub' FontSize='11.5' Foreground='{StaticResource Muted}'/>
            </StackPanel>
            <StackPanel Grid.Column='2' Orientation='Horizontal' VerticalAlignment='Center'>
              <Button x:Name='BtnWhatsNew' Style='{StaticResource LinkButton}' Content='What&apos;s new' Margin='0,0,4,0'/>
              <Button x:Name='BtnUpdate' Style='{StaticResource PrimaryButton}' Height='32' Width='84' FontSize='13' Content='Update' AutomationProperties.Name='Update now'/>
            </StackPanel>
          </Grid>
          <ProgressBar x:Name='UpdateBar' Margin='0,10,0,0' Maximum='100' Visibility='Collapsed'/>
        </StackPanel>
      </Border>

      <StackPanel Margin='20,0,20,20'>
        <Grid Height='92'>
          <Rectangle x:Name='DropRect' RadiusX='12' RadiusY='12' Fill='{StaticResource Card}' Stroke='{StaticResource DashLine}'
                     StrokeThickness='1.5' StrokeDashArray='5 4'/>
          <StackPanel VerticalAlignment='Center' HorizontalAlignment='Center'>
            <StackPanel Orientation='Horizontal' HorizontalAlignment='Center'>
              <TextBlock Style='{StaticResource Icon}' Text='&#xE898;' FontSize='18' Foreground='{StaticResource Accent}' Margin='0,0,10,0'/>
              <TextBlock Text='Drop videos and images here' FontSize='14' FontWeight='SemiBold' VerticalAlignment='Center'/>
            </StackPanel>
            <StackPanel Orientation='Horizontal' HorizontalAlignment='Center' Margin='0,6,0,0'>
              <Button x:Name='BtnAddFiles' Style='{StaticResource LinkButton}' Content='Add files'/>
              <TextBlock Text='&#x00B7;' Foreground='{StaticResource Muted}' VerticalAlignment='Center' Margin='2,0'/>
              <Button x:Name='BtnAddFolder' Style='{StaticResource LinkButton}' Content='Add a folder'/>
            </StackPanel>
          </StackPanel>
        </Grid>

        <Grid Margin='0,18,0,0'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition/>
            <ColumnDefinition Width='12'/>
            <ColumnDefinition/>
          </Grid.ColumnDefinitions>

          <StackPanel>
            <TextBlock Text='VIDEOS' Style='{StaticResource Caption}'/>
            <Border Background='{StaticResource Card}' CornerRadius='12' Padding='14,10,14,4' Margin='0,8,0,0'>
              <StackPanel>
                <TextBlock Text='Quality' FontSize='12' Foreground='{StaticResource Muted}'/>
                <Border HorizontalAlignment='Left' Background='{StaticResource Card2}' CornerRadius='9' Padding='3' Margin='0,5,0,10'>
                  <StackPanel Orientation='Horizontal'>
                    <RadioButton x:Name='Vq_high' GroupName='vq' Style='{StaticResource Pill}' Content='High quality'
                                 ToolTip='Visually lossless (H.264 CRF 18). Best for screen recordings you will keep or edit.'/>
                    <RadioButton x:Name='Vq_small' GroupName='vq' Style='{StaticResource Pill}' Content='Small'
                                 ToolTip='Good quality and much smaller (CRF 24). Recommended.'/>
                    <RadioButton x:Name='Vq_smallest' GroupName='vq' Style='{StaticResource Pill}' Content='Smallest'
                                 ToolTip='The smallest files (CRF 28). Fine for sharing and websites.'/>
                  </StackPanel>
                </Border>
                <TextBlock Text='Size' FontSize='12' Foreground='{StaticResource Muted}'/>
                <Border HorizontalAlignment='Left' Background='{StaticResource Card2}' CornerRadius='9' Padding='3' Margin='0,5,0,4'>
                  <StackPanel Orientation='Horizontal'>
                    <RadioButton x:Name='Vs_0' GroupName='vs' Style='{StaticResource Pill}' Content='Original' ToolTip='Keep the picture size'/>
                    <RadioButton x:Name='Vs_1080' GroupName='vs' Style='{StaticResource Pill}' Content='1080p' ToolTip='Shrink videos bigger than 1080p (Full HD)'/>
                    <RadioButton x:Name='Vs_720' GroupName='vs' Style='{StaticResource Pill}' Content='720p' ToolTip='Shrink videos bigger than 720p (HD)'/>
                    <RadioButton x:Name='Vs_480' GroupName='vs' Style='{StaticResource Pill}' Content='480p' ToolTip='Shrink videos bigger than 480p'/>
                  </StackPanel>
                </Border>
                <CheckBox x:Name='ChkMute' Style='{StaticResource Switch}' AutomationProperties.Name='Remove sound'>
                  <StackPanel Margin='0,4'>
                    <TextBlock Text='Remove sound'/>
                    <TextBlock Text='For silent background videos on websites' FontSize='11.5' Foreground='{StaticResource Muted}'/>
                  </StackPanel>
                </CheckBox>
              </StackPanel>
            </Border>
          </StackPanel>

          <StackPanel Grid.Column='2'>
            <TextBlock Text='IMAGES' Style='{StaticResource Caption}'/>
            <Border Background='{StaticResource Card}' CornerRadius='12' Padding='14,10,14,4' Margin='0,8,0,0'>
              <StackPanel>
                <TextBlock Text='Quality' FontSize='12' Foreground='{StaticResource Muted}'/>
                <Border HorizontalAlignment='Left' Background='{StaticResource Card2}' CornerRadius='9' Padding='3' Margin='0,5,0,10'>
                  <StackPanel Orientation='Horizontal'>
                    <RadioButton x:Name='Iq_high' GroupName='iq' Style='{StaticResource Pill}' Content='High'
                                 ToolTip='JPEG and WebP at about quality 90. PNG stays lossless.'/>
                    <RadioButton x:Name='Iq_medium' GroupName='iq' Style='{StaticResource Pill}' Content='Medium'
                                 ToolTip='JPEG and WebP at about quality 80. PNG is reduced to 256 colours. Recommended.'/>
                    <RadioButton x:Name='Iq_small' GroupName='iq' Style='{StaticResource Pill}' Content='Small'
                                 ToolTip='JPEG and WebP at about quality 65. PNG is reduced to 128 colours.'/>
                  </StackPanel>
                </Border>
                <TextBlock Text='Format' FontSize='12' Foreground='{StaticResource Muted}'/>
                <Border HorizontalAlignment='Left' Background='{StaticResource Card2}' CornerRadius='9' Padding='3' Margin='0,5,0,10'>
                  <StackPanel Orientation='Horizontal'>
                    <RadioButton x:Name='If_same' GroupName='if' Style='{StaticResource Pill}' Content='Original'
                                 ToolTip='JPEG, PNG and WebP keep their format. HEIC and AVIF become JPEG; BMP and TIFF become PNG.'/>
                    <RadioButton x:Name='If_jpeg' GroupName='if' Style='{StaticResource Pill}' Content='JPEG'
                                 ToolTip='Opens everywhere. Transparent parts become white.'/>
                    <RadioButton x:Name='If_webp' GroupName='if' Style='{StaticResource Pill}' Content='WebP'
                                 ToolTip='Smaller than JPEG and keeps transparency. Ideal for websites.'/>
                  </StackPanel>
                </Border>
                <TextBlock Text='Longest side' FontSize='12' Foreground='{StaticResource Muted}'/>
                <Border HorizontalAlignment='Left' Background='{StaticResource Card2}' CornerRadius='9' Padding='3' Margin='0,5,0,10'>
                  <StackPanel Orientation='Horizontal'>
                    <RadioButton x:Name='Is_0' GroupName='is' Style='{StaticResource Pill}' Content='Original' ToolTip='Keep the picture size'/>
                    <RadioButton x:Name='Is_2560' GroupName='is' Style='{StaticResource Pill}' Content='2560' ToolTip='Shrink pictures wider or taller than 2560 pixels'/>
                    <RadioButton x:Name='Is_1920' GroupName='is' Style='{StaticResource Pill}' Content='1920' ToolTip='Shrink pictures wider or taller than 1920 pixels'/>
                    <RadioButton x:Name='Is_1280' GroupName='is' Style='{StaticResource Pill}' Content='1280' ToolTip='Shrink pictures wider or taller than 1280 pixels'/>
                  </StackPanel>
                </Border>
              </StackPanel>
            </Border>
          </StackPanel>
        </Grid>

        <Border Background='{StaticResource Card}' CornerRadius='12' Padding='14,0,6,0' Margin='0,12,0,0' Height='44'>
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition/>
              <ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <TextBlock Style='{StaticResource Icon}' Text='&#xE8B7;' FontSize='14' Foreground='{StaticResource Muted}' Margin='0,0,10,0'/>
            <Grid Grid.Column='1' VerticalAlignment='Center'>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='Auto'/>
                <ColumnDefinition/>
              </Grid.ColumnDefinitions>
              <TextBlock Text='Save to: ' FontSize='13' Foreground='{StaticResource Muted}'/>
              <TextBlock x:Name='SaveText' Grid.Column='1' FontSize='13' TextTrimming='CharacterEllipsis'/>
            </Grid>
            <StackPanel Grid.Column='2' Orientation='Horizontal' VerticalAlignment='Center'>
              <Button x:Name='BtnSaveBeside' Style='{StaticResource LinkButton}' Content='Use original folders'/>
              <Button x:Name='BtnSaveFolder' Style='{StaticResource LinkButton}' Content='Choose a folder'/>
            </StackPanel>
          </Grid>
        </Border>

        <Grid Margin='0,20,0,0'>
          <TextBlock x:Name='FilesCaption' Text='FILES' Style='{StaticResource Caption}' VerticalAlignment='Center'/>
          <Button x:Name='BtnClear' Style='{StaticResource LinkButton}' HorizontalAlignment='Right' Margin='0,-6,-8,-6' Content='Clear list'/>
        </Grid>
        <ScrollViewer x:Name='ListScroll' Margin='0,10,0,0' VerticalScrollBarVisibility='Auto' MaxHeight='260'>
          <StackPanel x:Name='FileList'/>
        </ScrollViewer>
        <TextBlock x:Name='EmptyText' Style='{StaticResource Hint}' Margin='2,6,0,0'
                   Text='Your originals are never changed: each file is saved as a new copy named &quot;(compressed)&quot;. Location and camera details are removed from photos.'/>
        <TextBlock x:Name='SummaryText' Style='{StaticResource Hint}' Margin='2,8,0,0' Visibility='Collapsed'/>

        <Button x:Name='BtnGo' Style='{StaticResource PrimaryButton}' Margin='0,16,0,0' AutomationProperties.Name='Compress'>
          <StackPanel Orientation='Horizontal'>
            <TextBlock x:Name='GoIcon' Style='{StaticResource Icon}' Text='&#xE768;' FontSize='14' Margin='0,0,10,0'/>
            <TextBlock x:Name='GoText' Text='Compress' VerticalAlignment='Center'/>
          </StackPanel>
        </Button>
      </StackPanel>
    </StackPanel>

    <Popup x:Name='SettingsPopup' PlacementTarget='{Binding ElementName=BtnSettings}' Placement='Bottom' HorizontalOffset='-262'
           StaysOpen='False' AllowsTransparency='True' PopupAnimation='Fade'>
      <Border Background='#1F232B' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='12' Padding='16,8' Width='310' Margin='0,6,10,10'>
        <Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='3' Opacity='0.4'/></Border.Effect>
        <StackPanel TextElement.Foreground='{StaticResource Text}'>
          <CheckBox x:Name='ChkUpdates' Style='{StaticResource Switch}' Content='Check for updates automatically'/>
          <Border Height='1' Background='{StaticResource Line}' Margin='-16,6,-16,6'/>
          <Grid Height='36'>
            <TextBlock x:Name='VersionText' VerticalAlignment='Center' FontSize='12' Foreground='{StaticResource Muted}'/>
            <Button x:Name='BtnCheckUpdates' Style='{StaticResource LinkButton}' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,-8,0' Content='Check for updates'/>
          </Grid>
        </StackPanel>
      </Border>
    </Popup>
  </Grid>
</Border>";

    static readonly string[] VideoExtensions = { ".mp4", ".mov", ".m4v", ".mkv", ".avi", ".wmv", ".webm", ".flv", ".mts", ".m2ts", ".3gp", ".mpg", ".mpeg" };
    static readonly string[] Vq = { VideoEncode.High, VideoEncode.Small, VideoEncode.Smallest };
    static readonly string[] Vs = { "0", "1080", "720", "480" };
    static readonly string[] Iq = { ImageEncode.High, ImageEncode.Medium, ImageEncode.Small };
    static readonly string[] Ifmt = { "same", ImageEncode.Jpeg, ImageEncode.Webp };
    static readonly string[] Is = { "0", "2560", "1920", "1280" };
    static readonly Regex OwnOutput = new Regex(@" \(compressed\)( \d+)?$", RegexOptions.IgnoreCase);

    readonly FrameworkElement root;
    readonly Settings settings = Settings.Load();
    readonly List<Item> items = new List<Item>();
    bool running, stopping, updating;
    Job job;
    UpdateInfo update;

    T F<T>(string name) { return (T)root.FindName(name); }

    public MainWindow(string[] args) {
        Title = Program.AppName;
        Width = 660;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = (FontFamily)FindResource("UiFont");
        Foreground = (Brush)FindResource("Text");
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        try {
            var appIcon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
            Icon = Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        } catch { }

        root = (FrameworkElement)XamlReader.Parse(Xaml);
        Content = root;

        // Title bar
        F<Grid>("TitleBar").MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
        F<Button>("BtnMin").Click += delegate { WindowState = WindowState.Minimized; };
        F<Button>("BtnClose").Click += delegate { Close(); };
        F<Button>("BtnSettings").Click += delegate { var p = F<Popup>("SettingsPopup"); p.IsOpen = !p.IsOpen; };

        // Options (events are hooked up after the saved choices are shown, so loading doesn't save)
        Select("Vq_", Vq, settings.VideoQuality);
        Select("Vs_", Vs, settings.VideoSize);
        Select("Iq_", Iq, settings.ImageQuality);
        Select("If_", Ifmt, settings.ImageFormat);
        Select("Is_", Is, settings.ImageSize);
        F<CheckBox>("ChkMute").IsChecked = settings.VideoMute;
        F<CheckBox>("ChkUpdates").IsChecked = settings.AutoUpdate;
        foreach (var group in new[] { new[] { "Vq_" }.Concat(Vq), new[] { "Vs_" }.Concat(Vs), new[] { "Iq_" }.Concat(Iq), new[] { "If_" }.Concat(Ifmt), new[] { "Is_" }.Concat(Is) }) {
            var g = group.ToArray();
            for (int i = 1; i < g.Length; i++) F<RadioButton>(g[0] + g[i]).Checked += delegate { SaveSettings(); };
        }
        foreach (var name in new[] { "ChkMute", "ChkUpdates" }) {
            F<CheckBox>(name).Checked += delegate { SaveSettings(); };
            F<CheckBox>(name).Unchecked += delegate { SaveSettings(); };
        }

        // Files
        F<Button>("BtnAddFiles").Click += delegate { AddFilesDialog(); };
        F<Button>("BtnAddFolder").Click += delegate { AddFolderDialog(); };
        F<Button>("BtnClear").Click += delegate { ClearList(); };
        F<Button>("BtnSaveFolder").Click += delegate { ChooseSaveFolder(); };
        F<Button>("BtnSaveBeside").Click += delegate { settings.SaveBeside = true; SaveSettings(); UpdateUi(); };
        F<Button>("BtnGo").Click += delegate { if (running) Stop(); else Run(); };
        root.DragEnter += OnDragOver;
        root.DragOver += OnDragOver;
        root.DragLeave += delegate { Highlight(false); };
        root.Drop += OnDrop;

        // Updates
        F<TextBlock>("VersionText").Text = "Version " + Updater.Pretty(Updater.Current);
        F<Button>("BtnCheckUpdates").Click += delegate { F<Popup>("SettingsPopup").IsOpen = false; CheckForUpdates(false); };
        F<Button>("BtnUpdate").Click += delegate { InstallUpdate(); };
        F<Button>("BtnWhatsNew").Click += delegate { if (update != null) try { Process.Start(update.PageUrl); } catch { } };

        Closing += OnClosing;
        Loaded += delegate {
            // Keep the window on screen: the list scrolls instead of growing past the bottom.
            F<ScrollViewer>("ListScroll").MaxHeight = Math.Max(130, SystemParameters.WorkArea.Height - 700);
        };
        Task.Run(() => Updater.CleanUp());
        ContentRendered += delegate {
            if (!settings.UpdateAsked) {
                // Ask once before contacting the internet (see CODE_SIGNING.md, privacy policy).
                var r = MessageBox.Show(this, "Check for updates automatically when the app starts?\n\nThe app will ask GitHub whether a newer version is available. No personal data or files are sent. You can change this later in Settings.",
                    Program.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question);
                settings.AutoUpdate = r == MessageBoxResult.Yes;
                settings.UpdateAsked = true;
                F<CheckBox>("ChkUpdates").IsChecked = settings.AutoUpdate;
                settings.Save();
            }
            if (settings.AutoUpdate) CheckForUpdates(true);
        };

        UpdateUi();
        if (args != null && args.Length > 0) AddPaths(args);
    }

    // ---- helpers -------------------------------------------------------------------------------

    void Select(string prefix, string[] values, string value) {
        F<RadioButton>(prefix + (values.Contains(value) ? value : values[prefix == "Vq_" ? 1 : prefix == "Iq_" ? 1 : 0])).IsChecked = true;
    }

    string Selected(string prefix, string[] values) {
        foreach (var v in values) if (F<RadioButton>(prefix + v).IsChecked == true) return v;
        return values[0];
    }

    void SaveSettings() {
        settings.VideoQuality = Selected("Vq_", Vq);
        settings.VideoSize = Selected("Vs_", Vs);
        settings.VideoMute = F<CheckBox>("ChkMute").IsChecked == true;
        settings.ImageQuality = Selected("Iq_", Iq);
        settings.ImageFormat = Selected("If_", Ifmt);
        settings.ImageSize = Selected("Is_", Is);
        settings.AutoUpdate = F<CheckBox>("ChkUpdates").IsChecked == true;
        settings.Save();
    }

    void Error(string msg) {
        if (IsVisible) MessageBox.Show(this, msg, Program.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(msg, Program.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    void ShowNote(string text) {
        var t = F<TextBlock>("SummaryText");
        t.Text = text ?? "";
        t.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    static string Size(long bytes) {
        if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString("0.0") + " GB";
        if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("0.0") + " MB";
        return Math.Max(1, bytes / 1024) + " KB";
    }

    static int Pct(long part, long whole) { return whole <= 0 ? 0 : (int)Math.Round(100.0 * part / whole); }

    // 1 = video, 2 = image, 0 = neither.
    static int Kind(string file) {
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (VideoExtensions.Contains(ext)) return 1;
        if (ImageEncode.Extensions.Contains(ext)) return 2;
        return 0;
    }

    static bool SameType(string a, string b) {
        Func<string, string> norm = f => {
            string e = Path.GetExtension(f).ToLowerInvariant();
            return e == ".jpeg" ? ".jpg" : e == ".tif" ? ".tiff" : e;
        };
        return norm(a) == norm(b);
    }

    static void TryDelete(string file) {
        if (file != null) try { File.Delete(file); } catch { }
    }

    void UpdateUi() {
        int waiting = items.Count(i => i.State == "waiting");
        var go = F<Button>("BtnGo");
        go.IsEnabled = running ? !stopping : waiting > 0;
        F<TextBlock>("GoIcon").Text = running ? "\uE71A" : "\uE768";
        F<TextBlock>("GoText").Text = running ? (stopping ? "Stopping..." : "Stop")
                                    : waiting > 0 ? "Compress " + waiting + (waiting == 1 ? " file" : " files") : "Compress";
        AutomationProperties.SetName(go, running ? "Stop" : "Compress");
        F<TextBlock>("FilesCaption").Text = items.Count == 0 ? "FILES" : "FILES  \u00B7  " + items.Count;
        F<ScrollViewer>("ListScroll").Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        F<TextBlock>("EmptyText").Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        F<Button>("BtnClear").Visibility = items.Count > 0 && !running ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("SaveText").Text = settings.SaveBeside ? "next to the original files" : settings.Folder;
        F<TextBlock>("SaveText").ToolTip = settings.SaveBeside ? null : settings.Folder;
        F<Button>("BtnSaveBeside").Visibility = settings.SaveBeside ? Visibility.Collapsed : Visibility.Visible;
        F<Button>("BtnSaveFolder").Content = settings.SaveBeside ? "Choose a folder" : "Change";
    }

    // ---- adding files --------------------------------------------------------------------------

    void AddFilesDialog() {
        var dlg = new Microsoft.Win32.OpenFileDialog();
        dlg.Title = "Add videos and images";
        dlg.Multiselect = true;
        dlg.Filter = "Videos and images|" + Pattern(VideoExtensions.Concat(ImageEncode.Extensions)) +
                     "|Videos|" + Pattern(VideoExtensions) + "|Images|" + Pattern(ImageEncode.Extensions) + "|All files|*.*";
        if (dlg.ShowDialog(this) == true) AddPaths(dlg.FileNames);
    }

    static string Pattern(IEnumerable<string> extensions) { return string.Join(";", extensions.Select(e => "*" + e).ToArray()); }

    void AddFolderDialog() {
        using (var fb = new System.Windows.Forms.FolderBrowserDialog()) {
            fb.Description = "Add every video and image in this folder and its subfolders.";
            if (fb.ShowDialog() == System.Windows.Forms.DialogResult.OK) AddPaths(new[] { fb.SelectedPath });
        }
    }

    void ChooseSaveFolder() {
        using (var fb = new System.Windows.Forms.FolderBrowserDialog()) {
            fb.Description = "Where should compressed files be saved?";
            fb.SelectedPath = settings.Folder;
            if (fb.ShowDialog() == System.Windows.Forms.DialogResult.OK) {
                settings.Folder = fb.SelectedPath;
                settings.SaveBeside = false;
                SaveSettings();
                UpdateUi();
            }
        }
    }

    void OnDragOver(object sender, DragEventArgs e) {
        bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        Highlight(files);
        e.Handled = true;
    }

    void OnDrop(object sender, DragEventArgs e) {
        Highlight(false);
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files != null) AddPaths(files);
        e.Handled = true;
    }

    void Highlight(bool on) {
        F<System.Windows.Shapes.Rectangle>("DropRect").Stroke = (Brush)FindResource(on ? "Accent" : "DashLine");
    }

    // Adds files, and every video and image inside folders (except this app's own "(compressed)" results).
    void AddPaths(IEnumerable<string> paths) {
        int added = 0, skipped = 0;
        var known = new HashSet<string>(items.Select(i => i.Source), StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths) {
            if (Directory.Exists(p)) {
                foreach (var f in FilesIn(p)) {
                    if (Kind(f) == 0 || OwnOutput.IsMatch(Path.GetFileNameWithoutExtension(f))) continue;
                    if (known.Add(f)) { Add(f); added++; }
                }
            } else if (File.Exists(p)) {
                string full = Path.GetFullPath(p);
                if (Kind(full) == 0) { skipped++; continue; }
                if (known.Add(full)) { Add(full); added++; }
            }
        }
        if (skipped > 0)
            ShowNote((skipped == 1 ? "1 file was" : skipped + " files were") + " skipped because it isn't a video or image this app can compress.");
        else if (added == 0)
            ShowNote("No new videos or images were found.");
        else if (!running)
            ShowNote(null);
        UpdateUi();
    }

    // All files under a folder, folder by folder in name order. Folders that can't be read are skipped.
    static IEnumerable<string> FilesIn(string dir) {
        var stack = new Stack<string>();
        stack.Push(dir);
        while (stack.Count > 0) {
            string d = stack.Pop();
            string[] files = new string[0], dirs = new string[0];
            try {
                files = Directory.GetFiles(d);
                dirs = Directory.GetDirectories(d);
            } catch { }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (var f in files) yield return f;
            for (int i = dirs.Length - 1; i >= 0; i--) stack.Push(dirs[i]);
        }
    }

    void Add(string file) {
        var it = new Item { Source = file, Video = Kind(file) == 1 };
        try { it.Size = new FileInfo(file).Length; } catch { }
        BuildRow(it);
        items.Add(it);
        F<StackPanel>("FileList").Children.Add(it.Row);
    }

    void Remove(Item it) {
        items.Remove(it);
        F<StackPanel>("FileList").Children.Remove(it.Row);
        UpdateUi();
    }

    void ClearList() {
        if (running) return;
        items.Clear();
        F<StackPanel>("FileList").Children.Clear();
        ShowNote(null);
        UpdateUi();
    }

    // ---- file rows -----------------------------------------------------------------------------

    void BuildRow(Item it) {
        var row = new Button { Style = (Style)FindResource("Row"), Margin = new Thickness(0, 0, 0, 6) };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        g.Children.Add(new Border {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(9), Background = (Brush)FindResource("Card2"), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock {
                Text = it.Video ? "\uE714" : "\uE8B9", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14,
                Foreground = (Brush)FindResource("Accent"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        });

        var text = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = Path.GetFileName(it.Source), FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        it.Status = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        text.Children.Add(it.Status);
        it.Bar = new ProgressBar { Height = 4, Maximum = 100, Margin = new Thickness(0, 6, 0, 2), Visibility = Visibility.Collapsed };
        text.Children.Add(it.Bar);
        Grid.SetColumn(text, 1);
        g.Children.Add(text);

        it.Badge = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        Grid.SetColumn(it.Badge, 2);
        g.Children.Add(it.Badge);

        var more = new Button { Style = (Style)FindResource("IconButton"), Content = "\uE712", ToolTip = "More" };
        AutomationProperties.SetName(more, "More options");
        Grid.SetColumn(more, 3);
        g.Children.Add(more);
        row.Content = g;

        row.Click += delegate { if (it.State == "done") Open(it.Output); };
        more.Click += delegate(object s, RoutedEventArgs e) {
            e.Handled = true;     // don't let the click reach the row
            ShowMenu(it, more);
        };
        it.Row = row;
        Render(it);
    }

    void Render(Item it) {
        string size = Size(it.Size);
        it.Bar.Visibility = it.State == "working" && it.Video ? Visibility.Visible : Visibility.Collapsed;
        it.Badge.Text = "";
        it.Row.ToolTip = it.Source;
        switch (it.State) {
            case "waiting":
                it.Status.Text = size + "  \u00B7  Waiting";
                break;
            case "working":
                it.Status.Text = size + "  \u00B7  Compressing" + (it.Percent >= 0 ? " " + it.Percent + "%" : "...");
                it.Bar.Value = Math.Max(0, it.Percent);
                break;
            case "done":
                long saved = it.Size - it.OutSize;
                it.Status.Text = size + "  \u2192  " + Size(it.OutSize) + "  \u00B7  " + Path.GetFileName(it.Output);
                it.Badge.Text = (saved >= 0 ? "\u2212" : "+") + Pct(Math.Abs(saved), it.Size) + "%";
                it.Badge.Foreground = (Brush)FindResource(saved >= 0 ? "Green" : "Amber");
                it.Row.ToolTip = saved >= 0 ? it.Output : it.Output + "\n\nBigger than the original, because it was converted to another format.";
                break;
            case "kept":
                it.Status.Text = size + "  \u00B7  Already well compressed, so the original was kept";
                break;
            case "failed":
                it.Status.Text = "Couldn't compress: " + (it.Error ?? "").Split('\n')[0];
                it.Row.ToolTip = it.Source + "\n\n" + it.Error;
                break;
            case "stopped":
                it.Status.Text = size + "  \u00B7  Stopped";
                break;
        }
    }

    void ShowMenu(Item it, Button anchor) {
        var menu = new ContextMenu();
        if (it.State == "done") {
            menu.Items.Add(MenuEntry("Open", "\uE8A7", delegate { Open(it.Output); }));
            menu.Items.Add(MenuEntry("Show in folder", "\uE838", delegate { ShowInFolder(it.Output); }));
        }
        menu.Items.Add(MenuEntry("Show original in folder", "\uE8B7", delegate { ShowInFolder(it.Source); }));
        if (it.State != "working") {
            if (it.State != "waiting")
                menu.Items.Add(MenuEntry("Compress again", "\uE72C", delegate { it.State = "waiting"; it.Error = null; Render(it); UpdateUi(); }));
            menu.Items.Add(MenuEntry("Remove from list", "\uE711", delegate { Remove(it); }));
        }
        menu.PlacementTarget = anchor;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    static MenuItem MenuEntry(string text, string glyph, RoutedEventHandler click) {
        var m = new MenuItem { Header = text, Tag = glyph };
        m.Click += click;
        return m;
    }

    void Open(string file) {
        try { Process.Start(file); } catch (Exception e) { Error("Couldn't open the file:\n" + e.Message); }
    }

    static void ShowInFolder(string file) {
        try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch { }
    }

    // ---- compressing ---------------------------------------------------------------------------

    async void Run() {
        if (running || !items.Any(i => i.State == "waiting")) return;
        running = true;
        stopping = false;
        ShowNote(null);
        var batch = new List<Item>();
        UpdateUi();
        while (!stopping) {
            var it = items.FirstOrDefault(i => i.State == "waiting");
            if (it == null) break;
            batch.Add(it);
            it.State = "working";
            it.Percent = -1;
            it.Error = null;
            Render(it);
            it.Row.BringIntoView();
            try {
                if (it.Video) await CompressVideo(it);
                else await CompressImage(it);
            } catch (Exception e) {
                Program.Log(e);
                TryDelete(it.Target);
                it.State = "failed";
                it.Error = e.Message;
            }
            it.Target = null;
            job = null;
            Render(it);
            UpdateUi();
        }
        running = false;
        ShowSummary(batch);
        UpdateUi();
    }

    void Stop() {
        if (!running) return;
        stopping = true;
        var j = job;
        if (j != null) try { if (!j.Proc.HasExited) j.Proc.Kill(); } catch { }
        UpdateUi();
    }

    async Task CompressVideo(Item it) {
        string quality = Selected("Vq_", Vq);
        int maxSide = int.Parse(Selected("Vs_", Vs));
        bool mute = F<CheckBox>("ChkMute").IsChecked == true;
        string src = it.Source;
        MediaInfo info = await Task.Run(() => FF.Probe(src));
        if (!info.HasVideo) throw new Exception("No video picture was found in this file.");
        string dst = OutputPath(it, ".mp4");
        string progress = Path.Combine(Path.GetTempPath(), "mmwc-" + Guid.NewGuid().ToString("N") + ".txt");
        bool mix = info.AudioStreams >= 2 && Path.GetFileName(src).IndexOf("(uncompressed)", StringComparison.OrdinalIgnoreCase) >= 0;
        await Execute(it, VideoEncode.Args(src, dst, quality, maxSide, mute, info, mix, progress), dst, progress, info.Duration, null);
    }

    async Task CompressImage(Item it) {
        string quality = Selected("Iq_", Iq);
        string format = ImageEncode.Target(it.Source, Selected("If_", Ifmt));
        int maxSide = int.Parse(Selected("Is_", Is));
        string src = it.Source;
        Pixels px = await ImageReader.LoadAsync(src);
        string dst = OutputPath(it, ImageEncode.Extension(src, format));
        string args = await Task.Run(() => ImageEncode.Args(src, px, dst, format, quality, maxSide));
        await Execute(it, args, dst, null, 0, px);
    }

    // "name (compressed).ext" in the chosen folder; "name (compressed) 2.ext" and so on if that exists.
    string OutputPath(Item it, string ext) {
        string dir = settings.SaveBeside ? Path.GetDirectoryName(it.Source) : settings.Folder;
        Directory.CreateDirectory(dir);
        string name = Path.GetFileNameWithoutExtension(it.Source) + " (compressed)";
        string p = Path.Combine(dir, name + ext);
        for (int n = 2; File.Exists(p); n++) p = Path.Combine(dir, name + " " + n + ext);
        return p;
    }

    // Runs FFmpeg for one file (feeding it the pixels, for images) and records the result.
    async Task Execute(Item it, string args, string dst, string progressFile, double duration, Pixels pixels) {
        if (stopping) { it.State = "stopped"; return; }
        it.Target = dst;
        var j = FF.Start(args);
        j.ProgressFile = progressFile;
        job = j;
        Task feed = null;
        if (pixels != null) {
            feed = Task.Run(() => {
                try {
                    var input = j.Proc.StandardInput.BaseStream;
                    input.Write(pixels.Data, 0, pixels.Data.Length);
                    input.Close();
                } catch (Exception) { }     // FFmpeg stopped early; its error output says why
            });
        } else {
            try { j.Proc.StandardInput.Close(); } catch { }
        }
        while (!j.Proc.HasExited) {
            if (duration > 0) {
                double sec = j.ProgressSeconds();
                int pct = sec < 0 ? -1 : Math.Max(0, Math.Min(100, (int)(sec / duration * 100)));
                if (pct != it.Percent) { it.Percent = pct; Render(it); }
            }
            await Task.Delay(200);
        }
        j.Proc.WaitForExit();
        if (feed != null) await feed;
        await j.Err;
        TryDelete(progressFile);

        int code = j.Proc.ExitCode;
        if (code != 0 && stopping) { TryDelete(dst); it.State = "stopped"; return; }
        var fi = new FileInfo(dst);
        if (code != 0 || !fi.Exists || fi.Length == 0) {
            TryDelete(dst);
            it.State = "failed";
            it.Error = j.ErrorTail();
            if (it.Error.Length == 0) it.Error = "FFmpeg stopped with error code " + code + ".";
            return;
        }
        it.OutSize = fi.Length;
        if (it.OutSize >= it.Size && SameType(it.Source, dst)) {
            // Re-encoding made it bigger: the original was already well compressed.
            TryDelete(dst);
            it.State = "kept";
            return;
        }
        try { File.SetLastWriteTime(dst, File.GetLastWriteTime(it.Source)); } catch { }
        it.Output = dst;
        it.State = "done";
    }

    void ShowSummary(List<Item> batch) {
        var finished = batch.Where(i => i.State == "done" || i.State == "kept").ToList();
        int failed = batch.Count(i => i.State == "failed");
        string text = "";
        if (finished.Count > 0) {
            long before = finished.Sum(i => i.Size), after = finished.Sum(i => i.State == "done" ? i.OutSize : i.Size);
            text = "Finished " + finished.Count + (finished.Count == 1 ? " file: " : " files: ") + Size(before) + " \u2192 " + Size(after);
            text += before > after ? ", " + Size(before - after) + " saved (" + Pct(before - after, before) + "% smaller)." : ".";
        }
        if (failed > 0) text += (text.Length > 0 ? " " : "") + failed + (failed == 1 ? " file" : " files") + " couldn't be compressed (hover over it to see why).";
        if (stopping) text += (text.Length > 0 ? " " : "") + "Stopped.";
        ShowNote(text);
    }

    void OnClosing(object sender, CancelEventArgs e) {
        if (running) {
            var r = MessageBox.Show(this, "Files are still being compressed. Stop and quit?\n\nYour original files are never changed.",
                Program.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
            stopping = true;
            var j = job;
            if (j != null) try { if (!j.Proc.HasExited) { j.Proc.Kill(); j.Proc.WaitForExit(3000); } } catch { }
            foreach (var it in items) if (it.State == "working") TryDelete(it.Target);
        }
        SaveSettings();
    }

    // ---- updates -------------------------------------------------------------------------------

    async void CheckForUpdates(bool quiet) {
        try {
            update = await Task.Run(() => Updater.Check());
        } catch (Exception e) {
            if (!quiet) Error("Couldn't check for updates:\n" + e.Message);
            return;
        }
        if (update == null) {
            F<Border>("UpdateBanner").Visibility = Visibility.Collapsed;
            if (!quiet) MessageBox.Show(this, "You're up to date (version " + Updater.Pretty(Updater.Current) + ").", Program.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        F<TextBlock>("UpdateTitle").Text = "Version " + Updater.Pretty(update.Version) + " is available";
        F<TextBlock>("UpdateSub").Text = "You have " + Updater.Pretty(Updater.Current) + ". The update takes a few seconds.";
        F<Border>("UpdateBanner").Visibility = Visibility.Visible;
    }

    async void InstallUpdate() {
        if (update == null || updating) return;
        if (running) {
            Error("Please wait until the files have finished compressing, then update.");
            return;
        }
        updating = true;
        var btn = F<Button>("BtnUpdate");
        var bar = F<ProgressBar>("UpdateBar");
        btn.IsEnabled = false;
        bar.Visibility = Visibility.Visible;
        F<TextBlock>("UpdateSub").Text = "Downloading...";
        try {
            string installer = await Updater.Download(update, p => Dispatcher.BeginInvoke(new Action(() => bar.Value = p)));
            F<TextBlock>("UpdateSub").Text = "Installing... the app will restart.";
            SaveSettings();
            Updater.Install(installer);
            await Task.Delay(500);
            Application.Current.Shutdown();
        } catch (Exception e) {
            updating = false;
            btn.IsEnabled = true;
            bar.Visibility = Visibility.Collapsed;
            F<TextBlock>("UpdateSub").Text = "You have " + Updater.Pretty(Updater.Current) + ".";
            Error("The update couldn't be installed:\n" + e.Message);
        }
    }
}

}
