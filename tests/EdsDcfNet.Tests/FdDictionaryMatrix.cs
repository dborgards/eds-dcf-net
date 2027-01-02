namespace EdsDcfNet.Tests;

using System.Xml.Linq;

/// <summary>One synthetic positive and nine single-field mutations, shared by all three test projects.</summary>
internal static class FdDictionaryMatrix
{
    internal static string Name(bool xdc) => xdc ? "Slope.xdc" : "1234ABCD_Slope.xdd";

    internal static string Positive(bool xdc)
    {
        var doc = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Slope.xdc"));
        var ns = doc.Root!.Name.Namespace;
        if (!xdc)
        {
            doc.Descendants(ns + "deviceCommissioning").Remove();
            doc.Descendants().Attributes("actualValue").Remove();
            foreach (var body in doc.Descendants(ns + "ProfileBody"))
                body.SetAttributeValue("fileName", Name(false));
        }

        XElement Element(string sub, string type, string? value = null)
        {
            var field = new XElement(ns + "CANopenFDDataElement", new XAttribute("subIndex", sub),
                new XAttribute("name", "Field"), new XAttribute("dataType", type),
                new XAttribute("modification", "false"), new XAttribute("accessUSDO", "ro"),
                new XAttribute("accessPDO", "no"));
            field.SetAttributeValue("defaultValue", value);
            return field;
        }
        void Add(string index, string code, string type, params XElement[] members)
            => doc.Descendants(ns + "CANopenFDObjectList").Single().Add(new XElement(ns + "CANopenFDDataObject",
                new XAttribute("index", index), new XAttribute("name", "Sample"), new XAttribute("objectType", code),
                new XAttribute("dataType", type), members));

        Add("0002", "5", "07", Element("00", "07", "8"));
        Add("2002", "9", "40", Element("00", "05", "1"), Element("01", "05"));
        Add("2003", "7", "05", Element("00", "05"), Element("FF", "07", "0x00000507"));
        Add("2004", "7", "0C", Element("00", "0C", "000123"));
        return doc.ToString();
    }

    internal static IEnumerable<(int Id, string Xml, string Code, string Path)> Mutations(string positive)
    {
        var doc = XDocument.Parse(positive);
        var ns = doc.Root!.Name.Namespace;
        string Change(string index, string? sub, string attribute, string value)
        {
            var copy = new XDocument(doc);
            var obj = copy.Descendants(ns + "CANopenFDDataObject").Single(e => (string?)e.Attribute("index") == index);
            var field = sub == null ? obj :
                obj.Elements(ns + "CANopenFDDataElement").Single(e => (string?)e.Attribute("subIndex") == sub);
            field.SetAttributeValue(attribute, value);
            return copy.ToString();
        }

        yield return (48, Change("2002", "01", "dataType", "0E"), "FD_RESERVED", "0x2002:01");
        yield return (49, Change("2002", "00", "defaultValue", "2"), "FD_VALUE", "0x2002:00");
        yield return (50, Change("2002", "01", "dataType", "40"), "FD_TYPE", "0x2002:01");
        yield return (51, Change("2003", "FF", "defaultValue", "0x00000509"), "FD_VALUE", "0x2003:FF");
        yield return (52, Change("0002", "00", "defaultValue", "9"), "FD_VALUE", "0x0002");
        yield return (53, Change("2003", null, "name", "Bad_Name"), "FD_ATTRIBUTE", "0x2003");
        yield return (54, Change("2004", "00", "lowLimit", "0"), "FD_VALUE", "0x2004");
        var missing = new XDocument(doc);
        missing.Descendants(ns + "ProfileHeader").Last().Element(ns + "ProfileName")!.Remove();
        yield return (55, missing.ToString(), "LIB002", "File");
        yield return (56, Change("6000", "00", "defaultValue", "1001"), "FD_PROFILE", "0x6000");
    }
}
