using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Clipster.App.Controls;

/// <summary>
/// A RichTextBox-based control that renders Markdown cleanly in dark glass styling.
/// Supports headings, bold, italic, inline code pills, fenced code blocks with Copy buttons,
/// bullet/numbered lists, blockquotes, and safe http/https links.
/// </summary>
public class MarkdownTextBlock : RichTextBox
{
    private static readonly FontFamily MonospaceFont = new("Cascadia Code, Consolas, Courier New");
    private static readonly FontFamily DefaultFont = new("Segoe UI");

    private static readonly SolidColorBrush DefaultTextForeground = new(Color.FromRgb(0xF1, 0xF3, 0xFA));
    private static readonly SolidColorBrush HeadingForeground = new(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush CodeBlockBackground = new(Color.FromRgb(0x11, 0x13, 0x20));
    private static readonly SolidColorBrush CodeHeaderBackground = new(Color.FromRgb(0x18, 0x1B, 0x2E));
    private static readonly SolidColorBrush CodeBorderBrush = new(Color.FromRgb(0x2E, 0x33, 0x52));
    private static readonly SolidColorBrush CodeBlockForeground = new(Color.FromRgb(0xE6, 0xEA, 0xF8));
    private static readonly SolidColorBrush CodeHeaderForeground = new(Color.FromRgb(0x8E, 0x96, 0xB8));

    private static readonly SolidColorBrush InlineCodeBackground = new(Color.FromRgb(0x2B, 0x30, 0x4E));
    private static readonly SolidColorBrush InlineCodeForeground = new(Color.FromRgb(0xC9, 0xBC, 0xFF));
    private static readonly SolidColorBrush LinkForeground = new(Color.FromRgb(0x7E, 0xA8, 0xFF));
    private static readonly SolidColorBrush QuoteBorderBrush = new(Color.FromRgb(0x6C, 0x63, 0xFF));
    private static readonly SolidColorBrush QuoteForeground = new(Color.FromRgb(0xC2, 0xCA, 0xE6));

    static MarkdownTextBlock()
    {
        DefaultTextForeground.Freeze();
        HeadingForeground.Freeze();
        CodeBlockBackground.Freeze();
        CodeHeaderBackground.Freeze();
        CodeBorderBrush.Freeze();
        CodeBlockForeground.Freeze();
        CodeHeaderForeground.Freeze();
        InlineCodeBackground.Freeze();
        InlineCodeForeground.Freeze();
        LinkForeground.Freeze();
        QuoteBorderBrush.Freeze();
        QuoteForeground.Freeze();
    }

    public static readonly DependencyProperty MarkdownTextProperty = DependencyProperty.Register(
        nameof(MarkdownText),
        typeof(string),
        typeof(MarkdownTextBlock),
        new PropertyMetadata(string.Empty, OnMarkdownTextChanged));

    public string MarkdownText
    {
        get => (string)GetValue(MarkdownTextProperty);
        set => SetValue(MarkdownTextProperty, value);
    }

    public MarkdownTextBlock()
    {
        IsReadOnly = true;
        IsDocumentEnabled = true;
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        Foreground = DefaultTextForeground;
        Padding = new Thickness(0);
        Margin = new Thickness(0);
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Focusable = true;
        Document = new FlowDocument
        {
            FontFamily = DefaultFont,
            Foreground = DefaultTextForeground,
            PagePadding = new Thickness(0)
        };

        // Forward mouse wheel to parent ScrollViewer so chat scrolls smoothly
        PreviewMouseWheel += OnPreviewMouseWheel;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ForegroundProperty && Document != null && e.NewValue is Brush brush)
        {
            Document.Foreground = brush;
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!e.Handled)
        {
            e.Handled = true;
            var args = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender
            };
            if (Parent is UIElement parent)
                parent.RaiseEvent(args);
        }
    }

    private static void OnMarkdownTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MarkdownTextBlock control)
            control.RenderMarkdown(e.NewValue as string ?? string.Empty);
    }

    private void RenderMarkdown(string markdown)
    {
        var doc = new FlowDocument
        {
            FontFamily = DefaultFont,
            FontSize = FontSize,
            Foreground = Foreground,
            PagePadding = new Thickness(0),
            LineHeight = 20
        };

        if (string.IsNullOrEmpty(markdown))
        {
            Document = doc;
            return;
        }

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            var line = lines[i];

            // Fenced code block (```lang ... ```)
            var trimmedStart = line.TrimStart();
            if (trimmedStart.StartsWith("```"))
            {
                var language = trimmedStart[3..].Trim();
                i++;
                var codeLines = new List<string>();
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```"))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++; // skip closing ```

                doc.Blocks.Add(CreateCodeBlock(string.Join("\n", codeLines), language));
                continue;
            }

            // Heading (# through ######)
            var headingMatch = Regex.Match(line, @"^(#{1,6})\s+(.+)$");
            if (headingMatch.Success)
            {
                int level = headingMatch.Groups[1].Value.Length;
                string text = headingMatch.Groups[2].Value;
                doc.Blocks.Add(CreateHeading(text, level));
                i++;
                continue;
            }

            // Blockquote (> text)
            if (trimmedStart.StartsWith("> "))
            {
                var quoteText = trimmedStart[2..];
                var quotePara = new Paragraph
                {
                    Margin = new Thickness(0, 4, 0, 4),
                    Padding = new Thickness(10, 4, 4, 4),
                    BorderBrush = QuoteBorderBrush,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Foreground = QuoteForeground
                };
                quotePara.Inlines.AddRange(ParseInlines(quoteText));
                doc.Blocks.Add(quotePara);
                i++;
                continue;
            }

            // Bullet list (- or * items)
            if (Regex.IsMatch(line, @"^\s*[-*]\s+"))
            {
                var listBlock = new List
                {
                    MarkerStyle = TextMarkerStyle.Disc,
                    Margin = new Thickness(0, 3, 0, 3),
                    Padding = new Thickness(18, 0, 0, 0)
                };
                while (i < lines.Length && Regex.IsMatch(lines[i], @"^\s*[-*]\s+"))
                {
                    var itemText = Regex.Replace(lines[i], @"^\s*[-*]\s+", "");
                    listBlock.ListItems.Add(new ListItem(CreateInlineParagraph(itemText)));
                    i++;
                }
                doc.Blocks.Add(listBlock);
                continue;
            }

            // Numbered list (1. 2. etc.)
            if (Regex.IsMatch(line, @"^\s*\d+\.\s+"))
            {
                var listBlock = new List
                {
                    MarkerStyle = TextMarkerStyle.Decimal,
                    Margin = new Thickness(0, 3, 0, 3),
                    Padding = new Thickness(20, 0, 0, 0)
                };
                while (i < lines.Length && Regex.IsMatch(lines[i], @"^\s*\d+\.\s+"))
                {
                    var itemText = Regex.Replace(lines[i], @"^\s*\d+\.\s+", "");
                    listBlock.ListItems.Add(new ListItem(CreateInlineParagraph(itemText)));
                    i++;
                }
                doc.Blocks.Add(listBlock);
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                i++;
                continue;
            }

            doc.Blocks.Add(CreateInlineParagraph(line));
            i++;
        }

        Document = doc;
    }

    private static Paragraph CreateHeading(string text, int level)
    {
        double fontSize = level switch
        {
            1 => 18,
            2 => 16,
            3 => 14.5,
            _ => 13.5
        };

        var paragraph = new Paragraph
        {
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = HeadingForeground,
            Margin = new Thickness(0, 6, 0, 3)
        };
        paragraph.Inlines.AddRange(ParseInlines(text));
        return paragraph;
    }

    private static Paragraph CreateInlineParagraph(string text)
    {
        var paragraph = new Paragraph { Margin = new Thickness(0, 2, 0, 3) };
        paragraph.Inlines.AddRange(ParseInlines(text));
        return paragraph;
    }

    private static BlockUIContainer CreateCodeBlock(string code, string language)
    {
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var langLabel = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(language) ? "code" : language.ToLowerInvariant(),
            FontFamily = MonospaceFont,
            FontSize = 10.5,
            Foreground = CodeHeaderForeground,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(langLabel, 0);
        headerGrid.Children.Add(langLabel);

        var copyBtn = new Button
        {
            Content = "Copy",
            FontFamily = DefaultFont,
            FontSize = 10.5,
            Foreground = CodeHeaderForeground,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2, 6, 2),
            Cursor = Cursors.Hand
        };
        copyBtn.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(code);
                copyBtn.Content = "Copied ✓";
                var reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                reset.Tick += (_, _) =>
                {
                    copyBtn.Content = "Copy";
                    reset.Stop();
                };
                reset.Start();
            }
            catch
            {
                // Ignore clipboard lock
            }
        };
        Grid.SetColumn(copyBtn, 1);
        headerGrid.Children.Add(copyBtn);

        var headerBorder = new Border
        {
            Background = CodeHeaderBackground,
            BorderBrush = CodeBorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(7, 7, 0, 0),
            Padding = new Thickness(10, 4, 6, 4),
            Child = headerGrid
        };

        var textBox = new TextBox
        {
            Text = code,
            FontFamily = MonospaceFont,
            FontSize = 11.8,
            Background = Brushes.Transparent,
            Foreground = CodeBlockForeground,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(11, 8, 11, 9),
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true
        };

        var stack = new StackPanel();
        stack.Children.Add(headerBorder);
        stack.Children.Add(textBox);

        var outerBorder = new Border
        {
            Child = stack,
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 6, 0, 6),
            Background = CodeBlockBackground,
            BorderBrush = CodeBorderBrush,
            BorderThickness = new Thickness(1)
        };

        return new BlockUIContainer(outerBorder);
    }

    private static IEnumerable<Inline> ParseInlines(string text)
    {
        var pattern = @"(\*\*(.+?)\*\*)|(\*(.+?)\*)|(`([^`]+?)`)|(\[(.+?)\]\((.+?)\))";
        int lastIndex = 0;
        var inlines = new List<Inline>();

        foreach (Match match in Regex.Matches(text, pattern))
        {
            if (match.Index > lastIndex)
                inlines.Add(new Run(text[lastIndex..match.Index]));

            if (match.Groups[1].Success) // **bold**
            {
                inlines.Add(new Bold(new Run(match.Groups[2].Value)));
            }
            else if (match.Groups[3].Success) // *italic*
            {
                inlines.Add(new Italic(new Run(match.Groups[4].Value)));
            }
            else if (match.Groups[5].Success) // `inline code`
            {
                var codeRun = new Run($" {match.Groups[6].Value} ")
                {
                    FontFamily = MonospaceFont,
                    Background = InlineCodeBackground,
                    Foreground = InlineCodeForeground,
                    FontSize = 11.8
                };
                inlines.Add(codeRun);
            }
            else if (match.Groups[7].Success) // [text](url)
            {
                var linkText = match.Groups[8].Value;
                var url = match.Groups[9].Value;
                var validUri = Uri.TryCreate(url, UriKind.Absolute, out var uri)
                               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    ? uri
                    : null;

                var hyperlink = new Hyperlink(new Run(linkText))
                {
                    NavigateUri = validUri,
                    Foreground = LinkForeground,
                    ToolTip = url
                };
                if (validUri != null)
                {
                    hyperlink.RequestNavigate += (_, e) =>
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = e.Uri.AbsoluteUri,
                                UseShellExecute = true
                            });
                        }
                        catch { /* best-effort */ }
                        e.Handled = true;
                    };
                }
                inlines.Add(hyperlink);
            }

            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < text.Length)
            inlines.Add(new Run(text[lastIndex..]));

        if (inlines.Count == 0)
            inlines.Add(new Run(text));

        return inlines;
    }
}
