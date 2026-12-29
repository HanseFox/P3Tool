using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace P3Tool.Services;

public enum XlsxCellStyle
{
    Normal = 0,
    Header = 1,
    Section = 2
}

public sealed record XlsxCell(string? TextValue, double? NumberValue, XlsxCellStyle Style)
{
    public static XlsxCell Empty => new(string.Empty, null, XlsxCellStyle.Normal);
    public static XlsxCell Text(string? value, XlsxCellStyle style = XlsxCellStyle.Normal) =>
        new(value ?? string.Empty, null, style);
    public static XlsxCell Header(string value) =>
        new(value, null, XlsxCellStyle.Header);
    public static XlsxCell Section(string value) =>
        new(value, null, XlsxCellStyle.Section);
    public static XlsxCell Number(double value, XlsxCellStyle style = XlsxCellStyle.Normal) =>
        double.IsFinite(value)
            ? new(null, value, style)
            : new(string.Empty, null, style);
    public static XlsxCell Number(int value, XlsxCellStyle style = XlsxCellStyle.Normal) =>
        new(null, value, style);
    public static XlsxCell Number(long value, XlsxCellStyle style = XlsxCellStyle.Normal) =>
        new(null, value, style);
}

public sealed record XlsxSheet(string Name, IReadOnlyList<IReadOnlyList<XlsxCell>> Rows);

public static class XlsxWorkbookWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly char[] InvalidSheetNameChars = { '\\', '/', '?', '*', '[', ']', ':' };

    public static void Write(string filePath, IReadOnlyList<XlsxSheet> sheets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(sheets);
        if (sheets.Count == 0)
            throw new InvalidOperationException("Wähle mindestens ein Menü für den Export aus.");

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        string[] uniqueSheetNames = MakeUniqueSheetNames(sheets);

        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(fileStream, ZipArchiveMode.Create, leaveOpen: false);

        WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypesXml(sheets.Count));
        WriteXmlEntry(archive, "_rels/.rels", BuildRootRelsXml());
        WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbookXml(uniqueSheetNames));
        WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml(sheets.Count));
        WriteXmlEntry(archive, "xl/styles.xml", BuildStylesXml());

        for (int i = 0; i < sheets.Count; i++)
            WriteSheetEntry(archive, $"xl/worksheets/sheet{i + 1}.xml", sheets[i]);
    }

    private static string[] MakeUniqueSheetNames(IReadOnlyList<XlsxSheet> sheets)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new string[sheets.Count];

        for (int i = 0; i < sheets.Count; i++)
        {
            string cleaned = SanitizeSheetName(sheets[i].Name);
            string candidate = cleaned;
            int suffix = 1;
            while (!used.Add(candidate))
            {
                string suffixText = $" ({suffix})";
                int maxBaseLength = Math.Max(1, 31 - suffixText.Length);
                candidate = cleaned[..Math.Min(cleaned.Length, maxBaseLength)] + suffixText;
                suffix++;
            }

            result[i] = candidate;
        }

        return result;
    }

    private static string SanitizeSheetName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char ch in name)
            sb.Append(Array.IndexOf(InvalidSheetNameChars, ch) >= 0 ? '_' : ch);

        string trimmed = sb.ToString().Trim().Trim('\'');
        if (string.IsNullOrEmpty(trimmed))
            trimmed = "Blatt";
        return trimmed.Length > 31 ? trimmed[..31] : trimmed;
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, string xml)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using Stream stream = entry.Open();
        using var writer = new StreamWriter(stream, Utf8NoBom);
        writer.Write(xml);
    }

    private static string BuildContentTypesXml(int sheetCount)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
        sb.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
        sb.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        sb.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
        sb.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
        for (int i = 1; i <= sheetCount; i++)
        {
            sb.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
        }
        sb.Append("</Types>");
        return sb.ToString();
    }

    private static string BuildRootRelsXml() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
        + "</Relationships>";

    private static string BuildWorkbookXml(IReadOnlyList<string> sheetNames)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" ");
        sb.Append("xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
        sb.Append("<sheets>");
        for (int i = 0; i < sheetNames.Count; i++)
        {
            string escaped = EscapeXmlAttribute(sheetNames[i]);
            sb.Append($"<sheet name=\"{escaped}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>");
        }
        sb.Append("</sheets></workbook>");
        return sb.ToString();
    }

    private static string BuildWorkbookRelsXml(int sheetCount)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (int i = 1; i <= sheetCount; i++)
        {
            sb.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
        }
        sb.Append($"<Relationship Id=\"rId{sheetCount + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
        sb.Append("</Relationships>");
        return sb.ToString();
    }

    private static string BuildStylesXml() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
        + "<fonts count=\"3\">"
        + "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>"
        + "<font><b/><sz val=\"11\"/><color rgb=\"FF273946\"/><name val=\"Calibri\"/></font>"
        + "<font><b/><sz val=\"12\"/><color rgb=\"FF1F2D37\"/><name val=\"Calibri\"/></font>"
        + "</fonts>"
        + "<fills count=\"4\">"
        + "<fill><patternFill patternType=\"none\"/></fill>"
        + "<fill><patternFill patternType=\"gray125\"/></fill>"
        + "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEAF0F3\"/><bgColor indexed=\"64\"/></patternFill></fill>"
        + "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD8E4EA\"/><bgColor indexed=\"64\"/></patternFill></fill>"
        + "</fills>"
        + "<borders count=\"2\">"
        + "<border><left/><right/><top/><bottom/><diagonal/></border>"
        + "<border><left/><right/><top/><bottom style=\"thin\"><color rgb=\"FFB9C7D0\"/></bottom><diagonal/></border>"
        + "</borders>"
        + "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
        + "<cellXfs count=\"3\">"
        + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>"
        + "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>"
        + "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>"
        + "</cellXfs>"
        + "</styleSheet>";

    private static void WriteSheetEntry(ZipArchive archive, string entryPath, XlsxSheet sheet)
    {
        int maxColumns = 1;
        foreach (IReadOnlyList<XlsxCell> row in sheet.Rows)
        {
            if (row.Count > maxColumns)
                maxColumns = row.Count;
        }

        double[] columnWidths = new double[maxColumns];
        Array.Fill(columnWidths, 10.0);
        foreach (IReadOnlyList<XlsxCell> row in sheet.Rows)
        {
            for (int col = 0; col < row.Count; col++)
            {
                XlsxCell cell = row[col];
                int length = cell.NumberValue.HasValue
                    ? cell.NumberValue.Value.ToString("0.##", CultureInfo.InvariantCulture).Length
                    : (cell.TextValue?.Length ?? 0);
                double width = Math.Clamp(length + 3.0, 10.0, 55.0);
                if (width > columnWidths[col])
                    columnWidths[col] = width;
            }
        }

        ZipArchiveEntry entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using Stream stream = entry.Open();
        using var writer = XmlWriter.Create(stream, new XmlWriterSettings
        {
            OmitXmlDeclaration = false,
            Encoding = Utf8NoBom,
            Indent = false
        });

        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        writer.WriteStartDocument(true);
        writer.WriteStartElement("worksheet", ns);

        string lastCol = GetColumnLetter(maxColumns);
        int lastRow = Math.Max(1, sheet.Rows.Count);
        writer.WriteStartElement("dimension");
        writer.WriteAttributeString("ref", $"A1:{lastCol}{lastRow}");
        writer.WriteEndElement();

        writer.WriteStartElement("sheetViews");
        writer.WriteStartElement("sheetView");
        writer.WriteAttributeString("workbookViewId", "0");
        writer.WriteStartElement("pane");
        writer.WriteAttributeString("ySplit", "1");
        writer.WriteAttributeString("topLeftCell", "A2");
        writer.WriteAttributeString("activePane", "bottomLeft");
        writer.WriteAttributeString("state", "frozen");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();

        writer.WriteStartElement("cols");
        for (int col = 0; col < columnWidths.Length; col++)
        {
            writer.WriteStartElement("col");
            writer.WriteAttributeString("min", (col + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("max", (col + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("width", columnWidths[col].ToString("0.##", CultureInfo.InvariantCulture));
            writer.WriteAttributeString("customWidth", "1");
            writer.WriteEndElement();
        }
        writer.WriteEndElement();

        writer.WriteStartElement("sheetData");
        for (int r = 0; r < sheet.Rows.Count; r++)
        {
            IReadOnlyList<XlsxCell> row = sheet.Rows[r];
            int rowNumber = r + 1;
            writer.WriteStartElement("row");
            writer.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));

            for (int c = 0; c < row.Count; c++)
            {
                XlsxCell cell = row[c];
                string cellRef = GetColumnLetter(c + 1) + rowNumber.ToString(CultureInfo.InvariantCulture);

                writer.WriteStartElement("c");
                writer.WriteAttributeString("r", cellRef);
                if (cell.Style != XlsxCellStyle.Normal)
                    writer.WriteAttributeString("s", ((int)cell.Style).ToString(CultureInfo.InvariantCulture));

                if (cell.NumberValue is double number)
                {
                    writer.WriteElementString("v", number.ToString("G17", CultureInfo.InvariantCulture));
                }
                else
                {
                    string text = StripInvalidXmlChars(cell.TextValue ?? string.Empty);
                    writer.WriteAttributeString("t", "inlineStr");
                    writer.WriteStartElement("is");
                    writer.WriteStartElement("t");
                    if (text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])))
                        writer.WriteAttributeString("xml", "space", null, "preserve");
                    writer.WriteString(text);
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }
        writer.WriteEndElement();

        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static string GetColumnLetter(int oneBasedColumn)
    {
        var sb = new StringBuilder();
        int col = oneBasedColumn;
        while (col > 0)
        {
            col--;
            sb.Insert(0, (char)('A' + (col % 26)));
            col /= 26;
        }
        return sb.ToString();
    }

    private static string StripInvalidXmlChars(string value)
    {
        bool needsClean = false;
        foreach (char ch in value)
        {
            if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r')
            {
                needsClean = true;
                break;
            }
        }

        if (!needsClean)
            return value;

        var sb = new StringBuilder(value.Length);
        foreach (char ch in value)
        {
            if (ch >= 0x20 || ch is '\t' or '\n' or '\r')
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string EscapeXmlAttribute(string value) =>
        value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}
