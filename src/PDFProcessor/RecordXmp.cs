using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ButeoPDF.Core.Settings;
using iText.Kernel.Pdf;
using iText.Kernel.XMP;
using NLog;

namespace ButeoPDF.PDFProcessing
{
    /// <summary>
    ///     Adds the record information to the XMP metadata of a PDF without touching what is already there.
    /// </summary>
    /// <remarks>
    ///     Dublin Core properties (identifier, type, language, rights) belong to the schemas that PDF/A predefines, so they
    ///     can be added to any PDF/A file. The ButeoPDF properties (reference, department, classification, text
    ///     recognition) are not predefined: in a PDF/A file they must be declared in an extension schema
    ///     (ISO 19005-2, 6.6.2.3) and are only written if the profile asks for it. PDF/A-1 files are not touched.
    ///     Existing properties are never changed or duplicated (the title, author, dates and the PDF/A identification stay
    ///     as the PDF/A converter wrote them), and the result is checked; if anything is wrong the caller keeps the
    ///     original file.
    /// </remarks>
    internal static class RecordXmp
    {
        public const string RecordNamespace = "http://ns.buteopdf.org/record/1.0/";
        public const string RecordPrefix = "buteopdf";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
        private static readonly XNamespace XmpMeta = "adobe:ns:meta/";
        private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
        private static readonly XNamespace PdfaId = "http://www.aiim.org/pdfa/ns/id/";
        private static readonly XNamespace PdfaExtension = "http://www.aiim.org/pdfa/ns/extension/";
        private static readonly XNamespace PdfaSchema = "http://www.aiim.org/pdfa/ns/schema#";
        private static readonly XNamespace PdfaProperty = "http://www.aiim.org/pdfa/ns/property#";
        private static readonly XNamespace Record = RecordNamespace;

        // name, value type, description of the properties in the ButeoPDF namespace
        private static readonly string[][] RecordProperties =
        {
            new[] {"RecordId", "Text", "Unique identifier of the record (GUID)"},
            new[] {"Reference", "Text", "Reference of the record, such as the process or registration number"},
            new[] {"Department", "Text", "Department that produced the record"},
            new[] {"Classification", "Text", "Classification code of the record"},
            new[] {"OcrLanguage", "Text", "Language used for the text recognition"},
            new[] {"OcrResolution", "Integer", "Resolution in dpi used for the text recognition"}
        };

        /// <summary>
        ///     Adds the record properties to the XMP metadata of the document.
        /// </summary>
        /// <returns>True if the metadata was changed</returns>
        public static bool Apply(PdfDocument document, ConversionProfile profile, RecordXmpInfo info)
        {
            var catalog = document.GetCatalog().GetPdfObject();
            var stream = catalog.GetAsStream(PdfName.Metadata);

            XElement root = null;
            if (stream != null)
            {
                if (stream.ContainsKey(PdfName.Filter))
                {
                    Logger.Warn("The XMP metadata stream has a filter, it is not changed.");
                    return false;
                }

                root = ParsePacket(stream.GetBytes());
                if (root == null)
                {
                    Logger.Warn("The XMP metadata could not be read, it is not changed.");
                    return false;
                }
            }

            var isPdfA = root != null && FindPdfaPart(root) != null;
            if (isPdfA && FindPdfaPart(root) == "1")
            {
                Logger.Debug("PDF/A-1: the XMP metadata is not changed.");
                return false;
            }

            if (root == null)
                root = new XElement(XmpMeta + "xmpmeta", new XAttribute(XNamespace.Xmlns + "x", XmpMeta.NamespaceName));

            var rdf = root.Element(Rdf + "RDF");
            if (rdf == null)
            {
                rdf = new XElement(Rdf + "RDF", new XAttribute(XNamespace.Xmlns + "rdf", Rdf.NamespaceName));
                root.Add(rdf);
            }

            var changed = AddDublinCore(rdf, info, DocumentAccessibility.ResolveLanguage(profile));

            if (!isPdfA || profile.RecordMetadata.XmpCustomSchemaInPdfA)
            {
                changed |= AddRecordProperties(rdf, info);
                if (isPdfA && HasRecordProperties(rdf))
                    changed |= AddExtensionSchema(rdf);
            }

            if (!changed)
                return false;

            var bytes = BuildPacket(root);
            Validate(bytes, isPdfA);

            // through iText's own XMP model: iText updates the metadata again when the document is closed (producer,
            // modification date) and would discard a stream that was replaced behind its back
            document.SetXmpMetadata(XMPMetaFactory.ParseFromBuffer(bytes));
            return true;
        }

        /// <summary>
        ///     Reads the written file again and checks that the XMP metadata can be parsed, is not compressed, still holds
        ///     what the converter wrote and that the page count is the same. Throws if not.
        /// </summary>
        public static void VerifyOutput(string writtenFile, string originalFile, string recordId)
        {
            byte[] before;
            int pagesBefore;
            using (var original = new PdfDocument(new PdfReader(originalFile)))
            {
                before = original.GetCatalog().GetPdfObject().GetAsStream(PdfName.Metadata)?.GetBytes();
                pagesBefore = original.GetNumberOfPages();
            }

            using (var written = new PdfDocument(new PdfReader(writtenFile)))
            {
                if (written.GetNumberOfPages() != pagesBefore)
                    throw new InvalidDataException("The number of pages changed.");

                var stream = written.GetCatalog().GetPdfObject().GetAsStream(PdfName.Metadata);
                if (stream == null) throw new InvalidDataException("The XMP metadata is missing.");
                if (stream.ContainsKey(PdfName.Filter)) throw new InvalidDataException("The XMP metadata is compressed.");

                var after = stream.GetBytes();
                var newRoot = ParsePacket(after);
                if (newRoot == null) throw new InvalidDataException("The XMP metadata cannot be read.");
                XMPMetaFactory.ParseFromBuffer(after);
                if (!string.IsNullOrEmpty(recordId) &&
                    Encoding.UTF8.GetString(after).IndexOf("urn:uuid:" + recordId, StringComparison.Ordinal) < 0)
                    throw new InvalidDataException("The record information is not in the XMP metadata.");

                if (before != null)
                {
                    var oldRoot = ParsePacket(before);
                    if (oldRoot != null)
                    {
                        // everything that was there must still be there, with the same value
                        foreach (var name in new[] {"part", "conformance"})
                            if (FindPdfaValue(oldRoot, name) != FindPdfaValue(newRoot, name))
                                throw new InvalidDataException("The PDF/A identification changed.");
                        foreach (var key in new[] {"title", "creator", "description", "format"})
                            if (Flatten(oldRoot, Dc + key) != Flatten(newRoot, Dc + key))
                                throw new InvalidDataException("The Dublin Core property " + key + " changed.");
                    }
                }
            }
        }

        private static bool AddDublinCore(XElement rdf, RecordXmpInfo info, string language)
        {
            var changed = false;
            var description = rdf.Elements(Rdf + "Description")
                .FirstOrDefault(d => d.Attributes().Any(a => a.IsNamespaceDeclaration && a.Value == Dc.NamespaceName));
            var created = false;
            if (description == null)
            {
                description = NewDescription(new XAttribute(XNamespace.Xmlns + "dc", Dc.NamespaceName));
                created = true;
            }

            if (!string.IsNullOrWhiteSpace(info.RecordId))
                changed |= AddProperty(rdf, description, Dc + "identifier", "urn:uuid:" + Clean(info.RecordId));
            if (!string.IsNullOrWhiteSpace(info.RecordType))
                changed |= AddProperty(rdf, description, Dc + "type", Container("Bag", info.RecordType, false));
            if (!string.IsNullOrWhiteSpace(language))
                changed |= AddProperty(rdf, description, Dc + "language", Container("Bag", language.Replace('_', '-'), false));
            if (!string.IsNullOrWhiteSpace(info.AccessLevel))
                changed |= AddProperty(rdf, description, Dc + "rights", Container("Alt", info.AccessLevel, true));

            if (created && description.HasElements)
                rdf.Add(description);
            return changed;
        }

        private static bool AddRecordProperties(XElement rdf, RecordXmpInfo info)
        {
            var description = NewDescription(new XAttribute(XNamespace.Xmlns + RecordPrefix, RecordNamespace));
            var values = new[]
            {
                info.RecordId, info.Reference, info.Department, info.Classification, info.OcrLanguage,
                info.OcrResolution > 0 ? info.OcrResolution.ToString(System.Globalization.CultureInfo.InvariantCulture) : null
            };
            for (var i = 0; i < RecordProperties.Length; i++)
                if (!string.IsNullOrWhiteSpace(values[i]))
                    AddProperty(rdf, description, Record + RecordProperties[i][0], Clean(values[i]));

            if (!description.HasElements) return false;
            rdf.Add(description);
            return true;
        }

        private static bool HasRecordProperties(XElement rdf)
        {
            return rdf.Elements(Rdf + "Description").Elements().Any(e => e.Name.Namespace == Record);
        }

        private static bool AddExtensionSchema(XElement rdf)
        {
            var properties = new XElement(Rdf + "Seq", RecordProperties.Select(p =>
                new XElement(Rdf + "li", new XAttribute(Rdf + "parseType", "Resource"),
                    new XElement(PdfaProperty + "name", p[0]),
                    new XElement(PdfaProperty + "valueType", p[1]),
                    new XElement(PdfaProperty + "category", "external"),
                    new XElement(PdfaProperty + "description", p[2]))));

            var schema = new XElement(Rdf + "li", new XAttribute(Rdf + "parseType", "Resource"),
                new XElement(PdfaSchema + "schema", "ButeoPDF record metadata"),
                new XElement(PdfaSchema + "namespaceURI", new XAttribute(Rdf + "resource", RecordNamespace)),
                new XElement(PdfaSchema + "prefix", RecordPrefix),
                new XElement(PdfaSchema + "property", properties));

            // a file can have only one pdfaExtension:schemas property: add to it if it exists
            var existing = rdf.Elements(Rdf + "Description").Elements(PdfaExtension + "schemas").FirstOrDefault();
            if (existing != null)
            {
                var bag = existing.Element(Rdf + "Bag");
                if (bag == null) return false;
                if (bag.Elements(Rdf + "li").Any(li => (string) li.Element(PdfaSchema + "prefix") == RecordPrefix))
                    return false;
                bag.Add(schema);
                EnsureNamespaces(existing.Parent);
                return true;
            }

            var description = NewDescription(
                new XAttribute(XNamespace.Xmlns + "pdfaExtension", PdfaExtension.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "pdfaSchema", PdfaSchema.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "pdfaProperty", PdfaProperty.NamespaceName));
            description.Add(new XElement(PdfaExtension + "schemas", new XElement(Rdf + "Bag", schema)));
            rdf.Add(description);
            return true;
        }

        private static void EnsureNamespaces(XElement description)
        {
            foreach (var pair in new[]
            {
                new[] {"pdfaSchema", PdfaSchema.NamespaceName}, new[] {"pdfaProperty", PdfaProperty.NamespaceName}
            })
                if (description.Attribute(XNamespace.Xmlns + pair[0]) == null)
                    description.SetAttributeValue(XNamespace.Xmlns + pair[0], pair[1]);
        }

        private static XElement NewDescription(params XAttribute[] namespaces)
        {
            var description = new XElement(Rdf + "Description", new XAttribute(Rdf + "about", ""));
            foreach (var ns in namespaces) description.Add(ns);
            return description;
        }

        /// <summary>
        ///     Adds a property unless the property already exists anywhere in the metadata (as element or attribute).
        /// </summary>
        private static bool AddProperty(XElement rdf, XElement description, XName name, object content)
        {
            var exists = rdf.Elements(Rdf + "Description")
                .Any(d => d.Element(name) != null || d.Attribute(name) != null);
            if (exists)
            {
                Logger.Debug("The XMP property " + name.LocalName + " already exists and is not changed.");
                return false;
            }

            description.Add(new XElement(name, content));
            return true;
        }

        private static XElement Container(string kind, string value, bool langAlt)
        {
            var item = new XElement(Rdf + "li", Clean(value));
            if (langAlt) item.Add(new XAttribute(XNamespace.Xml + "lang", "x-default"));
            return new XElement(Rdf + kind, item);
        }

        private static string Clean(string value)
        {
            return new string((value ?? "").Where(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c)).ToArray()).Trim();
        }

        private static string FindPdfaPart(XElement root)
        {
            return FindPdfaValue(root, "part");
        }

        private static string FindPdfaValue(XElement root, string name)
        {
            foreach (var d in root.Descendants(Rdf + "Description"))
            {
                var attribute = d.Attribute(PdfaId + name);
                if (attribute != null) return attribute.Value;
                var element = d.Element(PdfaId + name);
                if (element != null) return element.Value;
            }

            return null;
        }

        // the values of a property wherever it is written (element or attribute form), to compare two versions of the
        // metadata: the same value can be serialised in different ways
        private static string Flatten(XElement root, XName name)
        {
            var values = root.Descendants(Rdf + "Description").SelectMany(d =>
                d.Elements(name).SelectMany(e => e.Descendants(Rdf + "li").Select(li =>
                        (string) li.Attribute(XNamespace.Xml + "lang") + "=" + li.Value.Trim())
                    .DefaultIfEmpty("=" + e.Value.Trim()))
                .Concat(d.Attributes(name).Select(a => "=" + a.Value.Trim())));
            return string.Join("|", values);
        }

        private static XElement ParsePacket(byte[] bytes)
        {
            try
            {
                var text = new UTF8Encoding(false).GetString(bytes);
                var start = text.IndexOf("<x:xmpmeta", StringComparison.Ordinal);
                var end = text.LastIndexOf("</x:xmpmeta>", StringComparison.Ordinal);
                if (start < 0 || end < start) return null;
                return XElement.Parse(text.Substring(start, end + "</x:xmpmeta>".Length - start));
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "The XMP packet could not be parsed");
                return null;
            }
        }

        private static byte[] BuildPacket(XElement root)
        {
            var settings = new XmlWriterSettings
            {
                OmitXmlDeclaration = true, Indent = false, Encoding = new UTF8Encoding(false)
            };
            var xml = new StringBuilder();
            using (var writer = XmlWriter.Create(xml, settings))
            {
                root.WriteTo(writer);
            }

            var packet = new StringBuilder();
            packet.Append("<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n");
            packet.Append(xml).Append('\n');
            // padding, as XMP writers do, so that the packet can be updated in place
            for (var i = 0; i < 20; i++) packet.Append(new string(' ', 99)).Append('\n');
            packet.Append("<?xpacket end=\"w\"?>");
            return new UTF8Encoding(false).GetBytes(packet.ToString());
        }

        /// <summary>
        ///     Checks the new packet: parseable as XMP and, for PDF/A, every property in the ButeoPDF namespace is declared
        ///     in the extension schema.
        /// </summary>
        private static void Validate(byte[] bytes, bool isPdfA)
        {
            XMPMetaFactory.ParseFromBuffer(bytes);
            var root = ParsePacket(bytes);
            if (root == null) throw new InvalidDataException("The new XMP packet cannot be read.");

            var used = root.Descendants(Rdf + "Description").Elements().Where(e => e.Name.Namespace == Record)
                .Select(e => e.Name.LocalName).Distinct().ToList();
            if (used.Count == 0 || !isPdfA) return;

            var declared = root.Descendants(PdfaProperty + "name").Select(e => e.Value).ToList();
            var missing = used.Where(u => !declared.Contains(u)).ToList();
            if (missing.Count > 0)
                throw new InvalidDataException("Not declared in the extension schema: " + string.Join(", ", missing));
        }
    }
}
