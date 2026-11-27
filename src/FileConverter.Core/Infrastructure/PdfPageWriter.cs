using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FileConverter.Core.Infrastructure
{
    internal sealed class PdfPageWriter : IDisposable
    {
        private readonly PdfDocument _document;
        private readonly PageSize _pageSize;
        private readonly PageOrientation _orientation;
        private readonly double _margin;
        private PdfPage? _currentPage;
        private XGraphics? _graphics;
        private double _cursorY;
        private bool _disposed;

        public PdfPageWriter(
            PdfDocument document,
            PageSize pageSize = PageSize.A4,
            PageOrientation orientation = PageOrientation.Portrait,
            double margin = 48.0)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _pageSize = pageSize;
            _orientation = orientation;
            _margin = margin;
            StartNewPage();
        }

        public double ContentWidth
        {
            get
            {
                EnsurePage();
                return _currentPage!.Width.Point - (_margin * 2.0);
            }
        }

        public bool HasContentOnCurrentPage => _cursorY > _margin + 0.1;

        public void StartNewPage()
        {
            _graphics?.Dispose();
            _currentPage = _document.AddPage();
            _currentPage.Size = _pageSize;
            _currentPage.Orientation = _orientation;
            _graphics = XGraphics.FromPdfPage(_currentPage);
            _cursorY = _margin;
        }

        public void AddVerticalSpace(double points)
        {
            EnsurePage();
            if (_cursorY + points > _currentPage!.Height.Point - _margin)
            {
                StartNewPage();
                return;
            }

            _cursorY += points;
        }

        public void WriteParagraph(
            string text,
            XFont font,
            XBrush brush,
            double spacingAfter = 8.0,
            XStringAlignment alignment = XStringAlignment.Near)
        {
            EnsurePage();
            if (string.IsNullOrWhiteSpace(text))
            {
                AddVerticalSpace(font.GetHeight() * 0.6);
                return;
            }

            double lineHeight = font.GetHeight() * 1.25;
            double maxWidth = ContentWidth;
            string[] rawLines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var format = new XStringFormat
            {
                Alignment = alignment,
                LineAlignment = XLineAlignment.Near
            };

            foreach (string rawLine in rawLines)
            {
                IReadOnlyList<string> wrappedLines = WrapLine(rawLine, font, maxWidth);
                foreach (string line in wrappedLines)
                {
                    EnsureSpace(lineHeight);
                    _graphics!.DrawString(
                        line,
                        font,
                        brush,
                        new XRect(_margin, _cursorY, maxWidth, lineHeight),
                        format);
                    _cursorY += lineHeight;
                }
            }

            _cursorY += spacingAfter;
        }

        public void WriteTable(IReadOnlyList<IReadOnlyList<string>> rows, XFont font)
        {
            EnsurePage();
            if (rows.Count == 0)
            {
                return;
            }

            int columnCount = 0;
            foreach (IReadOnlyList<string> row in rows)
            {
                if (row.Count > columnCount)
                {
                    columnCount = row.Count;
                }
            }

            if (columnCount == 0)
            {
                return;
            }

            double cellWidth = ContentWidth / columnCount;
            double cellPadding = 4.0;
            double lineHeight = font.GetHeight() * 1.2;

            for (int r = 0; r < rows.Count; r++)
            {
                IReadOnlyList<string> row = rows[r];
                var cellLines = new List<IReadOnlyList<string>>(columnCount);
                int maxLines = 1;

                for (int c = 0; c < columnCount; c++)
                {
                    string cellText = c < row.Count ? row[c] : string.Empty;
                    IReadOnlyList<string> wrapped = WrapLine(cellText, font, Math.Max(20.0, cellWidth - (cellPadding * 2.0)));
                    cellLines.Add(wrapped);
                    if (wrapped.Count > maxLines)
                    {
                        maxLines = wrapped.Count;
                    }
                }

                double rowHeight = (maxLines * lineHeight) + (cellPadding * 2.0);
                EnsureSpace(rowHeight);

                for (int c = 0; c < columnCount; c++)
                {
                    double x = _margin + (c * cellWidth);
                    var rect = new XRect(x, _cursorY, cellWidth, rowHeight);

                    if (r == 0)
                    {
                        _graphics!.DrawRectangle(XBrushes.WhiteSmoke, rect);
                    }

                    _graphics!.DrawRectangle(XPens.LightGray, rect);

                    double textY = _cursorY + cellPadding;
                    foreach (string line in cellLines[c])
                    {
                        _graphics.DrawString(
                            line,
                            font,
                            XBrushes.Black,
                            new XRect(x + cellPadding, textY, cellWidth - (cellPadding * 2.0), lineHeight),
                            XStringFormats.TopLeft);
                        textY += lineHeight;
                    }
                }

                _cursorY += rowHeight;
            }

            _cursorY += 10.0;
        }

        public void WriteImageBytes(byte[] rawImageBytes, double maxHeightPoints = 320.0)
        {
            EnsurePage();
            if (rawImageBytes == null || rawImageBytes.Length == 0)
            {
                return;
            }

            byte[] pngBytes = SkiaImageHelper.NormalizeToPngBytes(rawImageBytes);
            using (var imageStream = new MemoryStream(pngBytes))
            using (XImage image = XImage.FromStream(imageStream))
            {
                double availableWidth = ContentWidth;
                double availableHeight = Math.Min(maxHeightPoints, _currentPage!.Height.Point - (_margin * 2.0));
                double scale = Math.Min(availableWidth / image.PointWidth, availableHeight / image.PointHeight);
                if (scale > 1.0)
                {
                    scale = 1.0;
                }

                double drawWidth = image.PointWidth * scale;
                double drawHeight = image.PointHeight * scale;

                EnsureSpace(drawHeight + 8.0);
                double x = _margin + ((availableWidth - drawWidth) / 2.0);
                _graphics!.DrawImage(image, x, _cursorY, drawWidth, drawHeight);
                _cursorY += drawHeight + 10.0;
            }
        }

        private void EnsurePage()
        {
            if (_currentPage == null || _graphics == null)
            {
                StartNewPage();
            }
        }

        private void EnsureSpace(double neededHeight)
        {
            EnsurePage();
            if (_cursorY + neededHeight > _currentPage!.Height.Point - _margin)
            {
                StartNewPage();
            }
        }

        private IReadOnlyList<string> WrapLine(string line, XFont font, double maxWidth)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(line))
            {
                result.Add(string.Empty);
                return result;
            }

            string[] words = line.Split(' ');
            string current = string.Empty;

            foreach (string word in words)
            {
                string candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
                if (_graphics!.MeasureString(candidate, font).Width <= maxWidth)
                {
                    current = candidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current))
                    {
                        result.Add(current);
                    }

                    if (_graphics.MeasureString(word, font).Width <= maxWidth)
                    {
                        current = word;
                    }
                    else
                    {
                        current = SplitLongWord(word, font, maxWidth, result);
                    }
                }
            }

            if (!string.IsNullOrEmpty(current))
            {
                result.Add(current);
            }

            return result;
        }

        private string SplitLongWord(string word, XFont font, double maxWidth, ICollection<string> outputLines)
        {
            string chunk = string.Empty;
            foreach (char ch in word)
            {
                string candidate = chunk + ch;
                if (_graphics!.MeasureString(candidate, font).Width <= maxWidth)
                {
                    chunk = candidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        outputLines.Add(chunk);
                    }
                    chunk = ch.ToString();
                }
            }

            return chunk;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _graphics?.Dispose();
            _graphics = null;
            _disposed = true;
        }
    }
}
