using System.IO.Compression;
using System.Text;
using System.Xml;

namespace backend_dotnet.Services;

internal static class CvDocumentTypes
{
    private const string Pdf = "application/pdf";
    private const string Word = "application/msword";
    private const string WordOpenXml = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly byte[] OleHeader = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] WordStream = Encoding.Unicode.GetBytes("WordDocument\0");

    public static bool HasDocumentExtension(string extension) => extension is "pdf" or "doc" or "docx";
    public static bool IsSupported(string contentType) => contentType is Pdf or Word or WordOpenXml;

    public static string Detect(string extension, Stream content, ReadOnlySpan<byte> header)
    {
        var contentType = extension switch
        {
            "pdf" when header.StartsWith("%PDF-"u8) => Pdf,
            "doc" when header.StartsWith(OleHeader) && HasWordStream(content) => Word,
            "docx" when header.StartsWith("PK\u0003\u0004"u8) && HasWordPackage(content) => WordOpenXml,
            _ => null
        };
        content.Position = 0;
        return contentType ?? throw new PersonnelValidationException("CV phải là tệp PDF, DOC hoặc DOCX hợp lệ.");
    }

    private static bool HasWordStream(Stream content)
    {
        // Mục directory của Compound File dài 128 byte. Type 2 là stream dữ liệu.
        if (content.Length < 640) return false;
        content.Position = 512;
        Span<byte> entry = stackalloc byte[128];
        while (content.ReadAtLeast(entry, entry.Length, false) == entry.Length)
        {
            if (entry[66] == 2 && entry.StartsWith(WordStream)) return true;
        }
        return false;
    }

    private static bool HasWordPackage(Stream content)
    {
        try
        {
            using var package = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            if (package.GetEntry("word/document.xml") is null || package.GetEntry("[Content_Types].xml") is not { } types)
                return false;
            using var manifest = types.Open();
            using var reader = XmlReader.Create(manifest, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 64 * 1024
            });
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Override" &&
                    reader.GetAttribute("PartName") == "/word/document.xml" &&
                    reader.GetAttribute("ContentType") ==
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml") return true;
            }
        }
        catch (Exception error) when (error is InvalidDataException or XmlException or NotSupportedException)
        {
            return false;
        }
        return false;
    }
}
