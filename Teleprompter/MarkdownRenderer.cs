using System.Text;
using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;

namespace Teleprompter;

/// <summary>
/// Minimal Markdown -> RichTextBlock renderer tuned for reading aloud.
/// Supports: headings, paragraphs, bullet/numbered lists, blockquotes, fenced code,
/// horizontal rules, **bold**, *italic*, `code`, ~~strike~~, ==highlight== and [links](url).
/// </summary>
public static partial class MarkdownRenderer
{
    private static readonly SolidColorBrush TextBrush = new(Color.FromArgb(255, 242, 242, 242));
    private static readonly SolidColorBrush HeadingBrush = new(Color.FromArgb(255, 138, 180, 248));
    private static readonly SolidColorBrush QuoteBrush = new(Color.FromArgb(255, 176, 176, 176));
    private static readonly SolidColorBrush CodeBrush = new(Color.FromArgb(255, 206, 145, 120));
    private static readonly SolidColorBrush HighlightBrush = new(Color.FromArgb(255, 255, 213, 79));
    private static readonly SolidColorBrush RuleBrush = new(Color.FromArgb(255, 90, 90, 90));
    private static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    [GeneratedRegex(@"^(#{1,6})\s+(.*?)\s*#*\s*$")]
    private static partial Regex HeadingRx();

    [GeneratedRegex(@"^([-*_])(\s*\1){2,}\s*$")]
    private static partial Regex RuleRx();

    [GeneratedRegex(@"^[-*+]\s+(.*)$")]
    private static partial Regex BulletRx();

    [GeneratedRegex(@"^(\d+)[.)]\s+(.*)$")]
    private static partial Regex OrderedRx();

    [GeneratedRegex(@"^>\s?(.*)$")]
    private static partial Regex QuoteRx();

    [GeneratedRegex(
        @"!\[[^\]]*\]\([^)]*\)" +                          // image (dropped)
        @"|\*\*(?<b>.+?)\*\*|__(?<b>.+?)__" +              // bold
        @"|(?<!\w)\*(?<i>[^*\s](?:[^*]*?[^*\s])?)\*" +    // *italic*
        @"|(?<!\w)_(?<i>[^_\s](?:[^_]*?[^_\s])?)_(?!\w)" + // _italic_
        @"|`(?<c>[^`]+)`" +                                // code
        @"|~~(?<s>.+?)~~" +                                // strike
        @"|==(?<h>.+?)==" +                                // highlight / cue
        @"|\[(?<l>[^\]]+)\]\([^)]*\)")]                    // link -> text
    private static partial Regex InlineRx();

    public static void Render(Microsoft.UI.Xaml.Controls.RichTextBlock target, string markdown, double size)
    {
        target.Blocks.Clear();
        target.FontSize = size;
        target.LineHeight = size * 1.35;
        target.Foreground = TextBrush;

        // The WinUI TextBox reports line breaks as a lone '\r', so normalize every style.
        var lines = (markdown ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var para = new StringBuilder();
        var code = new StringBuilder();
        bool inCode = false;
        double gap = size * 0.55;

        void FlushPara()
        {
            if (para.Length == 0) return;
            var p = NewPara(gap);
            AddInlines(p.Inlines, para.ToString());
            target.Blocks.Add(p);
            para.Clear();
        }

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var t = line.TrimStart();

            if (t.StartsWith("```") || t.StartsWith("~~~"))
            {
                if (inCode)
                {
                    var p = NewPara(gap);
                    p.Inlines.Add(new Run { Text = code.ToString().TrimEnd('\n'), FontFamily = Mono, Foreground = CodeBrush, FontSize = size * 0.8 });
                    target.Blocks.Add(p);
                    code.Clear();
                    inCode = false;
                }
                else
                {
                    FlushPara();
                    inCode = true;
                }
                continue;
            }

            if (inCode) { code.Append(raw).Append('\n'); continue; }

            if (t.Length == 0) { FlushPara(); continue; }

            int indentLevel = (line.Length - t.Length) / 2;
            Match m;

            if ((m = HeadingRx().Match(t)).Success)
            {
                FlushPara();
                int level = m.Groups[1].Length;
                double scale = level switch { 1 => 1.45, 2 => 1.25, 3 => 1.12, _ => 1.0 };
                var p = NewPara(gap);
                p.FontSize = size * scale;
                p.LineHeight = size * scale * 1.25;
                p.FontWeight = FontWeights.SemiBold;
                p.Foreground = HeadingBrush;
                AddInlines(p.Inlines, m.Groups[2].Value);
                target.Blocks.Add(p);
            }
            else if (RuleRx().IsMatch(t))
            {
                FlushPara();
                var p = NewPara(gap);
                p.Inlines.Add(new Run { Text = "────────────", Foreground = RuleBrush });
                target.Blocks.Add(p);
            }
            else if ((m = BulletRx().Match(t)).Success)
            {
                FlushPara();
                target.Blocks.Add(ListItem("•", m.Groups[1].Value, indentLevel, size, gap));
            }
            else if ((m = OrderedRx().Match(t)).Success)
            {
                FlushPara();
                target.Blocks.Add(ListItem(m.Groups[1].Value + ".", m.Groups[2].Value, indentLevel, size, gap));
            }
            else if ((m = QuoteRx().Match(t)).Success)
            {
                FlushPara();
                var p = NewPara(gap);
                p.Margin = new Thickness(size * 0.8, 0, 0, gap);
                p.Foreground = QuoteBrush;
                p.FontStyle = FontStyle.Italic;
                AddInlines(p.Inlines, m.Groups[1].Value);
                target.Blocks.Add(p);
            }
            else
            {
                if (para.Length > 0) para.Append(' ');
                para.Append(t);
            }
        }

        if (inCode && code.Length > 0)
        {
            var p = NewPara(gap);
            p.Inlines.Add(new Run { Text = code.ToString().TrimEnd('\n'), FontFamily = Mono, Foreground = CodeBrush, FontSize = size * 0.8 });
            target.Blocks.Add(p);
        }
        FlushPara();

        if (target.Blocks.Count == 0)
        {
            var p = NewPara(gap);
            p.Inlines.Add(new Run { Text = "Nothing to show yet — click Edit and paste your script.", Foreground = QuoteBrush });
            target.Blocks.Add(p);
        }
    }

    private static Paragraph NewPara(double gap) => new() { Margin = new Thickness(0, 0, 0, gap), Foreground = TextBrush };

    private static Paragraph ListItem(string marker, string text, int level, double size, double gap)
    {
        double hang = size * 1.1;
        var p = new Paragraph
        {
            Margin = new Thickness(hang + level * size * 1.2, 0, 0, gap * 0.6),
            TextIndent = -hang,
            Foreground = TextBrush,
        };
        p.Inlines.Add(new Run { Text = marker + " ", Foreground = HeadingBrush });
        AddInlines(p.Inlines, text);
        return p;
    }

    private static void AddInlines(InlineCollection inlines, string text)
    {
        int pos = 0;
        foreach (Match m in InlineRx().Matches(text))
        {
            if (m.Index > pos) inlines.Add(new Run { Text = text[pos..m.Index] });
            pos = m.Index + m.Length;

            if (m.Groups["b"].Success)
            {
                var span = new Bold();
                AddInlines(span.Inlines, m.Groups["b"].Value);
                inlines.Add(span);
            }
            else if (m.Groups["i"].Success)
            {
                var span = new Italic();
                AddInlines(span.Inlines, m.Groups["i"].Value);
                inlines.Add(span);
            }
            else if (m.Groups["c"].Success)
            {
                inlines.Add(new Run { Text = m.Groups["c"].Value, FontFamily = Mono, Foreground = CodeBrush });
            }
            else if (m.Groups["s"].Success)
            {
                inlines.Add(new Run { Text = m.Groups["s"].Value, TextDecorations = TextDecorations.Strikethrough, Foreground = QuoteBrush });
            }
            else if (m.Groups["h"].Success)
            {
                var span = new Span { Foreground = HighlightBrush, FontWeight = FontWeights.SemiBold };
                AddInlines(span.Inlines, m.Groups["h"].Value);
                inlines.Add(span);
            }
            else if (m.Groups["l"].Success)
            {
                AddInlines(inlines, m.Groups["l"].Value);
            }
            // image: dropped
        }
        if (pos < text.Length) inlines.Add(new Run { Text = text[pos..] });
    }
}
