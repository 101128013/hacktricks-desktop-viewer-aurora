using Markdig;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HacktricksViewer {
    public partial class MainWindow : Window {
        private readonly string hacktricksPath = @"C:\Users\SUPER\Desktop\hacktricks\src";
        private MarkdownPipeline pipeline;
        private List<TreeViewItem> allItems = new List<TreeViewItem>();
        private Dictionary<string, (string bg, string fg, string heading, string accent, string toolbg, string border)> themes;
        private List<string> fonts = new List<string> { "Segoe UI", "Arial", "Courier New", "Georgia", "Verdana", "Comic Sans MS", "Consolas", "Times New Roman" };
        private string currentTheme = "Dark";
        private string currentFont = "Segoe UI";
        private double currentZoom = 100;
        private double currentLeftPanelZoom = 12;
        private string currentFilePath = "";

        public MainWindow() {
            InitializeComponent();
            pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
            InitializeThemes();
            InitializeFonts();
        }

        private void InitializeThemes() {
            themes = new Dictionary<string, (string, string, string, string, string, string)>()
            {
                { "Dark", ("#1e1e1e", "#ffffff", "#61dafb", "#a6e22e", "#252526", "#333333") },
                { "Ocean", ("#0a1628", "#e6f1ff", "#00d9ff", "#00ff88", "#0f1f2e", "#1a3a4a") },
                { "Forest", ("#1a2f1a", "#d0f0d0", "#4fdf5f", "#90ee90", "#1f3a1f", "#2a4a2a") },
                { "Sunset", ("#2b1b1b", "#ffddaa", "#ffaa44", "#ff6644", "#3d2828", "#4a3535") },
                { "Purple", ("#2a1f3d", "#e8d5f2", "#bb86fc", "#cf6679", "#3d2a50", "#4a3a60") },
                { "Matrix", ("#001100", "#00ff00", "#00ff00", "#00cc00", "#002200", "#003300") },
                { "Nord", ("#2e3440", "#eceff4", "#88c0d0", "#81a1c1", "#3b4252", "#434c5e") },
                { "Dracula", ("#282a36", "#f8f8f2", "#8be9fd", "#50fa7b", "#44475a", "#6272a4") }
            };
            
            try {
                ThemeCombo.ItemsSource = themes.Keys;
                ThemeCombo.SelectedItem = currentTheme;
            } catch { }
        }

        private void InitializeFonts() {
            try {
                FontCombo.ItemsSource = fonts;
                FontCombo.SelectedItem = currentFont;
            } catch { }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) {
            try {
                await WebView.EnsureCoreWebView2Async(null);
                ApplyTheme();
                LoadTableOfContents();
                LoadMarkdownFile(Path.Combine(hacktricksPath, "README.md"));
                
                // Set window to work area (above taskbar)
                var workArea = SystemParameters.WorkArea;
                this.Left = workArea.Left;
                this.Top = workArea.Top;
                this.Width = workArea.Width;
                this.Height = workArea.Height;
                this.MaxWidth = workArea.Width;
                this.MaxHeight = workArea.Height;
            } catch (Exception ex) {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e) {
            if (e.ClickCount == 2) {
                this.WindowState = this.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            } else {
                DragMove();
            }
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e) {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }

        private void SettingsBtn_Click(object sender, RoutedEventArgs e) {
            MessageBox.Show("Settings:\n\nTheme: " + currentTheme + "\nFont: " + currentFont + 
                "\nLeft Zoom: " + ((int)currentLeftPanelZoom) + "pt\nRight Zoom: " + ((int)currentZoom) + "%", 
                "Hacktricks Viewer Settings");
        }

        private void MinimizeBtn_Click(object sender, RoutedEventArgs e) {
            this.WindowState = WindowState.Minimized;
        }

        private void MaximizeBtn_Click(object sender, RoutedEventArgs e) {
            if (this.WindowState == WindowState.Maximized) {
                this.WindowState = WindowState.Normal;
            } else {
                this.WindowState = WindowState.Maximized;
            }
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) {
            Application.Current.Shutdown();
        }

        private void LoadTableOfContents() {
            try {
                allItems.Clear();
                TableOfContents.Items.Clear();
                
                var summaryFile = Path.Combine(hacktricksPath, "SUMMARY.md");
                if (!File.Exists(summaryFile)) {
                    MessageBox.Show("SUMMARY.md not found!");
                    return;
                }

                var lines = File.ReadAllLines(summaryFile);
                TreeViewItem lastRootItem = null;
                Stack<TreeViewItem> itemStack = new Stack<TreeViewItem>();

                foreach (var line in lines) {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    
                    var match = System.Text.RegularExpressions.Regex.Match(line, @"^(\s*)-\s*\[(.*?)\]\((.*?)\)");
                    if (!match.Success) continue;

                    var indent = match.Groups[1].Value.Length;
                    var text = match.Groups[2].Value;
                    var path = match.Groups[3].Value;
                    var fullPath = Path.Combine(hacktricksPath, path.Replace("/", "\\"));
                    var item = new TreeViewItem { Header = text, Tag = fullPath, FontSize = currentLeftPanelZoom, FontFamily = new FontFamily(currentFont) };
                    
                    allItems.Add(item);

                    if (indent == 0) {
                        TableOfContents.Items.Add(item);
                        lastRootItem = item;
                        itemStack.Clear();
                        itemStack.Push(item);
                    } else if (lastRootItem != null) {
                        var level = indent / 2;
                        while (itemStack.Count > level) itemStack.Pop();
                        var parent = itemStack.Peek();
                        parent.Items.Add(item);
                        itemStack.Push(item);
                    }
                }
            } catch { }
        }

        private void TableOfContents_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e) {
            try {
                if (e.NewValue is TreeViewItem selectedItem) {
                    LoadMarkdownFile(selectedItem.Tag?.ToString() ?? "");
                }
            } catch { }
        }

        private void LoadMarkdownFile(string filePath) {
            try {
                currentFilePath = filePath;
                var (bg, fg, heading, accent, toolbg, border) = themes[currentTheme];
                
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) {
                    WebView.NavigateToString($"<html><body style='background-color: {bg}; color: {fg}; font-family: {currentFont}; padding: 20px;'><h2 style='color: {heading};'>Select a topic</h2></body></html>");
                    return;
                }

                var markdown = File.ReadAllText(filePath);
                var html = Markdown.ToHtml(markdown, pipeline);
                
                string styledHtml = "<html><head><style>" +
                    $"* {{ color: {fg}; font-family: {currentFont}, Arial; }} " +
                    $"body {{ background-color: {bg}; color: {fg}; line-height: 1.8; padding: 20px; font-size: {15 * currentZoom / 100}px; }} " +
                    $"h1 {{ color: {heading}; font-size: {28 * currentZoom / 100}px; border-bottom: 2px solid {heading}; padding-bottom: 10px; }} " +
                    $"h2 {{ color: {heading}; font-size: {22 * currentZoom / 100}px; }} " +
                    $"h3 {{ color: {accent}; font-size: {18 * currentZoom / 100}px; }} " +
                    $"a {{ color: {heading}; text-decoration: none; font-weight: bold; }} " +
                    $"a:hover {{ color: {accent}; text-decoration: underline; }} " +
                    $"code {{ background-color: rgba(255,255,255,0.1); color: {accent}; padding: 2px 6px; border-radius: 3px; font-family: Consolas; }} " +
                    $"pre {{ background-color: rgba(0,0,0,0.3); color: {accent}; padding: 15px; border-left: 4px solid {heading}; }} " +
                    $"table {{ border: 1px solid {border}; }} " +
                    $"th {{ background-color: rgba(255,255,255,0.1); color: {heading}; }} " +
                    $"td {{ border: 1px solid {border}; }} " +
                    "</style></head><body>" + html + "</body></html>";
                
                WebView.NavigateToString(styledHtml);
            } catch { }
        }

        private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            try {
                if (ThemeCombo.SelectedItem is string selectedTheme) {
                    currentTheme = selectedTheme;
                    ApplyTheme();
                    RefreshCurrentContent();
                }
            } catch { }
        }

        private void FontCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            try {
                if (FontCombo.SelectedItem is string selectedFont) {
                    currentFont = selectedFont;
                    ApplyFont();
                    RefreshCurrentContent();
                }
            } catch { }
        }

        private void ApplyTheme() {
            try {
                var (bg, fg, heading, accent, toolbg, border) = themes[currentTheme];
                
                var bgBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
                var fgBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
                var toolbgBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(toolbg));
                var accentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accent));
                var headingBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(heading));
                
                // Apply to main window
                this.Background = bgBrush;
                
                // Find and apply to all grid elements
                var grids = FindVisualChildren<Grid>(this);
                foreach (var grid in grids) {
                    grid.Background = bgBrush;
                }
                
                // Apply to tree view
                TableOfContents.Background = bgBrush;
                TableOfContents.Foreground = fgBrush;
                
                // Apply to text blocks
                var textBlocks = FindVisualChildren<TextBlock>(this);
                foreach (var tb in textBlocks) {
                    if (tb.Foreground != Brushes.Transparent) {
                        if (tb.Text.Contains("Theme") || tb.Text.Contains("Font") || tb.Text.Contains("LZ") || tb.Text.Contains("RZ")) {
                            tb.Foreground = headingBrush;
                        } else if (tb.Name == "LeftPanelZoomLabel" || tb.Name == "ZoomLabel") {
                            tb.Foreground = accentBrush;
                        } else {
                            tb.Foreground = fgBrush;
                        }
                    }
                }
                
                // Apply to combo boxes
                var combos = FindVisualChildren<ComboBox>(this);
                foreach (var combo in combos) {
                    combo.Background = toolbgBrush;
                    combo.Foreground = fgBrush;
                }
                
                // Apply to text boxes
                var textBoxes = FindVisualChildren<TextBox>(this);
                foreach (var tb in textBoxes) {
                    tb.Background = toolbgBrush;
                    tb.Foreground = fgBrush;
                    tb.CaretBrush = headingBrush;
                }
                
                // Apply to sliders
                var sliders = FindVisualChildren<Slider>(this);
                foreach (var slider in sliders) {
                    slider.Background = toolbgBrush;
                    slider.Foreground = headingBrush;
                }
                
                // Apply to buttons
                var buttons = FindVisualChildren<Button>(this);
                foreach (var btn in buttons) {
                    btn.Background = toolbgBrush;
                    if (btn.Name == "CloseBtn") {
                        btn.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ff6b6b"));
                    } else {
                        btn.Foreground = headingBrush;
                    }
                }
            } catch { }
        }

        private void ApplyFont() {
            try {
                TableOfContents.FontFamily = new FontFamily(currentFont);
                foreach (var item in allItems) {
                    item.FontFamily = new FontFamily(currentFont);
                }
            } catch { }
        }

        private void RefreshCurrentContent() {
            try {
                if (!string.IsNullOrEmpty(currentFilePath)) {
                    LoadMarkdownFile(currentFilePath);
                }
            } catch { }
        }

        private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) {
            try {
                currentZoom = e.NewValue;
                ZoomLabel.Text = ((int)currentZoom) + "%";
                RefreshCurrentContent();
            } catch { }
        }

        private void LeftPanelZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) {
            try {
                currentLeftPanelZoom = e.NewValue;
                LeftPanelZoomLabel.Text = ((int)currentLeftPanelZoom) + "pt";
                TableOfContents.FontSize = currentLeftPanelZoom;
                foreach (var item in allItems) {
                    item.FontSize = currentLeftPanelZoom;
                }
            } catch { }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) {
            try {
                var searchText = SearchBox.Text.ToLower();
                FilterTreeView(searchText);
            } catch { }
        }

        private void FilterTreeView(string searchText) {
            try {
                if (string.IsNullOrEmpty(searchText)) {
                    LoadTableOfContents();
                    return;
                }

                TableOfContents.Items.Clear();
                foreach (var item in allItems) {
                    var itemText = item.Header.ToString().ToLower();
                    if (itemText.Contains(searchText)) {
                        if (!TableOfContents.Items.Contains(item)) {
                            TableOfContents.Items.Add(item);
                        }
                    }
                }
            } catch { }
        }

        private void ClearSearchBtn_Click(object sender, RoutedEventArgs e) {
            try {
                SearchBox.Clear();
                LoadTableOfContents();
            } catch { }
        }

        private void WebView_NavigationStarting(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs e) {
            try {
                if (e.Uri != null && (e.Uri.StartsWith("http://") || e.Uri.StartsWith("https://"))) {
                    e.Cancel = true;
                    Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true });
                }
            } catch { }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e) {
            try {
                if (e.Key == Key.Escape) {
                    Application.Current.Shutdown();
                } else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) {
                    SearchBox.Focus();
                    e.Handled = true;
                }
            } catch { }
        }

        private void TreeViewItem_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) {
            try {
                if (sender is TreeViewItem item) {
                    var (bg, fg, heading, accent, toolbg, border) = themes[currentTheme];
                    item.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(heading));
                    item.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
                }
            } catch { }
        }

        private void TreeViewItem_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) {
            try {
                if (sender is TreeViewItem item) {
                    var (bg, fg, heading, accent, toolbg, border) = themes[currentTheme];
                    item.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252526"));
                    item.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
                }
            } catch { }
        }

        private List<T> FindVisualChildren<T>(DependencyObject obj) where T : DependencyObject {
            var children = new List<T>();
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++) {
                var child = VisualTreeHelper.GetChild(obj, i);
                if (child is T) {
                    children.Add((T)child);
                }
                children.AddRange(FindVisualChildren<T>(child));
            }
            return children;
        }
    }
}
