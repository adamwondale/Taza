using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Taza.Application.Common.Interfaces;

namespace Taza.Infrastructure.Documents;

public sealed class XlsxReportExporter : IXlsxReportExporter
{
    public byte[] Export(ReportExportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheetName = SanitizeSheetName(table.SheetName);
        var sheet = workbook.Worksheets.Add(sheetName);

        for (var col = 0; col < table.Headers.Count; col++)
        {
            var cell = sheet.Cell(1, col + 1);
            cell.SetValue(table.Headers[col]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (var row = 0; row < table.Rows.Count; row++)
        {
            var values = table.Rows[row];
            for (var col = 0; col < values.Count; col++)
            {
                var cell = sheet.Cell(row + 2, col + 1);
                SetTypedValue(cell, values[col]);
            }
        }

        try
        {
            sheet.Columns().AdjustToContents();
        }
        catch
        {
            // Ignore font-metric failures on minimal containers
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return NormalizeOpenXmlPrefixes(stream.ToArray());
    }

    private static byte[] NormalizeOpenXmlPrefixes(byte[] xlsxBytes)
    {
        const string spreadsheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string extendedPropsNs = "http://schemas.openxmlformats.org/officeDocument/2006/extended-properties";
        using var input = new MemoryStream(xlsxBytes);
        using var output = new MemoryStream();
        using (var inZip = new ZipArchive(input, ZipArchiveMode.Read))
        using (var outZip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in inZip.Entries)
            {
                var outEntry = outZip.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                using var inStream = entry.Open();
                using var outStream = outEntry.Open();

                if (entry.FullName.StartsWith("xl/", StringComparison.OrdinalIgnoreCase)
                    && entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    using var reader = new StreamReader(inStream, Encoding.UTF8);
                    var xml = reader.ReadToEnd();
                    if (xml.Contains($"xmlns:x=\"{spreadsheetNs}\"", StringComparison.Ordinal))
                    {
                        xml = xml
                            .Replace($"xmlns:x=\"{spreadsheetNs}\"", $"xmlns=\"{spreadsheetNs}\"", StringComparison.Ordinal)
                            .Replace("<x:", "<", StringComparison.Ordinal)
                            .Replace("</x:", "</", StringComparison.Ordinal);
                    }

                    using var writer = new StreamWriter(outStream, new UTF8Encoding(false));
                    writer.Write(xml);
                }
                else if (entry.FullName.Equals("docProps/app.xml", StringComparison.OrdinalIgnoreCase))
                {
                    using var reader = new StreamReader(inStream, Encoding.UTF8);
                    var xml = reader.ReadToEnd();
                    if (xml.Contains($"xmlns:ap=\"{extendedPropsNs}\"", StringComparison.Ordinal))
                    {
                        xml = xml
                            .Replace($"xmlns:ap=\"{extendedPropsNs}\"", $"xmlns=\"{extendedPropsNs}\"", StringComparison.Ordinal)
                            .Replace("<ap:", "<", StringComparison.Ordinal)
                            .Replace("</ap:", "</", StringComparison.Ordinal);
                    }

                    using var writer = new StreamWriter(outStream, new UTF8Encoding(false));
                    writer.Write(xml);
                }
                else
                {
                    inStream.CopyTo(outStream);
                }
            }
        }

        return output.ToArray();
    }

    private static void SetTypedValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.SetValue(string.Empty);
                break;
            case decimal d:
                cell.SetValue(d);
                break;
            case double d:
                cell.SetValue(d);
                break;
            case int i:
                cell.SetValue(i);
                break;
            case long l:
                cell.SetValue(l);
                break;
            case bool b:
                cell.SetValue(b);
                break;
            default:
                cell.SetValue(value.ToString() ?? string.Empty);
                break;
        }
    }

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            cleaned = "Report";
        }

        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
