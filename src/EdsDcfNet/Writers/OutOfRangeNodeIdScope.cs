namespace EdsDcfNet.Writers;

/// <summary>
/// Lets the DCF writer emit one out-of-range <c>NodeID</c> value: the one a text already carries.
/// </summary>
/// <remarks>
/// The lenient reader accepts a DCF whose <c>NodeID</c> is outside the CANopen range and reports a
/// diagnostic; the writer refuses such a model. <c>UpdateString</c> writes the model read from
/// the text to find out what changed, so it must be able to write the value the text has.
/// Any other out-of-range value is still refused, so an update cannot introduce one.
/// </remarks>
internal static class OutOfRangeNodeIdScope
{
    private static readonly AsyncLocal<int?> Tolerated = new();

    /// <summary>Whether <paramref name="nodeId"/> is the out-of-range value the current scope allows.</summary>
    internal static bool Allows(byte nodeId) => Tolerated.Value == nodeId;

    /// <summary>Allows <paramref name="nodeId"/> until the result is disposed.</summary>
    internal static IDisposable Enter(byte nodeId)
    {
        var previous = Tolerated.Value;
        Tolerated.Value = nodeId;
        return new Restorer(previous);
    }

    private sealed class Restorer : IDisposable
    {
        private readonly int? _previous;
        private bool _disposed;

        public Restorer(int? previous) => _previous = previous;

        public void Dispose()
        {
            if (_disposed)
                return;

            Tolerated.Value = _previous;
            _disposed = true;
        }
    }
}
