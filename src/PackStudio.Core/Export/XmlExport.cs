using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace PackStudio.Core;

internal static class XmlExport
{
    internal static string Format(double value) => double.IsFinite(value)
        ? value == 0 ? "0" : value.ToString("G12", CultureInfo.InvariantCulture)
        : throw new ArgumentException("模型 XML 需要有限数值。");

    internal static XDocument Document(Action<XmlWriter> write)
    {
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null));
        using var writer = document.CreateWriter();
        write(writer);
        return document;
    }

    internal static void Save(string path, Action<XmlWriter> write)
    {
        string absolute = Path.GetFullPath(path), temporary = absolute + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = XmlWriter.Create(temporary, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
                write(writer);
            File.Move(temporary, absolute, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
