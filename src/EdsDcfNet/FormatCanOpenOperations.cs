namespace EdsDcfNet;

using EdsDcfNet.Exceptions;

/// <summary>
/// Shared read/write operations for a CiA CANopen file format model.
/// </summary>
/// <typeparam name="TModel">The in-memory model type for the format.</typeparam>
/// <threadsafety>
/// The built-in instances exposed through <see cref="CanOpenFile"/>'s format entry points are
/// safe to call concurrently: they hold only immutable delegates and construct a fresh
/// reader/writer per call, and strict-mode, domain-default, and encoding state are scoped per call via
/// <see cref="AsyncLocal{T}"/>, so concurrent calls with different
/// <see cref="CanOpenFileOptions.StrictParsing"/>,
/// <see cref="CanOpenFileOptions.ApplyDomainDataTypeDefault"/>, or
/// <see cref="CanOpenFileOptions.Encoding"/>
/// values do not interfere. This guarantee does
/// <b>not</b> extend automatically to subclasses or custom delegates — supplied delegates and
/// overrides must not capture mutable shared state. The models passed to and returned from
/// these operations are plain mutable objects and are <b>not</b> thread-safe — a model must
/// not be mutated while it is being written, validated, or converted. Stream overloads
/// operate directly on the caller's stream and file-based overloads contend on the
/// external file system: concurrent calls must each use their own (or an externally
/// synchronized) stream and target distinct paths.
/// </threadsafety>
#pragma warning disable CA1822 // Instance API exposed via CanOpenFile format entry points.
public class FormatCanOpenOperations<TModel>
{
    // Fields stay Action/Func (no named delegate types): the constructors accept
    // Action/Func, and wrapping them in named delegate types broke construction
    // for null delegates from 1.9.x subclasses (#358).
    private readonly Action<TModel, CanOpenWriteOptions?> _ensureValidForWrite;
    private readonly Func<TModel, CanOpenWriteOptions?, CancellationToken, Task>? _ensureValidForWriteAsync;
    private readonly Func<string, long, TModel> _readFile;
    private readonly Func<string, long, CancellationToken, Task<TModel>> _readFileAsync;
    private readonly Func<string, long, TModel> _readString;
    private readonly Func<Stream, long, TModel> _readStream;
    private readonly Func<Stream, long, CancellationToken, Task<TModel>> _readStreamAsync;
    private readonly Action<TModel, string> _writeFile;
    private readonly Action<TModel, Stream> _writeStream;
    private readonly Func<TModel, string, CancellationToken, Task> _writeFileAsync;
    private readonly Func<TModel, Stream, CancellationToken, Task> _writeStreamAsync;
    private readonly Func<TModel, string> _writeToString;

    /// <summary>
    /// Initializes format-specific read/write delegates.
    /// </summary>
    /// <remarks>
    /// Parameter types remain <see cref="Action{T}"/>/<see cref="Func{TResult}"/> for
    /// binary compatibility with external subclasses; each parameter's wiring
    /// contract is documented below.
    /// </remarks>
    /// <param name="ensureValidForWrite">Validates <c>(model, options)</c> before a write when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled; <see langword="null"/> options mean default (no validation).</param>
    /// <param name="readFile">Reads a model from <c>(filePath, maxInputSize)</c>; size in bytes.</param>
    /// <param name="readFileAsync">Reads a model from <c>(filePath, maxInputSize, cancellationToken)</c> asynchronously.</param>
    /// <param name="readString">Reads a model from <c>(content, maxInputSize)</c>; size is the maximum decoded content length in characters.</param>
    /// <param name="readStream">Reads a model from <c>(stream, maxInputSize)</c>; the stream is not disposed.</param>
    /// <param name="readStreamAsync">Reads a model from <c>(stream, maxInputSize, cancellationToken)</c> asynchronously; the stream is not disposed.</param>
    /// <param name="writeFile">Writes <c>(model, filePath)</c> to disk.</param>
    /// <param name="writeStream">Writes <c>(model, stream)</c>; the stream is not disposed.</param>
    /// <param name="writeFileAsync">Writes <c>(model, filePath, cancellationToken)</c> to disk asynchronously.</param>
    /// <param name="writeStreamAsync">Writes <c>(model, stream, cancellationToken)</c> asynchronously; the stream is not disposed.</param>
    /// <param name="writeToString">Serializes <c>(model)</c> to a string.</param>
    protected FormatCanOpenOperations(
        Action<TModel, CanOpenWriteOptions?> ensureValidForWrite,
        Func<string, long, TModel> readFile,
        Func<string, long, CancellationToken, Task<TModel>> readFileAsync,
        Func<string, long, TModel> readString,
        Func<Stream, long, TModel> readStream,
        Func<Stream, long, CancellationToken, Task<TModel>> readStreamAsync,
        Action<TModel, string> writeFile,
        Action<TModel, Stream> writeStream,
        Func<TModel, string, CancellationToken, Task> writeFileAsync,
        Func<TModel, Stream, CancellationToken, Task> writeStreamAsync,
        Func<TModel, string> writeToString)
        : this(
            ensureValidForWrite,
            readFile,
            readFileAsync,
            readString,
            readStream,
            readStreamAsync,
            writeFile,
            writeStream,
            writeFileAsync,
            writeStreamAsync,
            writeToString,
            ensureValidForWriteAsync: null)
    {
    }

    /// <summary>
    /// Initializes format-specific read/write delegates, including an optional async validation delegate.
    /// </summary>
    /// <remarks>
    /// See the eleven-parameter constructor for the wiring contract of the shared parameters.
    /// </remarks>
    /// <param name="ensureValidForWrite">Validates <c>(model, options)</c> before a write when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled.</param>
    /// <param name="readFile">Reads a model from <c>(filePath, maxInputSize)</c>.</param>
    /// <param name="readFileAsync">Reads a model from <c>(filePath, maxInputSize, cancellationToken)</c> asynchronously.</param>
    /// <param name="readString">Reads a model from <c>(content, maxInputSize)</c>.</param>
    /// <param name="readStream">Reads a model from <c>(stream, maxInputSize)</c>; the stream is not disposed.</param>
    /// <param name="readStreamAsync">Reads a model from <c>(stream, maxInputSize, cancellationToken)</c> asynchronously; the stream is not disposed.</param>
    /// <param name="writeFile">Writes <c>(model, filePath)</c> to disk.</param>
    /// <param name="writeStream">Writes <c>(model, stream)</c>; the stream is not disposed.</param>
    /// <param name="writeFileAsync">Writes <c>(model, filePath, cancellationToken)</c> to disk asynchronously.</param>
    /// <param name="writeStreamAsync">Writes <c>(model, stream, cancellationToken)</c> asynchronously; the stream is not disposed.</param>
    /// <param name="writeToString">Serializes <c>(model)</c> to a string.</param>
    /// <param name="ensureValidForWriteAsync">Optional async counterpart of <paramref name="ensureValidForWrite"/> taking <c>(model, options, cancellationToken)</c>; when <see langword="null"/>, validated async writes fall back to the synchronous delegate.</param>
    protected FormatCanOpenOperations(
        Action<TModel, CanOpenWriteOptions?> ensureValidForWrite,
        Func<string, long, TModel> readFile,
        Func<string, long, CancellationToken, Task<TModel>> readFileAsync,
        Func<string, long, TModel> readString,
        Func<Stream, long, TModel> readStream,
        Func<Stream, long, CancellationToken, Task<TModel>> readStreamAsync,
        Action<TModel, string> writeFile,
        Action<TModel, Stream> writeStream,
        Func<TModel, string, CancellationToken, Task> writeFileAsync,
        Func<TModel, Stream, CancellationToken, Task> writeStreamAsync,
        Func<TModel, string> writeToString,
        Func<TModel, CanOpenWriteOptions?, CancellationToken, Task>? ensureValidForWriteAsync)
    {
        // Direct assignment - no wrapping, no NullReferenceException
        _ensureValidForWrite = ensureValidForWrite;
        _ensureValidForWriteAsync = ensureValidForWriteAsync;
        _readFile = readFile;
        _readFileAsync = readFileAsync;
        _readString = readString;
        _readStream = readStream;
        _readStreamAsync = readStreamAsync;
        _writeFile = writeFile;
        _writeStream = writeStream;
        _writeFileAsync = writeFileAsync;
        _writeStreamAsync = writeStreamAsync;
        _writeToString = writeToString;
    }

    /// <summary>
    /// Reads a file from disk.
    /// </summary>
    public TModel ReadFile(string filePath, CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
            return _readFile(filePath, CanOpenFileOptions.ResolveMaxInputSize(options));
    }

    /// <summary>
    /// Reads a file from disk asynchronously.
    /// </summary>
    public async Task<TModel> ReadFileAsync(
        string filePath,
        CanOpenFileOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using (EnterRead(options))
            return await _readFileAsync(filePath, CanOpenFileOptions.ResolveMaxInputSize(options), cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>
    /// Reads a file from disk and reports every lenient-mode repair as a
    /// <see cref="Diagnostics.ParseDiagnostic"/> alongside the model.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="CanOpenFileOptions.StrictParsing"/>, the parse does not throw on the
    /// first deviation: the model is returned and each coercion is reported. Diagnostics are
    /// collected through an <see cref="AsyncLocal{T}"/> sink scoped to this call, so concurrent
    /// reads do not interfere.
    /// </remarks>
    public Diagnostics.CanOpenReadResult<TModel> ReadFileWithDiagnostics(
        string filePath,
        CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
        using (var diagnostics = Diagnostics.ParseDiagnosticScope.Enter())
        {
            var model = _readFile(filePath, CanOpenFileOptions.ResolveMaxInputSize(options));
            return new Diagnostics.CanOpenReadResult<TModel>(model, diagnostics.Diagnostics);
        }
    }

    /// <summary>
    /// Reads a file from disk asynchronously and reports every lenient-mode repair as a
    /// <see cref="Diagnostics.ParseDiagnostic"/> alongside the model.
    /// </summary>
    public async Task<Diagnostics.CanOpenReadResult<TModel>> ReadFileWithDiagnosticsAsync(
        string filePath,
        CanOpenFileOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using (EnterRead(options))
        using (var diagnostics = Diagnostics.ParseDiagnosticScope.Enter())
        {
            var model = await _readFileAsync(filePath, CanOpenFileOptions.ResolveMaxInputSize(options), cancellationToken)
                .ConfigureAwait(false);
            return new Diagnostics.CanOpenReadResult<TModel>(model, diagnostics.Diagnostics);
        }
    }

    /// <summary>
    /// Reads from a string.
    /// </summary>
    public TModel ReadString(string content, CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
            return _readString(content, CanOpenFileOptions.ResolveMaxInputSize(options));
    }

    /// <summary>
    /// Reads from a stream. The stream is not disposed.
    /// </summary>
    public TModel ReadStream(Stream stream, CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
            return _readStream(stream, CanOpenFileOptions.ResolveMaxInputSize(options));
    }

    /// <summary>
    /// Reads from a stream asynchronously. The stream is not disposed.
    /// </summary>
    public async Task<TModel> ReadStreamAsync(
        Stream stream,
        CanOpenFileOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using (EnterRead(options))
            return await _readStreamAsync(stream, CanOpenFileOptions.ResolveMaxInputSize(options), cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>
    /// Reads from a string and reports every lenient-mode repair as a
    /// <see cref="Diagnostics.ParseDiagnostic"/> alongside the model.
    /// </summary>
    /// <remarks>See <see cref="ReadFileWithDiagnostics"/> for the collection contract.</remarks>
    public Diagnostics.CanOpenReadResult<TModel> ReadStringWithDiagnostics(
        string content,
        CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
        using (var diagnostics = Diagnostics.ParseDiagnosticScope.Enter())
        {
            var model = _readString(content, CanOpenFileOptions.ResolveMaxInputSize(options));
            return new Diagnostics.CanOpenReadResult<TModel>(model, diagnostics.Diagnostics);
        }
    }

    /// <summary>
    /// Reads from a stream and reports every lenient-mode repair as a
    /// <see cref="Diagnostics.ParseDiagnostic"/> alongside the model. The stream is not disposed.
    /// </summary>
    /// <remarks>See <see cref="ReadFileWithDiagnostics"/> for the collection contract.</remarks>
    public Diagnostics.CanOpenReadResult<TModel> ReadStreamWithDiagnostics(
        Stream stream,
        CanOpenFileOptions? options = null)
    {
        using (EnterRead(options))
        using (var diagnostics = Diagnostics.ParseDiagnosticScope.Enter())
        {
            var model = _readStream(stream, CanOpenFileOptions.ResolveMaxInputSize(options));
            return new Diagnostics.CanOpenReadResult<TModel>(model, diagnostics.Diagnostics);
        }
    }

    /// <summary>
    /// Reads from a stream asynchronously and reports every lenient-mode repair as a
    /// <see cref="Diagnostics.ParseDiagnostic"/> alongside the model. The stream is not disposed.
    /// </summary>
    /// <remarks>See <see cref="ReadFileWithDiagnostics"/> for the collection contract.</remarks>
    public async Task<Diagnostics.CanOpenReadResult<TModel>> ReadStreamWithDiagnosticsAsync(
        Stream stream,
        CanOpenFileOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using (EnterRead(options))
        using (var diagnostics = Diagnostics.ParseDiagnosticScope.Enter())
        {
            var model = await _readStreamAsync(stream, CanOpenFileOptions.ResolveMaxInputSize(options), cancellationToken)
                .ConfigureAwait(false);
            return new Diagnostics.CanOpenReadResult<TModel>(model, diagnostics.Diagnostics);
        }
    }

    /// <summary>
    /// Writes to disk.
    /// </summary>
    public virtual void WriteFile(TModel model, string filePath)
        => WriteFile(model, filePath, options: null);

    /// <summary>
    /// Writes to disk.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public virtual void WriteFile(TModel model, string filePath, CanOpenWriteOptions? options)
    {
        _ensureValidForWrite(model, options);
        using (EnterWrite(options))
            _writeFile(model, filePath);
    }

    /// <summary>
    /// Writes to a stream. The stream is not disposed.
    /// </summary>
    public virtual void WriteStream(TModel model, Stream stream)
        => WriteStream(model, stream, options: null);

    /// <summary>
    /// Writes to a stream. The stream is not disposed.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public virtual void WriteStream(TModel model, Stream stream, CanOpenWriteOptions? options)
    {
        _ensureValidForWrite(model, options);
        using (EnterWrite(options))
            _writeStream(model, stream);
    }

    /// <summary>
    /// Writes to disk asynchronously.
    /// </summary>
    public virtual Task WriteFileAsync(
        TModel model,
        string filePath,
        CancellationToken cancellationToken = default)
        => WriteFileAsync(model, filePath, options: null, cancellationToken);

    /// <summary>
    /// Writes to disk asynchronously. When <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/>
    /// is enabled, validation also runs asynchronously and honors <paramref name="cancellationToken"/>.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public virtual async Task WriteFileAsync(
        TModel model,
        string filePath,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
    {
        await EnsureValidForWriteAsync(model, options, cancellationToken).ConfigureAwait(false);
        using (EnterWrite(options))
            await _writeFileAsync(model, filePath, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes to a stream asynchronously. The stream is not disposed.
    /// </summary>
    public virtual Task WriteStreamAsync(
        TModel model,
        Stream stream,
        CancellationToken cancellationToken = default)
        => WriteStreamAsync(model, stream, options: null, cancellationToken);

    /// <summary>
    /// Writes to a stream asynchronously. The stream is not disposed. When
    /// <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled, validation also
    /// runs asynchronously and honors <paramref name="cancellationToken"/>.
    /// </summary>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public virtual async Task WriteStreamAsync(
        TModel model,
        Stream stream,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken = default)
    {
        await EnsureValidForWriteAsync(model, options, cancellationToken).ConfigureAwait(false);
        using (EnterWrite(options))
            await _writeStreamAsync(model, stream, cancellationToken).ConfigureAwait(false);
    }

    private Task EnsureValidForWriteAsync(
        TModel model,
        CanOpenWriteOptions? options,
        CancellationToken cancellationToken)
    {
        // Always call the delegate (as in 1.9.x) - it decides on its own
        // whether to validate (e.g. via CanOpenWriteGuard.ShouldValidateBeforeWrite).
        if (_ensureValidForWriteAsync != null)
            return _ensureValidForWriteAsync(model, options, cancellationToken);

        // Fallback: run the synchronous delegate asynchronously
        cancellationToken.ThrowIfCancellationRequested();
        _ensureValidForWrite(model, options);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Serializes to a string.
    /// </summary>
    public virtual string WriteToString(TModel model)
        => WriteToString(model, options: null);

    /// <summary>
    /// Serializes to a string.
    /// </summary>
    /// <remarks>
    /// <see cref="CanOpenWriteOptions.Encoding"/> applies only to byte output
    /// (<see cref="WriteFile(TModel, string, CanOpenWriteOptions?)"/> and
    /// <see cref="WriteStream(TModel, Stream, CanOpenWriteOptions?)"/>, including the async
    /// overloads). This method returns a .NET string; for XDD and XDC the XML declaration
    /// in that string stays UTF-8.
    /// </remarks>
    /// <exception cref="ModelValidationException">
    /// Thrown when <see cref="CanOpenWriteOptions.ValidateBeforeWrite"/> is enabled and the model has validation issues.
    /// </exception>
    public virtual string WriteToString(TModel model, CanOpenWriteOptions? options)
    {
        _ensureValidForWrite(model, options);
        // Only the line ending applies to a string: the encoding is a byte-output concern.
        using (Parsers.FileEncodingScope.EnterWriteValidation(options))
        using (Parsers.FileEncodingScope.EnterWriteNewLine(CanOpenWriteOptions.ResolveNewLine(options)))
            return _writeToString(model);
    }

    /// <summary>
    /// Shared implementation of the INI formats' <c>UpdateString</c>: reads
    /// <paramref name="originalText"/> with the format's reader, writes the model that was read and
    /// <paramref name="model"/> in canonical form and applies the difference to the original lines.
    /// Not exposed on the base class, because XDD and XDC have no line-level update.
    /// </summary>
    private protected string UpdateIniText(
        string originalText,
        TModel model,
        CanOpenWriteOptions? options,
        string modelParameterName,
        Writers.IniNameAliases aliases,
        Func<string, Exception?, WriteException> createWriteException,
        Func<TModel, IDisposable?>? enterWriteScopeOfOriginal = null)
    {
        ThrowIfNull(originalText, nameof(originalText));
        ThrowIfNull(model, modelParameterName);

        // The reader throws its own exception type for text it rejects.
        var original = ReadString(originalText);

        // What the reader accepted from the text must be writable for the comparison, the update
        // and the final check, even where the writer would refuse it in a new file.
        using var scope = enterWriteScopeOfOriginal?.Invoke(original);
        var canonicalOriginal = WriteToString(original);
        var canonicalUpdated = WriteToString(model, options);
        Func<string, string, bool>? numericKey = null;
        if (model is Models.ICanOpenFileModel target)
        {
            // Removing a synthesized member may leave both canonical texts identical.
            Writers.IniUpdateRules.CheckCompactRemovals(target, createWriteException);
            numericKey = (name, key) => Writers.IniUpdateRules.IsNumber(target, name, key);
        }
        // A raw compact list can override a member even after its parent has been
        // retyped. Use the actual model members rather than their canonical representation.
        var listOwners = original is Models.ICanOpenFileModel source
            ? source.ObjectDictionary.Objects.Values.Where(obj => obj.SubObjects.Count > 0
                && (obj.CompactSubObj.GetValueOrDefault() > 0 || ReferenceEquals(aliases, Writers.IniNameAliases.Dcf)))
                .Select(obj => obj.Index).ToArray()
            : Array.Empty<ushort>();
        Func<ushort, byte, string, Writers.CompactListChange?>? compactListChange = null;
        if (original is Models.ICanOpenFileModel before && model is Models.ICanOpenFileModel after)
            compactListChange = (index, subIndex, suffix) => Writers.IniUpdateRules.GetCompactListChange(before, after, index, subIndex, suffix);
        return Writers.IniTextUpdater.UpdateAndVerify(
            originalText,
            canonicalOriginal,
            canonicalUpdated,
            CanOpenWriteOptions.ResolveNewLine(options),
            aliases,
            updated => WriteToString(ReadString(updated)),
            createWriteException,
            numericKey,
            listOwners,
            compactListChange);
    }

    private protected static string UpdateXmlText<T>(
        FormatCanOpenOperations<T> format,
        string originalText,
        T model,
        CanOpenWriteOptions? options,
        string modelParameterName,
        XmlReadWithDocument<T> read,
        Func<string, Exception?, WriteException> createWriteException,
        bool compatibleFd = false)
        where T : class, Models.ICanOpenFileModel
    {
        ThrowIfNull(originalText, nameof(originalText));
        ThrowIfNull(model, modelParameterName);
        T original;
        System.Xml.Linq.XDocument document;
        using (EnterRead(null))
            original = read(originalText, CanOpenFileOptions.ResolveMaxInputSize(null), out document);
        if (original.DeviceInfo.Protocol != model.DeviceInfo.Protocol)
            throw createWriteException("XML updates cannot switch CANopen protocol variants.", null);
        var identity = Writers.XmlUpdateRules.Identity(original.DeviceInfo, model.DeviceInfo, createWriteException);
        var target = identity is null ? model : (T)model.WithDeviceInfo(identity);
        format._ensureValidForWrite(target, options);

        // A writer projection can hide an edit even when the canonical texts are equal.
        // Reuse the already parsed source in that case and the verification read otherwise.
        string Project(T value)
        {
            // The before image must retain a broken network name. Normalizing
            // both projections would hide the repair from the text updater.
            var preserveSourceName = ReferenceEquals(value, original) && value.FileInfo.RetainInvalidFdNetworkName;
            if (!compatibleFd && !preserveSourceName)
                return format.WriteToString(value);
            if (value.DeviceInfo.Fd == null)
                throw createWriteException("Compatible edits require CANopen FD XML.", null);
            try
            {
                var node = (value as Models.DeviceConfigurationFile)?.DeviceCommissioning;
                return Writers.XddWriter.WriteContext("Document", () =>
                    Writers.XddWriter.SerializeDocument(Writers.CanOpenFdWriter.Build(value, node, compatibleFd ? original : null, preserveSourceName)));
            }
            catch (Exceptions.XddWriteException ex)
            {
                throw createWriteException(ex.Message, ex);
            }
        }

        var actual = original;
        var result = Writers.XmlTextUpdater.UpdateAndVerify(
            originalText, Project(original), Project(target), options?.NewLine ?? Environment.NewLine,
            updated => Project(actual = format.ReadString(updated)), createWriteException, document, compatibleFd, target.DeviceInfo.Fd?.Source);
        Writers.XmlUpdateRules.Verify(original, model, actual, createWriteException);
        // Verify the actual text, even for no-op updates. A writer projection may
        // supply defaults for fields missing from the original XML.
        if ((options?.ValidateBeforeWrite == true && model.DeviceInfo.Fd != null)
            || options is CanOpenFdWriteOptions { Schema: not null })
        {
            try
            {
                Validation.CanOpenFdStructure.CheckOutput(
                    Parsers.SecureXmlParser.ParseDocument(result, "XDD/XDC", "Invalid updated XML."), options);
            }
            catch (EdsParseException ex)
            {
                throw createWriteException(ex.Message, ex);
            }
        }
        // The verified FD read always owns its imported XML template.
        if (model.DeviceInfo.Fd?.Source is { } template)
            CanOpenFdMetadata.RememberTranslations(template, actual.DeviceInfo.Fd!.Source!);
        return result;
    }

    private protected delegate T XmlReadWithDocument<T>(
        string content, long maxInputSize, out System.Xml.Linq.XDocument document);

    private protected static void ThrowIfNull(object? value, string parameterName)
    {
        if (value == null)
            throw new ArgumentNullException(parameterName);
    }

    private static ReadScopes EnterRead(CanOpenFileOptions? options) => new(options);

    private static WriteScope EnterWrite(CanOpenWriteOptions? options) => new(options);

    private sealed class ReadScopes : IDisposable
    {
        private readonly IDisposable _encoding;
        private readonly IDisposable _schema;
        private readonly IDisposable _strict;
        private readonly IDisposable _domainDataType;

        internal ReadScopes(CanOpenFileOptions? options)
        {
            _encoding = Parsers.FileEncodingScope.EnterRead(CanOpenFileOptions.ResolveEncoding(options));
            _schema = Parsers.FileEncodingScope.EnterReadSchema(options);
            _strict = Parsers.StrictParsingScope.Enter(CanOpenFileOptions.ResolveStrictParsing(options));
            _domainDataType = Parsers.DomainDataTypeDefaultScope.Enter(
                CanOpenFileOptions.ResolveApplyDomainDataTypeDefault(options));
        }

        public void Dispose()
        {
            _domainDataType.Dispose();
            _strict.Dispose();
            _schema.Dispose();
            _encoding.Dispose();
        }
    }

    private sealed class WriteScope : IDisposable
    {
        private readonly IDisposable _encoding;
        private readonly IDisposable _validation;
        private readonly IDisposable _newLine;

        internal WriteScope(CanOpenWriteOptions? options)
        {
            _encoding = Parsers.FileEncodingScope.EnterWrite(CanOpenWriteOptions.ResolveEncoding(options));
            _validation = Parsers.FileEncodingScope.EnterWriteValidation(options);
            _newLine = Parsers.FileEncodingScope.EnterWriteNewLine(CanOpenWriteOptions.ResolveNewLine(options));
        }

        public void Dispose()
        {
            _newLine.Dispose();
            _validation.Dispose();
            _encoding.Dispose();
        }
    }
}
#pragma warning restore CA1822
