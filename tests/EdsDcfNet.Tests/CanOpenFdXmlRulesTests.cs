namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;

public class CanOpenFdXmlRulesTests
{
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };

    private static void Reject(Action<XDocument> change, string field)
    {
        string Change(string source)
        {
            var doc = XDocument.Parse(source);
            change(doc);
            return doc.ToString();
        }

        var xdc = Change(Probe);
        var xdd = Change(Description);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xdc, Strict)).Message.Should().Contain(field);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xdd, Strict)).Message.Should().Contain(field);
        foreach (var result in new[] { CanOpenFile.Xdc.ExportStrictString(xdc, "Probe.xdc"),
                     CanOpenFile.Xdd.ExportStrictString(xdd, "1234ABCD_Probe.xdd") })
        {
            result.Xml.Should().BeNull();
            result.Blockers.Should().Contain(b => b.Stage == CanOpenFdExportStage.Syntax && b.Message.Contains(field));
        }

        var model = CanOpenFile.Xdc.ReadString(xdc);
        CanOpenFile.Xdc.UpdateCompatibleString(xdc, model).Should().Be(xdc);
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated))
            .ToString().Should().Contain(field);
    }

    [Theory]
    [InlineData(0, "ProfileTechnology", "EtherCAT")]
    [InlineData(1, "ProfileTechnology", "CANopen")]
    [InlineData(0, "ProfileClassID", "CommunicationNetwork")]
    [InlineData(1, "ProfileClassID", "AIP")]
    [InlineData(0, "formatName", "CANopenFD")]
    [InlineData(1, "formatName", "Other")]
    [InlineData(0, "ISO15745Part", "0")]
    [InlineData(1, "ISO15745Edition", "-1")]
    [InlineData(1, "ISO15745Part", "1.5")]
    public void Identity_RejectsContradictoryOrMalformedReferences(int body, string field, string value)
        => Reject(doc =>
        {
            var profile = doc.Root!.Elements().ElementAt(body);
            var ns = profile.Name.Namespace;
            if (field == "formatName")
                profile.Element(ns + "ProfileBody")!.SetAttributeValue(field, value);
            else
                profile.Descendants(ns + field).Single().Value = value;
        }, field);

    [Fact]
    public void Identity_AnnexBSpellingAndPositiveIntegersSurvive()
    {
        var xml = Probe.Replace("CANopen FD</", "CANopenFD</").Replace("CommunicationNetwork</", "Device</")
            .Replace("fileCreator=", "formatName='CANopen FD' fileCreator=")
            .Replace("<ISO15745Part>1", "<ISO15745Part> +001 ");
        CanOpenFile.Xdc.UpdateCompatibleString(xml, CanOpenFile.Xdc.ReadString(xml, Strict)).Should().Be(xml);
        CanOpenFile.Xdc.ExportStrictString(xml, "Probe.xdc").Blockers.Should().BeEmpty();
    }
}
