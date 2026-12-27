namespace EdsDcfNet.Checker;

using System.Text.Json;
using EdsDcfNet.Exceptions;

internal static class ArchiveCommand
{
    private const string Usage = "Usage: edsdcf-check archive <file.eds|file.dcf|file.xdd|file.xdc>";

    public static int Run(string[] args)
    {
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (args.Length != 1 || Path.GetExtension(args[0]).ToLowerInvariant() is not (".eds" or ".dcf" or ".xdd" or ".xdc"))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        string path = args[0];
        string format = Path.GetExtension(path)[1..].ToLowerInvariant();
        try
        {
            var sheetRead = format switch
            {
                "eds" => CanOpenFile.Eds.ReadFileWithDiagnostics(path),
                "xdd" => CanOpenFile.Xdd.ReadFileWithDiagnostics(path),
                _ => null,
            };
            var configurationRead = format switch
            {
                "dcf" => CanOpenFile.Dcf.ReadFileWithDiagnostics(path),
                "xdc" => CanOpenFile.Xdc.ReadFileWithDiagnostics(path),
                _ => null,
            };

            var sheet = sheetRead?.Model;
            var configuration = configurationRead?.Model;
            var dictionary = sheet?.ObjectDictionary ?? configuration!.ObjectDictionary;
            var payload = new
            {
                schemaVersion = 1,
                kind = "device",
                tool = new { name = "edsdcf-check", version = Reports.ToolVersion },
                fileName = Path.GetFileName(path),
                format,
                fileInfo = sheet?.FileInfo ?? configuration!.FileInfo,
                deviceInfo = sheet?.DeviceInfo ?? configuration!.DeviceInfo,
                commissioning = configuration?.DeviceCommissioning,
                objects = dictionary.Objects.Values.OrderBy(o => o.Index),
                validation = new
                {
                    reader = sheetRead?.Diagnostics ?? configurationRead!.Diagnostics,
                    model = sheet is null ? CanOpenFile.Validate(configuration!) : CanOpenFile.Validate(sheet),
                    source = format is "eds" or "dcf" ? Program.CheckFile(path, runLibrary: false) : null,
                },
            };
            Console.WriteLine(JsonSerializer.Serialize(payload, Reports.JsonOptions));
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EdsParseException or JsonException or NotSupportedException)
        {
            Console.Error.WriteLine(path + ": " + ex.Message);
            return 2;
        }
    }
}
