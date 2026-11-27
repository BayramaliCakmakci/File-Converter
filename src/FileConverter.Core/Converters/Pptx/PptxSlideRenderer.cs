using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using FileConverter.Core.Infrastructure;
using PdfSharp.Drawing;
using DrawingBlip = DocumentFormat.OpenXml.Drawing.Blip;
using DrawingBlipFill = DocumentFormat.OpenXml.Drawing.BlipFill;
using DrawingParagraph = DocumentFormat.OpenXml.Drawing.Paragraph;
using DrawingRun = DocumentFormat.OpenXml.Drawing.Run;
using DrawingTable = DocumentFormat.OpenXml.Drawing.Table;
using DrawingTableCell = DocumentFormat.OpenXml.Drawing.TableCell;
using DrawingTableRow = DocumentFormat.OpenXml.Drawing.TableRow;
using DrawingText = DocumentFormat.OpenXml.Drawing.Text;
using PresentationConnectionShape = DocumentFormat.OpenXml.Presentation.ConnectionShape;
using PresentationGraphicFrame = DocumentFormat.OpenXml.Presentation.GraphicFrame;
using PresentationGroupShape = DocumentFormat.OpenXml.Presentation.GroupShape;
using PresentationPicture = DocumentFormat.OpenXml.Presentation.Picture;
using PresentationShape = DocumentFormat.OpenXml.Presentation.Shape;
using PresentationTextBody = DocumentFormat.OpenXml.Presentation.TextBody;
using DrawingChart = DocumentFormat.OpenXml.Drawing.Charts.Chart;
using DrawingChartRef = DocumentFormat.OpenXml.Drawing.Charts.ChartReference;
using DiagramRelIds = DocumentFormat.OpenXml.Drawing.Diagrams.RelationshipIds;
using PresentationShapeStyle = DocumentFormat.OpenXml.Presentation.ShapeStyle;

namespace FileConverter.Core.Converters.Pptx
{
    internal sealed class PptxSlideRenderer
    {
        private const double EmusPerPoint = 12700.0;

        private readonly PptxColorResolver _colorResolver;
        private readonly double _slideWidthPt;
        private readonly double _slideHeightPt;

        public PptxSlideRenderer(PptxColorResolver colorResolver, double slideWidthPt, double slideHeightPt)
        {
            _colorResolver = colorResolver ?? throw new ArgumentNullException(nameof(colorResolver));
            _slideWidthPt = slideWidthPt;
            _slideHeightPt = slideHeightPt;
        }

        public void RenderSlide(SlidePart slidePart, XGraphics graphics)
        {
            Slide? slide = slidePart.Slide;
            if (slide == null)
            {
                return;
            }

            SlideLayoutPart? layoutPart = slidePart.SlideLayoutPart;
            SlideMasterPart? masterPart = layoutPart?.SlideMasterPart;

            RenderBackground(slidePart, layoutPart, masterPart, graphics);

            bool showMasterShapes = slide.ShowMasterShapes == null || slide.ShowMasterShapes.Value;
            if (showMasterShapes)
            {
                if (masterPart?.SlideMaster?.CommonSlideData?.ShapeTree != null)
                {
                    RenderShapeTree(
                        masterPart.SlideMaster.CommonSlideData.ShapeTree,
                        masterPart,
                        null,
                        null,
                        graphics,
                        TransformContext.Identity,
                        skipPlaceholders: true);
                }

                bool layoutShowMaster = layoutPart?.SlideLayout?.ShowMasterShapes == null
                                        || layoutPart.SlideLayout.ShowMasterShapes.Value;
                if (layoutShowMaster && layoutPart?.SlideLayout?.CommonSlideData?.ShapeTree != null)
                {
                    RenderShapeTree(
                        layoutPart.SlideLayout.CommonSlideData.ShapeTree,
                        layoutPart,
                        null,
                        masterPart,
                        graphics,
                        TransformContext.Identity,
                        skipPlaceholders: true);
                }
            }

            ShapeTree? slideTree = slide.CommonSlideData?.ShapeTree;
            if (slideTree != null)
            {
                RenderShapeTree(
                    slideTree,
                    slidePart,
                    layoutPart,
                    masterPart,
                    graphics,
                    TransformContext.Identity,
                    skipPlaceholders: false);
            }
        }

        private void RenderBackground(
            SlidePart slidePart,
            SlideLayoutPart? layoutPart,
            SlideMasterPart? masterPart,
            XGraphics graphics)
        {
            var slideRect = new XRect(0, 0, _slideWidthPt, _slideHeightPt);
            graphics.DrawRectangle(XBrushes.White, slideRect);

            if (TryDrawBackgroundFrom(slidePart.Slide?.CommonSlideData?.Background, slidePart, graphics, slideRect))
            {
                return;
            }

            if (TryDrawBackgroundFrom(layoutPart?.SlideLayout?.CommonSlideData?.Background, layoutPart, graphics, slideRect))
            {
                return;
            }

            TryDrawBackgroundFrom(masterPart?.SlideMaster?.CommonSlideData?.Background, masterPart, graphics, slideRect);
        }

        private bool TryDrawBackgroundFrom(
            Background? background,
            OpenXmlPart? ownerPart,
            XGraphics graphics,
            XRect slideRect)
        {
            if (background == null)
            {
                return false;
            }

            BackgroundProperties? bgProps = background.BackgroundProperties;
            if (bgProps != null)
            {
                SolidFill? solid = bgProps.GetFirstChild<SolidFill>();
                XColor? solidColor = _colorResolver.ResolveSolidFill(solid);
                if (solidColor.HasValue)
                {
                    graphics.DrawRectangle(new XSolidBrush(solidColor.Value), slideRect);
                    return true;
                }

                GradientFill? gradient = bgProps.GetFirstChild<GradientFill>();
                XColor? gradColor = _colorResolver.ResolveGradientPrimaryColor(gradient);
                if (gradColor.HasValue)
                {
                    graphics.DrawRectangle(new XSolidBrush(gradColor.Value), slideRect);
                    return true;
                }

                DrawingBlipFill? blipFill = bgProps.GetFirstChild<DrawingBlipFill>();
                if (blipFill?.Blip?.Embed?.Value != null && ownerPart != null)
                {
                    if (TryDrawImageByRelId(ownerPart, blipFill.Blip.Embed.Value, slideRect, graphics, preserveAspect: false))
                    {
                        return true;
                    }
                }
            }

            BackgroundStyleReference? bgRef = background.BackgroundStyleReference;
            if (bgRef != null)
            {
                XColor? refColor = ResolveColorFromContainer(bgRef);
                if (refColor.HasValue)
                {
                    graphics.DrawRectangle(new XSolidBrush(refColor.Value), slideRect);
                    return true;
                }
            }

            return false;
        }

        private void RenderShapeTree(
            OpenXmlCompositeElement container,
            OpenXmlPart ownerPart,
            SlideLayoutPart? layoutPart,
            SlideMasterPart? masterPart,
            XGraphics graphics,
            TransformContext transform,
            bool skipPlaceholders)
        {
            foreach (OpenXmlElement element in container.ChildElements)
            {
                if (element is AlternateContent altContent)
                {
                    OpenXmlCompositeElement? branch = (OpenXmlCompositeElement?)altContent.GetFirstChild<AlternateContentChoice>()
                                                      ?? altContent.GetFirstChild<AlternateContentFallback>();
                    if (branch != null)
                    {
                        RenderShapeTree(branch, ownerPart, layoutPart, masterPart, graphics, transform, skipPlaceholders);
                    }
                    continue;
                }

                if (element is PresentationGroupShape groupShape)
                {
                    RenderGroupShape(groupShape, ownerPart, layoutPart, masterPart, graphics, transform, skipPlaceholders);
                }
                else if (element is PresentationShape shape)
                {
                    if (skipPlaceholders && IsPlaceholder(shape))
                    {
                        continue;
                    }

                    RenderShape(shape, ownerPart, layoutPart, masterPart, graphics, transform);
                }
                else if (element is PresentationPicture picture)
                {
                    RenderPicture(picture, ownerPart, graphics, transform);
                }
                else if (element is PresentationConnectionShape connector)
                {
                    RenderConnector(connector, graphics, transform);
                }
                else if (element is PresentationGraphicFrame graphicFrame)
                {
                    RenderGraphicFrame(graphicFrame, ownerPart, graphics, transform);
                }
            }
        }

        private void RenderGroupShape(
            PresentationGroupShape groupShape,
            OpenXmlPart ownerPart,
            SlideLayoutPart? layoutPart,
            SlideMasterPart? masterPart,
            XGraphics graphics,
            TransformContext parentTransform,
            bool skipPlaceholders)
        {
            TransformGroup? xfrm = groupShape.GroupShapeProperties?.TransformGroup;
            TransformContext childTransform = parentTransform;

            if (xfrm?.Offset != null && xfrm.Extents != null)
            {
                double gx = (xfrm.Offset.X?.Value ?? 0L) / EmusPerPoint;
                double gy = (xfrm.Offset.Y?.Value ?? 0L) / EmusPerPoint;
                double gw = (xfrm.Extents.Cx?.Value ?? 0L) / EmusPerPoint;
                double gh = (xfrm.Extents.Cy?.Value ?? 0L) / EmusPerPoint;

                double chX = (xfrm.ChildOffset?.X?.Value ?? 0L) / EmusPerPoint;
                double chY = (xfrm.ChildOffset?.Y?.Value ?? 0L) / EmusPerPoint;
                double chW = (xfrm.ChildExtents?.Cx?.Value ?? 0L) / EmusPerPoint;
                double chH = (xfrm.ChildExtents?.Cy?.Value ?? 0L) / EmusPerPoint;

                XRect mappedGroup = parentTransform.MapRect(gx, gy, gw, gh);
                if (chW > 0 && chH > 0)
                {
                    double scaleX = mappedGroup.Width / chW;
                    double scaleY = mappedGroup.Height / chH;
                    childTransform = new TransformContext(
                        mappedGroup.X - (chX * scaleX),
                        mappedGroup.Y - (chY * scaleY),
                        scaleX,
                        scaleY);
                }
                else
                {
                    childTransform = new TransformContext(mappedGroup.X, mappedGroup.Y, parentTransform.ScaleX, parentTransform.ScaleY);
                }
            }

            RenderShapeTree(groupShape, ownerPart, layoutPart, masterPart, graphics, childTransform, skipPlaceholders);
        }

        private void RenderShape(
            PresentationShape shape,
            OpenXmlPart ownerPart,
            SlideLayoutPart? layoutPart,
            SlideMasterPart? masterPart,
            XGraphics graphics,
            TransformContext transform)
        {
            XRect? bounds = ResolveShapeBounds(shape, layoutPart, masterPart, transform);
            if (!bounds.HasValue || bounds.Value.Width <= 0.5 || bounds.Value.Height <= 0.5)
            {
                return;
            }

            XRect rect = bounds.Value;
            DocumentFormat.OpenXml.Presentation.ShapeProperties? spPr = shape.ShapeProperties;

            DrawShapeGeometry(shape, spPr, ownerPart, rect, graphics);

            if (shape.TextBody != null)
            {
                bool isTitle = IsTitlePlaceholder(shape);
                bool hasDarkFill = IsShapeFillDark(spPr, shape.ShapeStyle);
                XColor defaultTextColor = hasDarkFill ? XColors.White : XColors.Black;
                RenderTextBody(shape.TextBody, rect, graphics, isTitle, defaultTextColor);
            }
        }

        private void DrawShapeGeometry(
            PresentationShape shape,
            DocumentFormat.OpenXml.Presentation.ShapeProperties? spPr,
            OpenXmlPart ownerPart,
            XRect rect,
            XGraphics graphics)
        {
            bool explicitNoFill = spPr?.GetFirstChild<NoFill>() != null;
            XBrush? fillBrush = null;

            if (!explicitNoFill)
            {
                DrawingBlipFill? blipFill = spPr?.GetFirstChild<DrawingBlipFill>();
                if (blipFill?.Blip?.Embed?.Value != null)
                {
                    TryDrawImageByRelId(ownerPart, blipFill.Blip.Embed.Value, rect, graphics, preserveAspect: false);
                }
                else
                {
                    XColor? fillColor = _colorResolver.ResolveSolidFill(spPr?.GetFirstChild<SolidFill>())
                                        ?? _colorResolver.ResolveGradientPrimaryColor(spPr?.GetFirstChild<GradientFill>());

                    if (!fillColor.HasValue && shape.ShapeStyle?.FillReference != null &&
                        shape.ShapeStyle.FillReference.Index != null && shape.ShapeStyle.FillReference.Index.Value > 0)
                    {
                        fillColor = ResolveColorFromContainer(shape.ShapeStyle.FillReference);
                    }

                    if (fillColor.HasValue)
                    {
                        fillBrush = new XSolidBrush(fillColor.Value);
                    }
                }
            }

            XPen? outlinePen = ResolveOutlinePen(spPr?.GetFirstChild<Outline>(), shape.ShapeStyle);

            if (fillBrush == null && outlinePen == null)
            {
                return;
            }

            string preset = spPr?.GetFirstChild<PresetGeometry>()?.Preset?.InnerText ?? "rect";
            switch (preset.ToLowerInvariant())
            {
                case "ellipse":
                    DrawEllipse(graphics, fillBrush, outlinePen, rect);
                    break;
                case "roundrect":
                    double radius = Math.Min(rect.Width, rect.Height) * 0.15;
                    DrawRoundedRect(graphics, fillBrush, outlinePen, rect, radius);
                    break;
                case "line":
                case "straightconnector1":
                    if (outlinePen != null)
                    {
                        graphics.DrawLine(outlinePen, rect.Left, rect.Top, rect.Right, rect.Bottom);
                    }
                    break;
                case "triangle":
                case "rtriangle":
                    XPoint[] tri =
                    {
                        new XPoint(rect.Left + rect.Width / 2.0, rect.Top),
                        new XPoint(rect.Right, rect.Bottom),
                        new XPoint(rect.Left, rect.Bottom)
                    };
                    DrawPolygon(graphics, fillBrush, outlinePen, tri);
                    break;
                case "rightarrow":
                    XPoint[] rightArrow =
                    {
                        new XPoint(rect.Left, rect.Top + rect.Height * 0.25),
                        new XPoint(rect.Left + rect.Width * 0.65, rect.Top + rect.Height * 0.25),
                        new XPoint(rect.Left + rect.Width * 0.65, rect.Top),
                        new XPoint(rect.Right, rect.Top + rect.Height * 0.5),
                        new XPoint(rect.Left + rect.Width * 0.65, rect.Bottom),
                        new XPoint(rect.Left + rect.Width * 0.65, rect.Top + rect.Height * 0.75),
                        new XPoint(rect.Left, rect.Top + rect.Height * 0.75)
                    };
                    DrawPolygon(graphics, fillBrush, outlinePen, rightArrow);
                    break;
                default:
                    DrawRectangle(graphics, fillBrush, outlinePen, rect);
                    break;
            }
        }

        private void RenderPicture(
            PresentationPicture picture,
            OpenXmlPart ownerPart,
            XGraphics graphics,
            TransformContext transform)
        {
            Transform2D? xfrm = picture.ShapeProperties?.Transform2D;
            XRect? bounds = ReadTransformRect(xfrm, transform);
            if (!bounds.HasValue || bounds.Value.Width <= 0.5 || bounds.Value.Height <= 0.5)
            {
                return;
            }

            string? embedId = picture.BlipFill?.Blip?.Embed?.Value;
            if (string.IsNullOrEmpty(embedId))
            {
                embedId = picture.Descendants<DrawingBlip>()
                    .Select(b => b.Embed?.Value)
                    .FirstOrDefault(id => !string.IsNullOrEmpty(id));
            }

            if (!string.IsNullOrEmpty(embedId))
            {
                TryDrawImageByRelId(ownerPart, embedId, bounds.Value, graphics, preserveAspect: false);
            }

            XPen? borderPen = ResolveOutlinePen(picture.ShapeProperties?.GetFirstChild<Outline>(), null);
            if (borderPen != null)
            {
                graphics.DrawRectangle(borderPen, bounds.Value);
            }
        }

        private void RenderConnector(
            PresentationConnectionShape connector,
            XGraphics graphics,
            TransformContext transform)
        {
            Transform2D? xfrm = connector.ShapeProperties?.Transform2D;
            XRect? bounds = ReadTransformRect(xfrm, transform);
            if (!bounds.HasValue)
            {
                return;
            }

            XPen pen = ResolveOutlinePen(connector.ShapeProperties?.GetFirstChild<Outline>(), connector.ShapeStyle)
                       ?? new XPen(XColors.DimGray, 1.0);

            bool flipH = xfrm?.HorizontalFlip != null && xfrm.HorizontalFlip.Value;
            bool flipV = xfrm?.VerticalFlip != null && xfrm.VerticalFlip.Value;

            double x1 = flipH ? bounds.Value.Right : bounds.Value.Left;
            double x2 = flipH ? bounds.Value.Left : bounds.Value.Right;
            double y1 = flipV ? bounds.Value.Bottom : bounds.Value.Top;
            double y2 = flipV ? bounds.Value.Top : bounds.Value.Bottom;

            graphics.DrawLine(pen, x1, y1, x2, y2);
        }

        private void RenderGraphicFrame(
            PresentationGraphicFrame frame,
            OpenXmlPart ownerPart,
            XGraphics graphics,
            TransformContext transform)
        {
            XRect? bounds = ReadTransformRect(frame.Transform, transform);
            if (!bounds.HasValue || bounds.Value.Width <= 1.0 || bounds.Value.Height <= 1.0)
            {
                return;
            }

            XRect rect = bounds.Value;

            DrawingTable? table = frame.Descendants<DrawingTable>().FirstOrDefault();
            if (table != null)
            {
                RenderTable(table, rect, graphics);
                return;
            }

            DrawingChartRef? chartRef = frame.Descendants<DrawingChartRef>().FirstOrDefault();
            if (chartRef?.Id?.Value != null && ownerPart.GetPartById(chartRef.Id.Value) is ChartPart chartPart)
            {
                RenderChart(chartPart, rect, graphics);
                return;
            }

            DiagramRelIds? diagramRelIds = frame.Descendants<DiagramRelIds>().FirstOrDefault();
            if (diagramRelIds != null)
            {
                RenderSmartArt(diagramRelIds, ownerPart, rect, graphics);
            }
        }

        private void RenderTable(DrawingTable table, XRect rect, XGraphics graphics)
        {
            List<DrawingTableRow> rows = table.Elements<DrawingTableRow>().ToList();
            if (rows.Count == 0)
            {
                return;
            }

            List<double> colWidths = table.TableGrid?.Elements<GridColumn>()
                .Select(c => (c.Width?.Value ?? 0L) / EmusPerPoint)
                .ToList() ?? new List<double>();

            int maxCols = Math.Max(colWidths.Count, rows.Max(r => r.Elements<DrawingTableCell>().Count()));
            if (maxCols == 0)
            {
                return;
            }

            if (colWidths.Count < maxCols || colWidths.Sum() <= 0)
            {
                colWidths = Enumerable.Repeat(rect.Width / maxCols, maxCols).ToList();
            }
            else
            {
                double scaleX = rect.Width / colWidths.Sum();
                colWidths = colWidths.Select(w => w * scaleX).ToList();
            }

            List<double> rowHeights = rows.Select(r => Math.Max(18.0, (r.Height?.Value ?? 0L) / EmusPerPoint)).ToList();
            double totalRowH = rowHeights.Sum();
            if (totalRowH > rect.Height && totalRowH > 0)
            {
                double scaleY = rect.Height / totalRowH;
                rowHeights = rowHeights.Select(h => Math.Max(14.0, h * scaleY)).ToList();
            }

            double currentY = rect.Top;
            var borderPen = new XPen(XColor.FromArgb(180, 190, 205), 0.75);

            for (int r = 0; r < rows.Count; r++)
            {
                double rowH = rowHeights[r];
                List<DrawingTableCell> cells = rows[r].Elements<DrawingTableCell>().ToList();
                double currentX = rect.Left;

                for (int c = 0; c < cells.Count && c < colWidths.Count; c++)
                {
                    DrawingTableCell cell = cells[c];
                    int gridSpan = Math.Max(1, cell.GridSpan?.Value ?? 1);
                    double cellWidth = 0;
                    for (int s = 0; s < gridSpan && (c + s) < colWidths.Count; s++)
                    {
                        cellWidth += colWidths[c + s];
                    }

                    bool isMergedContinuation = (cell.HorizontalMerge != null && cell.HorizontalMerge.Value)
                                                || (cell.VerticalMerge != null && cell.VerticalMerge.Value);

                    if (!isMergedContinuation)
                    {
                        var cellRect = new XRect(currentX, currentY, cellWidth, rowH);
                        XColor? cellFill = _colorResolver.ResolveSolidFill(cell.TableCellProperties?.GetFirstChild<SolidFill>());
                        if (!cellFill.HasValue && r == 0)
                        {
                            cellFill = XColor.FromArgb(232, 238, 248);
                        }

                        if (cellFill.HasValue)
                        {
                            graphics.DrawRectangle(new XSolidBrush(cellFill.Value), cellRect);
                        }

                        graphics.DrawRectangle(borderPen, cellRect);

                        if (cell.TextBody != null)
                        {
                            bool darkCell = cellFill.HasValue && IsColorDark(cellFill.Value);
                            RenderDrawingTextBody(
                                cell.TextBody,
                                cellRect,
                                graphics,
                                defaultFontSize: 10.0,
                                defaultBold: r == 0,
                                defaultColor: darkCell ? XColors.White : XColors.Black);
                        }
                    }

                    currentX += colWidths[c];
                }

                currentY += rowH;
            }
        }

        private void RenderChart(ChartPart chartPart, XRect rect, XGraphics graphics)
        {
            graphics.DrawRectangle(new XPen(XColors.LightGray, 0.8), new XSolidBrush(XColor.FromArgb(250, 251, 253)), rect);

            DrawingChart? chart = chartPart.ChartSpace?.GetFirstChild<DrawingChart>();
            if (chart == null)
            {
                return;
            }

            string title = string.Concat(chart.Title?.Descendants<DrawingText>().Select(t => t.Text) ?? Enumerable.Empty<string>()).Trim();
            double plotTop = rect.Top + 10.0;
            if (!string.IsNullOrWhiteSpace(title))
            {
                var titleFont = new XFont("Segoe UI", 12.0, XFontStyleEx.Bold);
                graphics.DrawString(title, titleFont, XBrushes.Black, new XRect(rect.Left + 8, plotTop, rect.Width - 16, 18), XStringFormats.TopCenter);
                plotTop += 22.0;
            }

            var points = ExtractChartPoints(chart);
            if (points.Count == 0)
            {
                var infoFont = new XFont("Segoe UI", 10.0, XFontStyleEx.Italic);
                graphics.DrawString("[Grafik içeriği]", infoFont, XBrushes.Gray, rect, XStringFormats.Center);
                return;
            }

            double maxVal = points.Max(p => Math.Abs(p.Value));
            if (maxVal <= 0)
            {
                maxVal = 1.0;
            }

            double plotLeft = rect.Left + 16.0;
            double plotWidth = Math.Max(20.0, rect.Width - 32.0);
            double plotBottom = rect.Bottom - 26.0;
            double plotHeight = Math.Max(20.0, plotBottom - plotTop - 16.0);

            graphics.DrawLine(new XPen(XColors.Gray, 0.8), plotLeft, plotBottom, plotLeft + plotWidth, plotBottom);

            int count = Math.Min(points.Count, 12);
            double slotWidth = plotWidth / count;
            double barWidth = Math.Max(8.0, slotWidth * 0.58);
            var labelFont = new XFont("Segoe UI", 8.0, XFontStyleEx.Regular);
            var valueFont = new XFont("Segoe UI", 7.5, XFontStyleEx.Bold);
            var barBrush = new XSolidBrush(XColor.FromArgb(68, 114, 196));

            for (int i = 0; i < count; i++)
            {
                (string label, double val) = points[i];
                double barH = (Math.Max(0, val) / maxVal) * plotHeight;
                double barX = plotLeft + (i * slotWidth) + ((slotWidth - barWidth) / 2.0);
                double barY = plotBottom - barH;

                graphics.DrawRectangle(barBrush, new XRect(barX, barY, barWidth, barH));
                graphics.DrawString(
                    val.ToString("0.##", CultureInfo.InvariantCulture),
                    valueFont,
                    XBrushes.Black,
                    new XRect(barX - 4, barY - 12, barWidth + 8, 12),
                    XStringFormats.TopCenter);
                graphics.DrawString(
                    Truncate(label, 14),
                    labelFont,
                    XBrushes.Black,
                    new XRect(plotLeft + (i * slotWidth), plotBottom + 3, slotWidth, 16),
                    XStringFormats.TopCenter);
            }
        }

        private static List<(string Label, double Value)> ExtractChartPoints(DrawingChart chart)
        {
            var result = new List<(string Label, double Value)>();
            PlotArea? plotArea = chart.PlotArea;
            if (plotArea == null)
            {
                return result;
            }

            List<string> categories = plotArea.Descendants<StringCache>().FirstOrDefault()?
                .Elements<StringPoint>()
                .OrderBy(p => p.Index?.Value ?? 0U)
                .Select(p => p.NumericValue?.Text ?? string.Empty)
                .ToList() ?? new List<string>();

            List<double> values = plotArea.Descendants<NumberingCache>().FirstOrDefault()?
                .Elements<NumericPoint>()
                .OrderBy(p => p.Index?.Value ?? 0U)
                .Select(p => double.TryParse(p.NumericValue?.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0.0)
                .ToList() ?? new List<double>();

            for (int i = 0; i < values.Count; i++)
            {
                string label = i < categories.Count ? categories[i] : $"#{i + 1}";
                result.Add((label, values[i]));
            }

            return result;
        }

        private void RenderSmartArt(DiagramRelIds relIds, OpenXmlPart ownerPart, XRect rect, XGraphics graphics)
        {
            string? dataRelId = relIds.DataPart?.Value;
            if (string.IsNullOrEmpty(dataRelId))
            {
                return;
            }

            if (ownerPart.GetPartById(dataRelId) is DiagramDataPart dataPart && dataPart.DataModelRoot != null)
            {
                List<string> labels = dataPart.DataModelRoot
                    .Descendants<DrawingText>()
                    .Select(t => t.Text?.Trim() ?? string.Empty)
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct()
                    .ToList();

                if (labels.Count == 0)
                {
                    return;
                }

                double gap = 8.0;
                double boxWidth = (rect.Width - (gap * (labels.Count - 1))) / labels.Count;
                double boxHeight = Math.Min(rect.Height, 90.0);
                double top = rect.Top + ((rect.Height - boxHeight) / 2.0);
                var fillBrush = new XSolidBrush(XColor.FromArgb(232, 240, 254));
                var borderPen = new XPen(XColor.FromArgb(68, 114, 196), 1.0);
                var font = new XFont("Segoe UI", 10.0, XFontStyleEx.Bold);

                for (int i = 0; i < labels.Count; i++)
                {
                    var box = new XRect(rect.Left + i * (boxWidth + gap), top, boxWidth, boxHeight);
                    DrawRoundedRect(graphics, fillBrush, borderPen, box, 8.0);
                    DrawWrappedTextInRect(graphics, labels[i], font, XBrushes.Black, box, XStringAlignment.Center, top + 8.0);
                }
            }
        }

        private void RenderTextBody(
            PresentationTextBody textBody,
            XRect bounds,
            XGraphics graphics,
            bool isTitle,
            XColor defaultColor)
        {
            RenderParagraphs(
                textBody.Elements<DrawingParagraph>().ToList(),
                textBody.BodyProperties,
                bounds,
                graphics,
                isTitle ? 26.0 : 14.0,
                isTitle,
                defaultColor);
        }

        private void RenderDrawingTextBody(
            DocumentFormat.OpenXml.Drawing.TextBody textBody,
            XRect bounds,
            XGraphics graphics,
            double defaultFontSize,
            bool defaultBold,
            XColor defaultColor)
        {
            RenderParagraphs(
                textBody.Elements<DrawingParagraph>().ToList(),
                textBody.BodyProperties,
                bounds,
                graphics,
                defaultFontSize,
                defaultBold,
                defaultColor);
        }

        private void RenderParagraphs(
            IReadOnlyList<DrawingParagraph> paragraphs,
            BodyProperties? bodyProps,
            XRect bounds,
            XGraphics graphics,
            double defaultFontSize,
            bool defaultBold,
            XColor defaultColor)
        {
            if (paragraphs.Count == 0)
            {
                return;
            }

            double padL = (bodyProps?.LeftInset?.Value ?? 91440) / EmusPerPoint;
            double padR = (bodyProps?.RightInset?.Value ?? 91440) / EmusPerPoint;
            double padT = (bodyProps?.TopInset?.Value ?? 45720) / EmusPerPoint;
            double padB = (bodyProps?.BottomInset?.Value ?? 45720) / EmusPerPoint;

            padL = Math.Min(padL, bounds.Width * 0.2);
            padR = Math.Min(padR, bounds.Width * 0.2);
            padT = Math.Min(padT, bounds.Height * 0.2);
            padB = Math.Min(padB, bounds.Height * 0.2);

            double contentX = bounds.Left + padL;
            double contentWidth = Math.Max(10.0, bounds.Width - padL - padR);
            double maxY = bounds.Bottom - padB;
            double cursorY = bounds.Top + padT;

            foreach (DrawingParagraph paragraph in paragraphs)
            {
                string rawText = string.Concat(paragraph.Descendants<DrawingText>().Select(t => t.Text));
                if (string.IsNullOrWhiteSpace(rawText))
                {
                    cursorY += defaultFontSize * 0.6;
                    continue;
                }

                DrawingRun? firstRun = paragraph.Elements<DrawingRun>().FirstOrDefault();
                TextCharacterPropertiesType? rPr = (TextCharacterPropertiesType?)firstRun?.RunProperties
                                                   ?? paragraph.ParagraphProperties?.GetFirstChild<DefaultRunProperties>();

                double fontSize = rPr?.FontSize != null ? rPr.FontSize.Value / 100.0 : defaultFontSize;
                fontSize = Math.Max(7.0, Math.Min(fontSize, 64.0));

                bool isBold = rPr?.Bold != null ? rPr.Bold.Value : defaultBold;
                bool isItalic = rPr?.Italic != null && rPr.Italic.Value;

                XFontStyleEx style = (isBold, isItalic) switch
                {
                    (true, true) => XFontStyleEx.BoldItalic,
                    (true, false) => XFontStyleEx.Bold,
                    (false, true) => XFontStyleEx.Italic,
                    _ => XFontStyleEx.Regular
                };

                XColor textColor = _colorResolver.ResolveSolidFill(rPr?.GetFirstChild<SolidFill>()) ?? defaultColor;
                var font = new XFont("Segoe UI", fontSize, style);
                var brush = new XSolidBrush(textColor);

                XStringAlignment hAlign = XStringAlignment.Near;
                TextAlignmentTypeValues? alignment = paragraph.ParagraphProperties?.Alignment?.Value;
                if (alignment == TextAlignmentTypeValues.Center)
                {
                    hAlign = XStringAlignment.Center;
                }
                else if (alignment == TextAlignmentTypeValues.Right)
                {
                    hAlign = XStringAlignment.Far;
                }

                bool hasBullet = paragraph.ParagraphProperties?.GetFirstChild<CharacterBullet>() != null
                                 || paragraph.ParagraphProperties?.GetFirstChild<AutoNumberedBullet>() != null;
                string prefix = hasBullet ? "• " : string.Empty;

                double lineHeight = font.GetHeight() * 1.18;
                List<string> wrapped = WrapText(graphics, prefix + rawText.Trim(), font, contentWidth);

                foreach (string line in wrapped)
                {
                    if (cursorY + lineHeight > maxY + lineHeight * 0.5)
                    {
                        break;
                    }

                    var format = new XStringFormat
                    {
                        Alignment = hAlign,
                        LineAlignment = XLineAlignment.Near
                    };

                    graphics.DrawString(line, font, brush, new XRect(contentX, cursorY, contentWidth, lineHeight), format);
                    cursorY += lineHeight;
                }

                cursorY += fontSize * 0.25;
            }
        }

        private bool TryDrawImageByRelId(
            OpenXmlPart ownerPart,
            string relId,
            XRect targetRect,
            XGraphics graphics,
            bool preserveAspect)
        {
            try
            {
                if (!(ownerPart.GetPartById(relId) is ImagePart imagePart))
                {
                    return false;
                }

                byte[] rawBytes;
                using (Stream partStream = imagePart.GetStream(FileMode.Open, FileAccess.Read))
                using (var copy = new MemoryStream())
                {
                    partStream.CopyTo(copy);
                    rawBytes = copy.ToArray();
                }

                if (rawBytes.Length == 0)
                {
                    return false;
                }

                byte[] pngBytes = SkiaImageHelper.NormalizeToPngBytes(rawBytes);
                using (var pngStream = new MemoryStream(pngBytes))
                using (XImage pdfImage = XImage.FromStream(pngStream))
                {
                    if (!preserveAspect)
                    {
                        graphics.DrawImage(pdfImage, targetRect);
                    }
                    else
                    {
                        double scale = Math.Min(targetRect.Width / pdfImage.PointWidth, targetRect.Height / pdfImage.PointHeight);
                        double drawW = pdfImage.PointWidth * scale;
                        double drawH = pdfImage.PointHeight * scale;
                        double x = targetRect.Left + (targetRect.Width - drawW) / 2.0;
                        double y = targetRect.Top + (targetRect.Height - drawH) / 2.0;
                        graphics.DrawImage(pdfImage, x, y, drawW, drawH);
                    }

                    return true;
                }
            }
            catch
            {
                // WMF/EMF/SVG gibi SkiaSharp tarafından desteklenmeyen bir görsel varsa tüm slaytı bozmadan atla.
                return false;
            }
        }

        private XRect? ResolveShapeBounds(
            PresentationShape shape,
            SlideLayoutPart? layoutPart,
            SlideMasterPart? masterPart,
            TransformContext transform)
        {
            XRect? direct = ReadTransformRect(shape.ShapeProperties?.Transform2D, transform);
            if (direct.HasValue)
            {
                return direct;
            }

            PlaceholderShape? ph = GetPlaceholder(shape);
            if (ph == null)
            {
                return null;
            }

            PresentationShape? layoutMatch = FindMatchingPlaceholder(layoutPart?.SlideLayout?.CommonSlideData?.ShapeTree, ph);
            XRect? fromLayout = ReadTransformRect(layoutMatch?.ShapeProperties?.Transform2D, transform);
            if (fromLayout.HasValue)
            {
                return fromLayout;
            }

            PresentationShape? masterMatch = FindMatchingPlaceholder(masterPart?.SlideMaster?.CommonSlideData?.ShapeTree, ph);
            XRect? fromMaster = ReadTransformRect(masterMatch?.ShapeProperties?.Transform2D, transform);
            if (fromMaster.HasValue)
            {
                return fromMaster;
            }

            if (IsTitlePlaceholder(shape))
            {
                return new XRect(_slideWidthPt * 0.06, _slideHeightPt * 0.07, _slideWidthPt * 0.88, _slideHeightPt * 0.16);
            }

            return new XRect(_slideWidthPt * 0.06, _slideHeightPt * 0.26, _slideWidthPt * 0.88, _slideHeightPt * 0.64);
        }

        private static PresentationShape? FindMatchingPlaceholder(ShapeTree? tree, PlaceholderShape target)
        {
            if (tree == null)
            {
                return null;
            }

            foreach (PresentationShape candidate in tree.Descendants<PresentationShape>())
            {
                PlaceholderShape? candidatePh = GetPlaceholder(candidate);
                if (candidatePh == null)
                {
                    continue;
                }

                if (target.Index != null && candidatePh.Index != null && target.Index.Value == candidatePh.Index.Value)
                {
                    return candidate;
                }

                if (target.Type != null && candidatePh.Type != null && target.Type.Value == candidatePh.Type.Value)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static PlaceholderShape? GetPlaceholder(PresentationShape shape)
        {
            return shape.NonVisualShapeProperties?
                .ApplicationNonVisualDrawingProperties?
                .GetFirstChild<PlaceholderShape>();
        }

        private static bool IsPlaceholder(PresentationShape shape)
        {
            return GetPlaceholder(shape) != null;
        }

        private static bool IsTitlePlaceholder(PresentationShape shape)
        {
            PlaceholderShape? ph = GetPlaceholder(shape);
            return ph?.Type != null &&
                   (ph.Type.Value == PlaceholderValues.Title || ph.Type.Value == PlaceholderValues.CenteredTitle);
        }

        private XPen? ResolveOutlinePen(Outline? outline, PresentationShapeStyle? shapeStyle)
        {
            if (outline?.GetFirstChild<NoFill>() != null)
            {
                return null;
            }

            XColor? strokeColor = _colorResolver.ResolveSolidFill(outline?.GetFirstChild<SolidFill>());
            if (!strokeColor.HasValue && shapeStyle?.LineReference != null &&
                shapeStyle.LineReference.Index != null && shapeStyle.LineReference.Index.Value > 0)
            {
                strokeColor = ResolveColorFromContainer(shapeStyle.LineReference);
            }

            if (!strokeColor.HasValue)
            {
                return null;
            }

            double widthPt = outline?.Width != null ? Math.Max(0.5, outline.Width.Value / EmusPerPoint) : 1.0;
            return new XPen(strokeColor.Value, widthPt);
        }

        private bool IsShapeFillDark(DocumentFormat.OpenXml.Presentation.ShapeProperties? spPr, PresentationShapeStyle? style)
        {
            if (spPr?.GetFirstChild<NoFill>() != null)
            {
                return false;
            }

            XColor? color = _colorResolver.ResolveSolidFill(spPr?.GetFirstChild<SolidFill>())
                            ?? _colorResolver.ResolveGradientPrimaryColor(spPr?.GetFirstChild<GradientFill>());
            if (!color.HasValue && style?.FillReference != null &&
                style.FillReference.Index != null && style.FillReference.Index.Value > 0)
            {
                color = ResolveColorFromContainer(style.FillReference);
            }

            return color.HasValue && IsColorDark(color.Value);
        }

        private static bool IsColorDark(XColor color)
        {
            double luminance = (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B);
            return luminance < 130.0;
        }

        private XColor? ResolveColorFromContainer(OpenXmlElement container)
        {
            var fakeSolid = new SolidFill();
            foreach (OpenXmlElement child in container.ChildElements)
            {
                if (child is RgbColorModelHex || child is SchemeColor || child is SystemColor || child is PresetColor)
                {
                    fakeSolid.AppendChild(child.CloneNode(true));
                    break;
                }
            }

            return _colorResolver.ResolveSolidFill(fakeSolid);
        }

        private static XRect? ReadTransformRect(Transform2D? xfrm, TransformContext transform)
        {
            if (xfrm?.Offset == null || xfrm.Extents == null)
            {
                return null;
            }

            double x = (xfrm.Offset.X?.Value ?? 0L) / EmusPerPoint;
            double y = (xfrm.Offset.Y?.Value ?? 0L) / EmusPerPoint;
            double w = (xfrm.Extents.Cx?.Value ?? 0L) / EmusPerPoint;
            double h = (xfrm.Extents.Cy?.Value ?? 0L) / EmusPerPoint;

            return transform.MapRect(x, y, w, h);
        }

        private static XRect? ReadTransformRect(DocumentFormat.OpenXml.Presentation.Transform? xfrm, TransformContext transform)
        {
            if (xfrm?.Offset == null || xfrm.Extents == null)
            {
                return null;
            }

            double x = (xfrm.Offset.X?.Value ?? 0L) / EmusPerPoint;
            double y = (xfrm.Offset.Y?.Value ?? 0L) / EmusPerPoint;
            double w = (xfrm.Extents.Cx?.Value ?? 0L) / EmusPerPoint;
            double h = (xfrm.Extents.Cy?.Value ?? 0L) / EmusPerPoint;

            return transform.MapRect(x, y, w, h);
        }

        private static List<string> WrapText(XGraphics graphics, string text, XFont font, double maxWidth)
        {
            var result = new List<string>();
            string[] words = text.Split(' ');
            string current = string.Empty;

            foreach (string word in words)
            {
                string candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
                if (graphics.MeasureString(candidate, font).Width <= maxWidth)
                {
                    current = candidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current))
                    {
                        result.Add(current);
                    }
                    current = word;
                }
            }

            if (!string.IsNullOrEmpty(current))
            {
                result.Add(current);
            }

            return result;
        }

        private static void DrawWrappedTextInRect(
            XGraphics graphics,
            string text,
            XFont font,
            XBrush brush,
            XRect rect,
            XStringAlignment alignment,
            double startY)
        {
            double lineHeight = font.GetHeight() * 1.15;
            double y = startY;
            var format = new XStringFormat { Alignment = alignment, LineAlignment = XLineAlignment.Near };
            foreach (string line in WrapText(graphics, text, font, Math.Max(10.0, rect.Width - 12.0)))
            {
                if (y + lineHeight > rect.Bottom)
                {
                    break;
                }
                graphics.DrawString(line, font, brush, new XRect(rect.Left + 6, y, rect.Width - 12, lineHeight), format);
                y += lineHeight;
            }
        }

        private static void DrawRectangle(XGraphics graphics, XBrush? fill, XPen? pen, XRect rect)
        {
            if (fill != null && pen != null) graphics.DrawRectangle(pen, fill, rect);
            else if (fill != null) graphics.DrawRectangle(fill, rect);
            else if (pen != null) graphics.DrawRectangle(pen, rect);
        }

        private static void DrawRoundedRect(XGraphics graphics, XBrush? fill, XPen? pen, XRect rect, double radius)
        {
            if (fill != null && pen != null) graphics.DrawRoundedRectangle(pen, fill, rect, new XSize(radius, radius));
            else if (fill != null) graphics.DrawRoundedRectangle(fill, rect, new XSize(radius, radius));
            else if (pen != null) graphics.DrawRoundedRectangle(pen, rect, new XSize(radius, radius));
        }

        private static void DrawEllipse(XGraphics graphics, XBrush? fill, XPen? pen, XRect rect)
        {
            if (fill != null && pen != null) graphics.DrawEllipse(pen, fill, rect);
            else if (fill != null) graphics.DrawEllipse(fill, rect);
            else if (pen != null) graphics.DrawEllipse(pen, rect);
        }

        private static void DrawPolygon(XGraphics graphics, XBrush? fill, XPen? pen, XPoint[] points)
        {
            if (fill != null && pen != null) graphics.DrawPolygon(pen, fill, points, XFillMode.Winding);
            else if (fill != null) graphics.DrawPolygon(fill, points, XFillMode.Winding);
            else if (pen != null) graphics.DrawPolygon(pen, points);
        }

        private static string Truncate(string text, int maxLength)
        {
            return text.Length <= maxLength ? text : text.Substring(0, maxLength - 1) + "…";
        }

        private readonly struct TransformContext
        {
            public static readonly TransformContext Identity = new TransformContext(0.0, 0.0, 1.0, 1.0);

            public double OffsetX { get; }
            public double OffsetY { get; }
            public double ScaleX { get; }
            public double ScaleY { get; }

            public TransformContext(double offsetX, double offsetY, double scaleX, double scaleY)
            {
                OffsetX = offsetX;
                OffsetY = offsetY;
                ScaleX = scaleX;
                ScaleY = scaleY;
            }

            public XRect MapRect(double x, double y, double width, double height)
            {
                return new XRect(
                    OffsetX + (x * ScaleX),
                    OffsetY + (y * ScaleY),
                    width * ScaleX,
                    height * ScaleY);
            }
        }
    }
}
