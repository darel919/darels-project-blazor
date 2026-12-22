namespace dpOnDotnet.Processing.Packaging;

internal static class OutputCheck
{
    private const double MinimumDurationTolerance = 0.5;
    private const double FrameTolerance = 3;

    public static void That(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }

    public static void Duration(double actual, double expected, double frameSeconds)
    {
        var tolerance = Math.Max(MinimumDurationTolerance, FrameTolerance * frameSeconds);
        That(Math.Abs(actual - expected) <= tolerance, "An output duration differs from the source duration.");
    }

    public static ProbedStream SingleStream(IReadOnlyList<ProbedStream> streams, string kind)
    {
        That(streams.Count == 1, $"The {kind} stream count differs from the plan.");
        return streams[0];
    }
}
