using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;

namespace LunaStore.App.Services
{
    public static class Markdown
    {
        public static void Render(RichTextBlock block, string text)
        {
            block.Blocks.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var lines = text.Replace("\r\n", "\n").Split('\n');
            var list = new List<string>();
            var quote = new List<string>();
            Paragraph para = null;
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();
                if (string.IsNullOrWhiteSpace(line))
                {
                    FlushList(block, list);
                    FlushQuote(block, quote);
                    para = null;
                    continue;
                }

                if (line.StartsWith("- ") || line.StartsWith("* "))
                {
                    FlushQuote(block, quote);
                    list.Add(line.Substring(2).Trim());
                    para = null;
                    continue;
                }

                if (line.StartsWith("> "))
                {
                    FlushList(block, list);
                    quote.Add(line.Substring(2).Trim());
                    para = null;
                    continue;
                }

                FlushList(block, list);
                FlushQuote(block, quote);

                var m = Regex.Match(line, "^(#{1,3})\\s+(.*)$");
                if (m.Success)
                {
                    var p = new Paragraph { Margin = new Thickness(0, 4, 0, 4) };
                    var bold = new Bold();
                    AddInlines(bold.Inlines, m.Groups[2].Value.Trim(), false);
                    p.Inlines.Add(bold);
                    block.Blocks.Add(p);
                    para = null;
                    continue;
                }

                if (para == null)
                {
                    para = new Paragraph { Margin = new Thickness(0, 0, 0, 6) };
                    block.Blocks.Add(para);
                }
                else
                {
                    para.Inlines.Add(new LineBreak());
                }
                AddInlines(para.Inlines, line, false);
            }

            FlushList(block, list);
            FlushQuote(block, quote);
        }

        static void FlushQuote(RichTextBlock block, List<string> lines)
        {
            if (lines.Count == 0)
            {
                return;
            }

            var first = lines[0];
            var m = Regex.Match(first, @"^\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*$", RegexOptions.IgnoreCase);
            string label = null;
            var start = 0;
            if (m.Success)
            {
                label = m.Groups[1].Value.ToUpperInvariant();
                start = 1;
            }

            var p = new Paragraph { Margin = new Thickness(8, 4, 0, 4) };
            if (label != null)
            {
                var b = new Bold();
                b.Inlines.Add(new Run { Text = label });
                p.Inlines.Add(b);
            }

            var hasContent = false;
            for (var i = start; i < lines.Count; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }
                if (label != null || hasContent)
                {
                    p.Inlines.Add(new LineBreak());
                }
                AddInlines(p.Inlines, line, label == null);
                hasContent = true;
            }

            if (hasContent || label != null)
            {
                block.Blocks.Add(p);
            }

            lines.Clear();
        }

        static void FlushList(RichTextBlock block, List<string> items)
        {
            if (items.Count == 0)
            {
                return;
            }

            foreach (var item in items)
            {
                var p = new Paragraph { Margin = new Thickness(0, 0, 0, 2) };
                p.Inlines.Add(new Run { Text = "\u2022 " });
                AddInlines(p.Inlines, item, false);
                block.Blocks.Add(p);
            }
            items.Clear();
        }

        static void AddInlines(InlineCollection inlines, string text, bool italic)
        {
            var i = 0;
            while (i < text.Length)
            {
                var bold = text.IndexOf("**", i, StringComparison.Ordinal);
                var link = text.IndexOf('[', i);
                var next = MinPos(bold, link);
                if (next < 0)
                {
                    inlines.Add(MakeRun(text.Substring(i), italic, false));
                    break;
                }

                if (next > i)
                {
                    inlines.Add(MakeRun(text.Substring(i, next - i), italic, false));
                }

                if (next == bold)
                {
                    var end = text.IndexOf("**", bold + 2, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        inlines.Add(MakeRun(text.Substring(i), italic, false));
                        break;
                    }
                    inlines.Add(MakeRun(text.Substring(bold + 2, end - bold - 2), italic, true));
                    i = end + 2;
                    continue;
                }

                var close = text.IndexOf(']', link + 1);
                if (close > link && close + 1 < text.Length && text[close + 1] == '(')
                {
                    var end = text.IndexOf(')', close + 2);
                    if (end > close + 2)
                    {
                        var labelText = text.Substring(link + 1, close - link - 1);
                        var url = text.Substring(close + 2, end - close - 2);
                        var hl = new Hyperlink();
                        hl.Inlines.Add(MakeRun(labelText, italic, false));
                        Uri uri;
                        if (Uri.TryCreate(url, UriKind.Absolute, out uri))
                        {
                            var targetUrl = url;
                            hl.Click += async (s, e) => { try { await Ui.OpenUrlAsync(targetUrl); } catch { } };
                        }
                        inlines.Add(hl);
                        i = end + 1;
                        continue;
                    }
                }

                inlines.Add(MakeRun("[", italic, false));
                i = link + 1;
            }
        }

        static Inline MakeRun(string text, bool italic, bool bold)
        {
            Inline inline = new Run { Text = text };
            if (bold)
            {
                var b = new Bold();
                b.Inlines.Add(new Run { Text = text });
                inline = b;
            }
            if (italic)
            {
                var span = new Italic();
                span.Inlines.Add(inline);
                return span;
            }
            return inline;
        }

        static int MinPos(int a, int b)
        {
            if (a < 0) return b;
            if (b < 0) return a;
            return Math.Min(a, b);
        }
    }
}
