namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;
using static CanOpenFdMetadata;
using static CanOpenFdReaderTests;
using static EdsDcfNet.CanOpenFdTextGroup;

public class CanOpenFdTranslationTests
{
    private static string Xml => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Languages.xdc"));

    [Fact]
    public void TranslationEdit_ChangesOnlyTheSelectedValue()
    {
        const string extra = "<v:label xmlns:v='urn:lab'>Zähler</v:label><!--preserve-->";
        var xml = Xml.Replace("Zähler</label>", "Zähler</label>" + extra);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        var clone = ModelCloner.CloneDeviceInfo(info);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
        var texts = GetTexts(info, Capabilities);
        texts[3].Should().Be(new CanOpenFdText("de", "Beschreibung", true, "urn:counter"));
        SetText(info, Capabilities, 2, texts[2] with { Text = "Zähler & Uhr" });
        var result = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        result.Should().Be(xml.Replace("Zähler</label>", "Zähler &amp; Uhr</label>"));
        info.Fd!.Capabilities.Should().Equal("Counter and status", "Zähler & Uhr", "Status");
        GetTexts(clone, Capabilities)[2].Text.Should().Be("Zähler");
        SetText(info, Capabilities, 3, new("de-AT", "Details", true, "urn:new"));
        SetText(info, Capabilities, 1, new("fr", "État"), 1);
        SetText(info, Capabilities, 0, null);
        info.Fd.SupportedLanguages = "en de de-AT fr";
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        edited.Should().Contain(extra);
        var read = CanOpenFile.Xdc.ReadString(edited).DeviceInfo;
        GetTexts(read, Capabilities).Should().Equal(GetTexts(info, Capabilities));
        GetTexts(read, Capabilities, 1).Should().Equal(GetTexts(info, Capabilities, 1));
        read.Fd!.SupportedLanguages.Should().Be("en de de-AT fr");
    }

    [Fact]
    public void Vendor_PreservesOrderAndSynchronizesPrimaryLabel()
    {
        var model = CanOpenFile.Xdc.ReadString(Xml);
        var info = model.DeviceInfo;
        info.VendorName = "Changed";
        GetTexts(info, Vendor)[0].Text.Should().Be("Changed");
        SetText(info, Vendor, 2, new("fr", "Exemple"));
        SetText(info, Vendor, 0, null);
        info.VendorName.Should().Be("Beispiel");
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated))
            .ToString().Should().Contain("lang fr");
        info.Fd!.SupportedLanguages = "en de fr";
        var edited = CanOpenFile.Xdc.UpdateString(Xml, model);
        var normal = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        foreach (var output in new[] { normal, edited })
            GetTexts(CanOpenFile.Xdc.ReadString(output).DeviceInfo, Vendor).Should().Equal(GetTexts(info, Vendor));
        var eds = CanOpenFile.Xdd.ReadString(Description);
        GetTexts(eds.DeviceInfo, Vendor).Should().BeEmpty();
        SetText(eds.DeviceInfo, Vendor, 0, new("fr", "Exemple"));
        CanOpenFile.Xdd.UpdateString(Description, eds).Should().Contain("Exemple");
        SetText(eds.DeviceInfo, Vendor, 0, null);
        CanOpenFile.Xdd.UpdateString(Description, eds).Should().Be(Description);
    }

    [Fact]
    public void LegacyDeviceName_RequiresExplicitLossReview()
    {
        var xml = Description.Replace(">Counter</deviceName>", "><label lang='en'>Counter</label><label lang='de'>Zähler</label></deviceName>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        GetTexts(model.DeviceInfo, LegacyDeviceName)[1].Text.Should().Be("Zähler");
        Assert.Throws<ArgumentException>(() => SetText(model.DeviceInfo, LegacyDeviceName, 1, new("de", "Text", true)));
        SetText(model.DeviceInfo, LegacyDeviceName, 1, new("de", "Messgerät"));
        var result = CanOpenFile.Xdd.UpdateCompatibleString(xml, model);
        result.Should().Be(xml.Replace("Zähler", "Messgerät"));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model));
        var export = CanOpenFile.Xdd.ExportCanonicalString(result, "1234ABCD_Device.xdd");
        export.Losses.Should().ContainSingle(d => d.Path == "DeviceIdentity/deviceName");
        CanOpenFile.Xdd.ExportCanonicalString(export.Xml, "1234ABCD_Device.xdd").Losses.Should().BeEmpty();
        SetText(model.DeviceInfo, LegacyDeviceName, 0, null);
        model.DeviceInfo.ProductName.Should().Be("Messgerät");
        Assert.Throws<InvalidOperationException>(() => SetText(model.DeviceInfo, LegacyDeviceName, 0, null));
    }

    [Fact]
    public void Description_CanBecomeALabelWithoutRetainingTheUri()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml);
        var info = device.DeviceInfo;
        SetText(info, Capabilities, 3, new("de-AT", "Gerät"));
        SetText(info, Vendor, 1, new("de", "Hersteller", true, "urn:vendor"));
        var result = CanOpenFile.Xdc.UpdateCompatibleString(Xml, device);
        result.Should().NotContain("urn:counter").And.Contain("urn:vendor");
        var copy = CanOpenFile.Xdc.ReadString(result).DeviceInfo;
        GetTexts(copy, Vendor).Should().Equal(GetTexts(info, Vendor));
        GetTexts(copy, Capabilities).Should().Equal(GetTexts(info, Capabilities));
        var canonical = CanOpenFile.Xdc.ExportCanonicalString(result, "Languages.xdc");
        canonical.Losses.Should().BeEmpty();
        CanOpenFile.Xdc.ExportCanonicalString(canonical.Xml, "Languages.xdc").Xml.Should().Be(canonical.Xml);
    }

    [Fact]
    public void ProtectedAnnotations_AreNotSilentlyDropped()
    {
        var xml = Xml.Replace("lang=\"de\">Beispiel", "lang=\"de\" xmlns:v='urn:lab' v:tag='42'>Beispiel");
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        Assert.Throws<InvalidOperationException>(() => SetText(info, Vendor, 1, null));
        SetText(info, Vendor, 1, new("de", "Bearbeitet"));
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml.Replace("Beispiel", "Bearbeitet"));
        Assert.Throws<ArgumentException>(() => SetText(info, Vendor, 1, new("", "Text")));
        Assert.Throws<ArgumentException>(() => SetText(info, Vendor, 1, new("en", null!)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SetText(info, Vendor, 3, new("en", "Text")));
    }

    [Theory]
    [InlineData("<!--before-->Zähler", "<!--before-->Uhr")]
    [InlineData("<?note keep?>Zähler", "<?note keep?>Uhr")]
    [InlineData("<![CDATA[Zähler]]>", "<![CDATA[Uhr]]>")]
    [InlineData("Zäh<!--keep-->ler", "Uhr<!--keep-->")]
    [InlineData("<!--only-->", "<!--only-->Uhr")]
    public void AnnotatedText_RetainsTheFirstTextSlot(string content, string expected)
    {
        var xml = Xml.Replace("Zähler", content);
        var model = CanOpenFile.Xdc.ReadString(xml);
        SetText(model.DeviceInfo, Capabilities, 2, new("de", "Uhr"));
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(Xml.Replace("Zähler", expected));
        CanOpenFile.Xdc.UpdateString(xml, model).Should().Be(Xml.Replace("Zähler", expected));
        CanOpenFile.Xdc.WriteToString(model).Should().Contain(expected);
    }

    [Fact]
    public void LegacyDescription_CanBeRemovedBesideTheLastName()
    {
        const string description = "<description lang='de'>Zusatz</description>";
        var xml = Description.Replace(">Counter</deviceName>", "><label lang='en'>Counter</label>" + description + "</deviceName>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        SetText(model.DeviceInfo, LegacyDeviceName, 1, null);
        CanOpenFile.Xdd.UpdateCompatibleString(xml, model).Should().Be(xml.Replace(description, ""));
    }

    [Fact]
    public void MissingMetadata_DoesNotInventTranslations()
    {
        Assert.Throws<ArgumentException>(() => GetTexts(null!, Vendor));
        var input = Description.Replace("<deviceName>Counter</deviceName>", "<vendorInfo><description lang='de'>Firma</description></vendorInfo>");
        var model = CanOpenFile.Xdd.ReadString(input);
        GetTexts(model.DeviceInfo, LegacyDeviceName).Should().BeEmpty();
        GetTexts(model.DeviceInfo, Vendor).Should().ContainSingle().Which.IsDescription.Should().BeTrue();
        CanOpenFile.Xdd.UpdateCompatibleString(input, model).Should().Be(input);
        var legacy = CanOpenFile.Xdc.ReadString(Xml.Replace("lang=\"de\">Zähler", ">Zähler"));
        GetTexts(legacy.DeviceInfo, Capabilities)[2].Language.Should().BeEmpty();
    }

    [Theory]
    [InlineData("<vendorInfo xml:lang='de'><label lang='de'>Firma</label></vendorInfo>")]
    [InlineData("<vendorInfo><label lang='de'>Firma</label><!--keep--></vendorInfo>")]
    [InlineData("<vendorInfo>extra<label lang='de'>Firma</label></vendorInfo>")]
    public void RemovingLastVendorEntry_ProtectsOtherMetadata(string vendor)
    {
        var model = CanOpenFile.Xdd.ReadString(Description.Replace("<deviceName>", vendor + "<deviceName>"));
        Assert.Throws<InvalidOperationException>(() => SetText(model.DeviceInfo, Vendor, 0, null));
    }

    [Fact]
    public void MixedVendorName_CannotBeOverwrittenByScalarAlias()
    {
        var model = CanOpenFile.Xdc.ReadString(Xml.Replace("Example</label>", "<extra xmlns='urn:lab'/>Example</label>"));
        model.DeviceInfo.VendorName = "Changed";
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model));
    }

    [Fact]
    public void ExistingLegacyDescription_CanBeEditedAndExportedWithNotice()
    {
        const string description = "<description lang='de'>Zusatz</description>";
        var xml = Description.Replace(">Counter</deviceName>", "><label lang='en'>Counter</label>" + description + "</deviceName>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        var original = GetTexts(model.DeviceInfo, LegacyDeviceName)[1];
        Assert.Throws<ArgumentException>(() => SetText(model.DeviceInfo, LegacyDeviceName, 2, original));
        SetText(model.DeviceInfo, LegacyDeviceName, 1, original);
        CanOpenFile.Xdd.UpdateCompatibleString(xml, model).Should().Be(xml);
        SetText(model.DeviceInfo, LegacyDeviceName, 1, original with { Language = "fr", Text = "Note" });
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(xml, model);
        edited.Should().Be(xml.Replace(description, "<description lang='fr'>Note</description>"));
        var result = CanOpenFile.Xdd.ExportCanonicalString(edited, "1234ABCD_Device.xdd");
        result.Losses.Should().ContainSingle(d => d.Path == "DeviceIdentity/deviceName");
        CanOpenFile.Xdd.ReadString(result.Xml).DeviceInfo.ProductName.Should().Be("Counter");
    }

    [Fact]
    public void NestedVendorLabel_PreservesValueAndRejectsConflictingAliasAtomically()
    {
        var xml = Xml.Replace("Example</label>", "<item xmlns='urn:lab'>Name</item></label>");
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        var written = CanOpenFile.Xdc.WriteToString(model);
        CanOpenFile.Xdc.ReadString(written).DeviceInfo.VendorName.Should().Be("Name");
        info.VendorName = "Other";
        Assert.Throws<InvalidOperationException>(() => SetText(info, Vendor, 1, new("de", "Geändert")));
        info.VendorName = "Name";
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
        SetText(info, Vendor, 1, new("de", "Geändert"));
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml.Replace("Beispiel", "Geändert"));
    }

    [Fact]
    public void DescriptionWithoutName_CannotBeFlattened()
    {
        var xml = Description.Replace(">Counter</deviceName>", "><description lang='de'>Not a label</description></deviceName>");
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.ExportCanonicalString(xml, "1234ABCD_Device.xdd"));
    }

    [Fact]
    public void Conversion_RebasesTranslationsWhenTheWriterCreatesAVendorLabel()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        SetText(eds.DeviceInfo, Vendor, 0, new("de", "Info", true));
        eds.DeviceInfo.VendorName = "Pending";
        var device = CanOpenFdConverter.Commission(eds, "Unit.xdc", 7, 21);
        SetText(device.DeviceInfo, Vendor, 1, null);
        GetTexts(device.DeviceInfo, Vendor).Should().Equal(new CanOpenFdText("de", "Info", true));
        eds.DeviceInfo.VendorName.Should().Be("Pending");

        device.DeviceInfo.VendorName = "New";
        var copy = CanOpenFdConverter.ToDescription(device, "1234ABCD_Device.xdd", true);
        SetText(copy.DeviceInfo, Vendor, 1, null);
        GetTexts(copy.DeviceInfo, Vendor).Should().Equal(new CanOpenFdText("de", "Info", true));
        device.DeviceInfo.VendorName.Should().Be("New");
    }

    [Fact]
    public void ScalarFirstSave_DetachedProfileDoesNotRequireATemplate()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.DeviceInfo.Fd!.Source = null;
        var xml = CanOpenFile.Xdd.WriteToString(model);
        CanOpenFile.Xdd.UpdateCompatibleString(xml, model).Should().Be(xml);
        model.DeviceInfo.Fd.Source.Should().BeNull();
    }

    [Fact]
    public void ScalarFirstSave_AnotherScalarEditKeepsTheMaterializedLabelInPlace()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.DeviceInfo.VendorName = "Acme";
        var saved = CanOpenFile.Xdd.UpdateCompatibleString(Description, model);
        model.DeviceInfo.ProductName = "Meter";
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(saved, model);
        edited.Should().Be(saved.Replace(">Counter</deviceName>", ">Meter</deviceName>"));
        model.DeviceInfo.VendorName = "New name";
        CanOpenFile.Xdd.UpdateCompatibleString(edited, model).Should().Be(edited.Replace("Acme", "New name"));
    }

    [Fact]
    public void ScalarFirstSave_NewVendorLabelKeepsItsSpellingOnLanguageChange()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.DeviceInfo.VendorName = "Acme";
        var saved = CanOpenFile.Xdd.UpdateCompatibleString(Description, model);
        SetText(model.DeviceInfo, Vendor, 0, new("de", "Acme"));
        CanOpenFile.Xdd.UpdateCompatibleString(saved, model).Should().Be(
            saved.Replace("lang=\"en\">Acme", "lang=\"de\">Acme"));
    }

    [Theory]
    [InlineData(null, "en")]
    [InlineData("fr-CA en", "fr-CA")]
    public void PendingVendorName_IsMaterializedBeforeAddingDescriptions(string? languages, string expected)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var info = model.DeviceInfo;
        info.Fd!.SupportedLanguages = languages;
        info.VendorName = "Acme";
        GetTexts(info, Vendor).Should().Equal(new CanOpenFdText(expected, "Acme"));
        SetText(info, Vendor, 0, new("en", "Info", IsDescription: true));
        info.VendorName.Should().Be("Acme");
        var output = CanOpenFile.Xdd.UpdateCompatibleString(Description, model);
        foreach (var xml in new[] { output, CanOpenFile.Xdd.WriteToString(model) })
        {
            var copy = CanOpenFile.Xdd.ReadString(xml).DeviceInfo;
            copy.VendorName.Should().Be("Acme");
            GetTexts(copy, Vendor).Should().Equal(new CanOpenFdText("en", "Info", true), new CanOpenFdText(expected, "Acme"));
        }
    }

    [Fact]
    public void ScalarVendorName_AfterLabelRemoval_LeavesDescriptionsIntact()
    {
        var model = CanOpenFile.Xdc.ReadString(Xml);
        var info = model.DeviceInfo;
        SetText(info, Vendor, 1, new("de", "Info", true));
        SetText(info, Vendor, 0, null);
        info.VendorName = "Acme";
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(Xml, model);
        GetTexts(CanOpenFile.Xdc.ReadString(edited).DeviceInfo, Vendor).Should().Equal(GetTexts(info, Vendor));
    }

    [Fact]
    public void PendingVendorName_CanBeReplacedAndExplicitlyRemoved()
    {
        const string vendor = "<vendorInfo><label lang='en'>Original</label></vendorInfo>";
        var xml = Description.Replace("<deviceName>", vendor + "<deviceName>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        var info = model.DeviceInfo;
        SetText(info, Vendor, 0, null);
        info.VendorName = "Pending";
        SetText(info, Vendor, 0, new("de", "Ersatz"));
        info.VendorName.Should().Be("Ersatz");
        SetText(info, Vendor, 0, null);
        info.VendorName = "Pending";
        SetText(info, Vendor, 0, null);
        info.VendorName.Should().BeEmpty();
        CanOpenFile.Xdd.UpdateCompatibleString(xml, model).Should().Be(Description);
    }

    [Fact]
    public void PendingVendorName_AllowsAppendingAnotherLabel()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.DeviceInfo.VendorName = "Acme";
        SetText(model.DeviceInfo, Vendor, 1, new("de", "Firma"));
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(Description, model);
        GetTexts(CanOpenFile.Xdd.ReadString(edited).DeviceInfo, Vendor)
            .Should().Equal(new CanOpenFdText("en", "Acme"), new CanOpenFdText("de", "Firma"));
    }

    [Fact]
    public void DuplicateLabels_WithRedundantNamespace_UseRawSourcePositions()
    {
        const string first = "<label lang='en'>First</label>";
        const string second = "<label xmlns='http://www.canopenfd.org/xml/1.0' lang='en'><!--keep-->Second</label>";
        var xml = Xml.Replace("<label lang=\"en\">Status</label>", first + second);
        var model = CanOpenFile.Xdc.ReadString(xml);
        SetText(model.DeviceInfo, Capabilities, 0, null, 1);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml.Replace(first, ""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScalarFirstSave_KeepsDuplicateVendorPositions(bool editAnotherGroup)
    {
        const string first = "<label lang='en'>First</label>";
        const string second = "<label lang='en'><!--keep-->Second</label>";
        var xml = Xml.Replace("<label lang=\"en\">Example</label>", first)
            .Replace("<label lang=\"de\">Beispiel</label>", second);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        if (editAnotherGroup)
            SetText(info, Capabilities, 0, new("en", "Other"));
        info.VendorName = "Acme";
        var saved = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        SetText(info, Vendor, 0, null);
        CanOpenFile.Xdc.UpdateCompatibleString(saved, model).Should().Be(saved.Replace("<label lang='en'>Acme</label>", ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScalarFirstSave_ThenLanguageChange_EditsOnlyTheAttribute(bool vendor)
    {
        const string labels = "<label lang='de'><!--keep-->Erste</label><label lang='en'>Second</label>";
        var xml = vendor
            ? Description.Replace("<deviceName>", "<vendorInfo>" + labels + "</vendorInfo><deviceName>")
            : Description.Replace(">Counter</deviceName>", ">" + labels + "</deviceName>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        if (vendor)
            model.DeviceInfo.VendorName = "Acme";
        else
            model.DeviceInfo.ProductName = "Acme";
        var saved = CanOpenFile.Xdd.UpdateCompatibleString(xml, model);
        SetText(model.DeviceInfo, vendor ? Vendor : LegacyDeviceName, 0, new("en", "Acme"));
        CanOpenFile.Xdd.UpdateCompatibleString(saved, model).Should().Be(saved.Replace("lang='de'", "lang='en'"));
    }

    [Fact]
    public void SavingAClone_DoesNotChangeTheOriginalVendorBaseline()
    {
        const string first = "<label lang=\"en\">Example</label>";
        const string second = "<label lang='en'><!--keep-->Other</label>";
        var xml = Xml.Replace("<label lang=\"de\">Beispiel</label>", second);
        var model = CanOpenFile.Xdc.ReadString(xml);
        SetText(model.DeviceInfo, Vendor, 0, new("en", "Edited"));
        var saved = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        var clone = CanOpenFile.Xdc.ReadString(saved);
        clone.DeviceInfo = ModelCloner.CloneDeviceInfo(model.DeviceInfo);
        clone.DeviceInfo.VendorName = "Clone";
        SetText(clone.DeviceInfo, Capabilities, 0, new("en", "Different"));
        CanOpenFile.Xdc.UpdateCompatibleString(saved, clone).Should().Contain(">Clone</label>");
        SetText(model.DeviceInfo, Vendor, 0, null);
        CanOpenFile.Xdc.UpdateCompatibleString(saved, model).Should().Be(xml.Replace(first, ""));
    }

    [Fact]
    public void UnrelatedBaseline_MatchesByLanguageWithoutReusingOldPositions()
    {
        var model = CanOpenFile.Xdc.ReadString(Xml);
        SetText(model.DeviceInfo, Capabilities, 2, new("de", "Uhr"));
        var changed = Xml.Replace("Zähler", "Extern");
        CanOpenFile.Xdc.UpdateCompatibleString(changed, model).Should().Be(Xml.Replace("Zähler", "Uhr"));
    }

    [Fact]
    public void SubsequentSave_AfterRemoval_PreservesTheSavedSpelling()
    {
        var model = CanOpenFile.Xdc.ReadString(Xml);
        var info = model.DeviceInfo;
        SetText(info, Capabilities, 0, null);
        var saved = CanOpenFile.Xdc.UpdateCompatibleString(Xml, model);
        SetText(info, Capabilities, 1, GetTexts(info, Capabilities)[1] with { Text = "Uhr" });
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(saved, model);
        edited.Should().Be(saved.Replace("Zähler", "Uhr"));
        CanOpenFile.Xdc.UpdateCompatibleString(Xml, model).Should().Be(edited);
        SetText(info, Capabilities, 0, null);
        CanOpenFile.Xdc.UpdateCompatibleString(edited, model).Should().Be(edited.Replace(
            "<description lang=\"en\">One TPDO carries ten bytes of process data.</description>", ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SubsequentSave_PreservesTheSurvivingDuplicate(bool append)
    {
        const string first = "<label lang='en'>First</label>";
        const string second = "<label lang='en'><!--keep--><![CDATA[Second]]></label>";
        var xml = Xml.Replace("<label lang=\"en\">Status</label>", first + second);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        SetText(info, Capabilities, 0, new("en", "Changed"), 1);
        var saved = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        SetText(info, Capabilities, 0, null, 1);
        SetText(info, Capabilities, 0, new("de", "Zwei"), 1);
        if (append)
            SetText(info, Capabilities, 1, new("de", "Third"), 1);
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(saved, model);
        edited.Should().Contain("<label lang='de'><!--keep--><![CDATA[Zwei]]></label>").And.NotContain("Changed");
        if (append)
        {
            SetText(info, Capabilities, 1, new("de", "Drei"), 1);
            CanOpenFile.Xdc.UpdateCompatibleString(edited, model).Should().Be(edited.Replace("Third", "Drei"));
        }
    }

    [Fact]
    public void DuplicateLanguages_KeepTheirSourceSlotsAcrossStructuralEdits()
    {
        const string first = "<label lang='en'>First</label>";
        const string second = "<label lang='en'><!--keep--><![CDATA[Second]]></label>";
        var xml = Xml.Replace("<label lang=\"en\">Status</label>", first + second);
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        SetText(info, Capabilities, 0, null, 1);
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml.Replace(first, ""));
        SetText(info, Capabilities, 0, new("de", "Zwei"), 1);
        SetText(info, Capabilities, 1, new("en", "Next"), 1);
        SetText(info, Capabilities, 1, new("fr", "Autre", true), 1);
        SetText(info, Vendor, 0, new("fr", "Exemple"));
        var result = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        result.Should().Contain("<label lang='de'><!--keep--><![CDATA[Zwei]]></label>").And.NotContain("First");
        GetTexts(CanOpenFile.Xdc.ReadString(result).DeviceInfo, Capabilities, 1).Should().Equal(GetTexts(info, Capabilities, 1));
    }

    [Fact]
    public void CData_AcceptsTerminatorAsText()
    {
        var xml = Xml.Replace("Zähler", "<![CDATA[Zähler]]>");
        var model = CanOpenFile.Xdc.ReadString(xml);
        SetText(model.DeviceInfo, Capabilities, 2, new("de", "a]]>b]]>c"));
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(xml, model);
        edited.Should().Be(Xml.Replace("Zähler", "<![CDATA[a]]]]><![CDATA[>b]]]]><![CDATA[>c]]>"));
        foreach (var result in new[] { edited, CanOpenFile.Xdc.WriteToString(model) })
            GetTexts(CanOpenFile.Xdc.ReadString(result).DeviceInfo, Capabilities)[2].Text.Should().Be("a]]>b]]>c");
    }

    [Fact]
    public void RejectedEdits_LeaveDocumentIntact()
    {
        var xml = Xml.Replace("Zähler</label>", "Zähler<!--note--></label>").Replace("Beschreibung</description>", "<ext xmlns='urn:lab'/></description>");
        var model = CanOpenFile.Xdc.ReadString(xml);
        var info = model.DeviceInfo;
        GetTexts(info, LegacyDeviceName).Should().BeEmpty();
        Assert.Throws<ArgumentException>(() => GetTexts(new DeviceInfo(), Vendor));
        Assert.Throws<ArgumentOutOfRangeException>(() => GetTexts(info, Vendor, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => GetTexts(info, Capabilities, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => GetTexts(info, (CanOpenFdTextGroup)50));
        Assert.Throws<ArgumentOutOfRangeException>(() => SetText(info, Capabilities, -1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => SetText(info, Capabilities, 4, null));
        Assert.Throws<InvalidOperationException>(() => SetText(info, LegacyDeviceName, 0, new("fr", "Nom")));
        Assert.Throws<InvalidOperationException>(() => SetText(info, Capabilities, 2, null));
        Assert.Throws<InvalidOperationException>(() => SetText(info, Capabilities, 3, null));
        Assert.Throws<InvalidOperationException>(() => SetText(info, Capabilities, 0, null, 1));
        Assert.Throws<ArgumentException>(() => SetText(info, Vendor, 0, new("de_AT", "Name")));
        Assert.Throws<ArgumentException>(() => SetText(info, Vendor, 0, new("de", "Name", Uri: "urn:name")));
        CanOpenFile.Xdc.UpdateCompatibleString(xml, model).Should().Be(xml);
    }
}
