namespace EdsDcfNet.Tests;

using System.Text;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;

public class CanOpenFdEncodingTests
{
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };

    [Theory]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", false)]
    [InlineData("iso-8859-1", false)]
    public async Task ByteInput_PreservesTolerantDecodingAndRejectsLegacyEncoding(string name, bool bom)
    {
        var enc = Encoding.GetEncoding(name);
        byte[] Bytes(string xml) => (bom ? enc.GetPreamble() : Array.Empty<byte>())
            .Concat(enc.GetBytes(xml.Replace("Counter", "Zähler"))).ToArray();
        var declaration = $"<?xml version='1.0' encoding='{name}'?>";
        var description = declaration + Description;
        var configuration = declaration + Probe[(Probe.IndexOf("?>", StringComparison.Ordinal) + 2)..];
        CanOpenFile.Xdd.ReadString(description, Strict).DeviceInfo.Fd.Should().NotBeNull();
        CanOpenFile.Xdc.ReadString(configuration, Strict).DeviceInfo.Fd.Should().NotBeNull();
        using var stream = new ForwardOnly(Bytes(description));
        CanOpenFile.Xdd.ReadStream(stream).DeviceInfo.Fd.Should().NotBeNull();
        using var rejected = new ForwardOnly(Bytes(description));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadStream(rejected, Strict)).Message.Should().Contain("UTF-8");
        using var asyncStream = new ForwardOnly(Bytes(configuration));
        var error = await Assert.ThrowsAsync<EdsParseException>(() =>
            CanOpenFile.Xdc.ReadStreamAsync(asyncStream, Strict, TestContext.Current.CancellationToken));
        error.Message.Should().Contain("UTF-8").And.Contain(enc.WebName);
        error.Code.Should().Be(name == "iso-8859-1"
            ? ParseDiagnosticCodes.XddFdEncodingDeclaration : ParseDiagnosticCodes.XddFdEncodingSignature);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, Bytes(configuration));
            CanOpenFile.Xdc.ReadFile(path).DeviceInfo.Fd.Should().NotBeNull();
            Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadFile(path, Strict)).Message.Should().Contain("UTF-8");
            File.WriteAllBytes(path, Bytes(description));
            var failure = await Assert.ThrowsAsync<EdsParseException>(() =>
                CanOpenFile.Xdd.ReadFileAsync(path, Strict, TestContext.Current.CancellationToken));
            failure.Message.Should().Contain("UTF-8");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Strict_ChecksBomAndDeclarationIndependently()
    {
        var bom = new UTF8Encoding(true).GetPreamble();
        using var valid = new ForwardOnly(bom.Concat(Encoding.UTF8.GetBytes(Description)).ToArray());
        CanOpenFile.Xdd.ReadStream(valid, Strict).DeviceInfo.Fd.Should().NotBeNull();
        using var plain = new ForwardOnly(Encoding.UTF8.GetBytes(Probe.Replace("utf-8", "UTF-8")));
        CanOpenFile.Xdc.ReadStream(plain, Strict).DeviceInfo.Fd.Should().NotBeNull();
        using var conflict = new ForwardOnly(bom.Concat(Encoding.UTF8.GetBytes(Probe.Replace("utf-8", "iso-8859-1"))).ToArray());
        var declaration = Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadStream(conflict, Strict));
        declaration.Code.Should().Be(ParseDiagnosticCodes.XddFdEncodingDeclaration);
        declaration.Message.Should().Contain("iso-8859-1").And.Contain("UTF-8");
        using var explicitUtf8 = new ForwardOnly(Encoding.UTF8.GetBytes(Description));
        CanOpenFile.Xdd.ReadStream(explicitUtf8, new() { StrictParsing = true, Encoding = Encoding.UTF8 }).DeviceInfo.Fd.Should().NotBeNull();
        using var forced = new ForwardOnly(Encoding.UTF8.GetBytes(Description));
        var options = new CanOpenFileOptions { StrictParsing = true, Encoding = Encoding.ASCII };
        var forcedError = Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadStream(forced, options));
        forcedError.Code.Should().Be(ParseDiagnosticCodes.XddFdEncodingOverride);
        forcedError.Message.Should().Contain("CanOpenFileOptions.Encoding").And.Contain(Encoding.ASCII.WebName).And.Contain("UTF-8");
    }

    [Fact]
    public void DeferredSchema_RejectsWideInputBeforeLoadingAndSkipsClassic()
    {
        var options = new CanOpenFdReadOptions
        {
            ApplyToFdOnly = true,
            DeferredSchema = new Lazy<CanOpenFdSchema>(() => throw new InvalidOperationException())
        };
        static Stream Wide(string xml) => new ForwardOnly(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(xml)).ToArray());
        using var fd = Wide(Description);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadStream(fd, options)).Message.Should().Contain("UTF-8");
        using var classic = Wide(File.ReadAllText("Fixtures/sample_device.xdd"));
        CanOpenFile.Xdd.ReadStream(classic, options).DeviceInfo.Fd.Should().BeNull();
    }

    private sealed class ForwardOnly(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
    }
}
