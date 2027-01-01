namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;
using static CanOpenFdMetadata;

public class CanOpenFdMetadataAuditTests
{
    private static string Channels(string annotation) => Probe.Replace("</ApplicationLayers>", $"""
        <networkVariableChannels xmlns:v="urn:vendor"><!--keep-->
          <networkVariableChannel dataType="05" startIndex="A000" endIndex="A007" maxNumber="8" addressOffset="00"
              accessUSDO="ro" accessPDO="t" accessSRDO="no" byteAlignment="4"{annotation}/>
        </networkVariableChannels></ApplicationLayers>
        """).Replace("granularity=", "networkVariableChannelNumber=\"1\" granularity=");

    [Fact]
    public void IdentityEditsKeepIndependentHeadersAndAnnotations()
    {
        var input = Description.Replace("<vendorID>", "<vendorID readOnly=\"0\">")
            .Replace("</DeviceIdentity>", """
                <versionInfo xmlns:v="urn:vendor" v:id="keep"><![CDATA[R1]]><!--note--><?keep this?></versionInfo>
                </DeviceIdentity>
                """).Replace("<ProfileSource>", "<ProfileSource xmlns:v=\"urn:vendor\" v:note=\"original\">");
        var model = CanOpenFile.Xdd.ReadString(input);
        var info = model.DeviceInfo;
        GetIdentityReadOnly(info, "vendorID").Should().BeFalse();
        GetIdentityReadOnly(info, "versionInfo").Should().BeNull();
        SetIdentityReadOnly(info, "versionInfo", true);
        SetIdentityReadOnly(info, "vendorID", null);
        info.Fd!.VersionInfo = "R2";
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(input, model);
        foreach (var xml in new[] { edited, CanOpenFile.Xdd.WriteToString(model) })
        {
            var copy = CanOpenFile.Xdd.ReadString(xml).DeviceInfo;
            GetIdentityReadOnly(copy, "versionInfo").Should().BeTrue();
            GetIdentityReadOnly(copy, "vendorID").Should().BeNull();
            xml.Should().Contain("v:id=\"keep\"").And.Contain("<!--note-->").And.Contain("<?keep this?>").And.Contain("<![CDATA[R2]]>");
            XDocument.Parse(xml).Descendants().Count(e => (string?)e.Attribute(XName.Get("note", "urn:vendor")) == "original").Should().Be(2);
        }
        var export = CanOpenFile.Xdd.ExportCanonicalString(edited, "1234ABCD_Probe.xdd");
        export.Losses.Should().BeEmpty();
        export.Xml.Should().Contain("readOnly=\"true\"").And.Contain("v:id=\"keep\"");
        Assert.Throws<ArgumentException>(() => SetIdentityReadOnly(info, "buildDate", true));
        Assert.Throws<ArgumentException>(() => GetIdentityReadOnly(info, "serialNumber"));
        Assert.Throws<InvalidOperationException>(() => GetIdentityReadOnly(info, "productCode"));
        info.Fd.VersionInfo = null;
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model));
    }

    [Fact]
    public void LegacyNameReductionReportsOnlyTheTranslationLoss()
    {
        var input = Probe.Replace("<deviceName>Counter", "<deviceName readOnly=\"false\"><label lang=\"en\">Counter</label><label lang=\"de\">Zähler</label>");
        var model = CanOpenFile.Xdc.ReadString(input);
        SetIdentityReadOnly(model.DeviceInfo, "deviceName", true);
        var xml = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        xml.Should().Be(input.Replace("readOnly=\"false\"", "readOnly=\"true\""));
        var result = CanOpenFile.Xdc.ExportCanonicalString(xml, "Probe.xdc");
        var loss = result.Losses.Should().ContainSingle().Which;
        loss.Path.Should().Be("DeviceIdentity/deviceName");
        loss.Kind.Should().Be(WriteDiagnosticKind.Reduced);
        GetIdentityReadOnly(CanOpenFile.Xdc.ReadString(result.Xml).DeviceInfo, "deviceName").Should().BeTrue();
    }

    [Fact]
    public void CompatibleChannelEditIsLocalAndCannotDiscardExtensions()
    {
        var input = Channels(" v:key=\"sensor\"");
        var model = CanOpenFile.Xdc.ReadString(input);
        var channels = model.DeviceInfo.Fd!.Channels;
        channels[0] = channels[0] with { MaxNumber = 7 };
        var xml = CanOpenFile.Xdc.UpdateCompatibleString(input, model);
        xml.Should().Be(input.Replace("maxNumber=\"8\"", "maxNumber=\"7\""));
        var exported = CanOpenFile.Xdc.ExportCanonicalString(xml, "Probe.xdc");
        exported.Losses.Should().BeEmpty();
        exported.Xml.Should().Contain("v:key=\"sensor\"");
        CanOpenFile.Xdc.ReadString(exported.Xml).DeviceInfo.Fd!.Channels.Should().BeEquivalentTo(channels);
        channels[0] = channels[0] with { StartIndex = 0xA001 };
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateCompatibleString(input, model));
        channels.Clear();
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<!--keep-->")]
    [InlineData("<?keep first?><!--keep--><?keep last?>")]
    public void LastChannelRemoval_DropsContainerAndKeepsOrderedNotes(string notes)
    {
        var input = Channels("").Replace("<!--keep-->", notes);
        var model = CanOpenFile.Xdc.ReadString(input);
        model.DeviceInfo.Fd!.Channels.Clear();
        model.DeviceInfo.DynamicChannelsSupported = 0;
        foreach (var xml in new[] { CanOpenFile.Xdc.WriteToString(model), CanOpenFile.Xdc.UpdateCompatibleString(input, model) })
        {
            var layers = XDocument.Parse(xml).Descendants().Single(e => e.Name.LocalName == "ApplicationLayers");
            layers.Elements().Should().NotContain(e => e.Name.LocalName == "networkVariableChannels");
            string.Concat(layers.Nodes().Where(n => n is XComment or XProcessingInstruction)).Should().Be(notes);
            var copy = CanOpenFile.Xdc.ReadString(xml, new() { StrictParsing = true });
            copy.DeviceInfo.Fd!.Channels.Should().BeEmpty();
            CanOpenFile.Validate(copy).Should().BeEmpty();
            var directory = Environment.GetEnvironmentVariable("CIA1311_DIR");
            if (!string.IsNullOrWhiteSpace(directory))
                Validation.CanOpenFdSchema.Load(directory!).Validate(xml);
        }
    }

    [Theory]
    [InlineData(" v:keep=\"1\"", "")]
    [InlineData("", "<v:extra/>")]
    [InlineData("", "vendor text")]
    public void LastChannelRemoval_RejectsLossOfContainerExtensions(string attribute, string content)
    {
        var input = Channels("").Replace("<!--keep-->", content)
            .Replace("xmlns:v=\"urn:vendor\"", "xmlns:v=\"urn:vendor\"" + attribute);
        var model = CanOpenFile.Xdc.ReadString(input);
        model.DeviceInfo.Fd!.Channels.Clear();
        model.DeviceInfo.DynamicChannelsSupported = 0;
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateCompatibleString(input, model));
    }

    [Fact]
    public void ChannelRemovalRejectsNestedExtensions()
    {
        var plain = CanOpenFile.Xdc.ReadString(Channels(" xmlns:x=\"urn:test\"")
            .Replace(" xmlns:v=\"urn:vendor\"", "").Replace("<!--keep-->", ""));
        plain.DeviceInfo.Fd!.Channels.Clear();
        CanOpenFile.Xdc.WriteToString(plain).Should().NotContain("<networkVariableChannels");
        var nested = CanOpenFile.Xdc.ReadString(Channels("").Replace("byteAlignment=\"4\"/>",
            "byteAlignment=\"4\"><v:extra/></networkVariableChannel>"));
        nested.DeviceInfo.Fd!.Channels.Clear();
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(nested));
    }

    [Theory]
    [InlineData("  ", false)]
    [InlineData("vendor", true)]
    public void ChannelTextMustNotDisappear(string text, bool rejected)
    {
        var model = CanOpenFile.Xdc.ReadString(Channels("").Replace("byteAlignment=\"4\"/>",
            $"byteAlignment=\"4\">{text}</networkVariableChannel>"));
        model.DeviceInfo.Fd!.Channels.Clear();
        if (rejected)
            Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model));
        else
            CanOpenFile.Xdc.WriteToString(model).Should().NotContain("<networkVariableChannel ");
    }

    [Fact]
    public void UnrepresentableEditsFailBeforeOutput()
    {
        var input = Channels("");
        var model = CanOpenFile.Xdc.ReadString(input);
        var channels = model.DeviceInfo.Fd!.Channels;
        var channel = channels[0];
        foreach (var access in new[] { channel.Access with { Modification = true }, channel.Access with { ElementName = "X" },
            channel.Access with { IsBoolean = true } })
        {
            channels[0] = channel with { Access = access };
            Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateCompatibleString(input, model));
        }
        foreach (var apply in new Action<EdsDcfNet.Models.DeviceConfigurationFile>[]
        {
            c => c.FileInfo.CreationTime = "25:61:01",
            c => c.FileInfo.ModificationDate = "invalid",
            c => c.FileInfo.ModificationTime = "bad",
            c => c.DeviceInfo.OrderCode = "unsupported",
            c => c.DeviceInfo.Versions.Add(new()),
            c => c.DeviceInfo.OrderNumbers.Add(new())
        })
        {
            var config = CanOpenFile.Xdc.ReadString(Probe);
            apply(config);
            Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(config));
        }
    }
}
