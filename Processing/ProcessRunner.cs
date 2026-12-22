using System.Diagnostics;
using System.Text;

namespace dpOnDotnet.Processing;

public sealed class ProcessingOptions
{
    public string FfmpegPath { get; set; } = "ffmpeg";
    public string FfprobePath { get; set; } = "ffprobe";
}

public sealed record ProcessResult(int ExitCode, string Output, string ErrorTail);

public static class ProcessRunner
{
    private const int MaxOutputChars = 8 * 1024 * 1024;
    private const int MaxErrorLines = 40;
    private static readonly string[] InheritedVariables = ["PATH", "HOME", "TMPDIR", "LANG", "LC_ALL", "SystemRoot", "TEMP"];

    public static async Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, Action<string>? onOutputLine,
        TimeSpan timeout, CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        RestrictEnvironment(startInfo);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        process.StandardInput.Close();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        var output = new StringBuilder();
        var errors = new Queue<string>();
        var outputTask = ReadLinesAsync(process.StandardOutput, line => Collect(output, line, onOutputLine));
        var errorTask = ReadLinesAsync(process.StandardError, line => Keep(errors, line));
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            throw new TimeoutException($"{Path.GetFileName(fileName)} exceeded its time limit.");
        }

        await Task.WhenAll(outputTask, errorTask);
        return new ProcessResult(process.ExitCode, output.ToString(), string.Join('\n', errors));
    }

    private static void RestrictEnvironment(ProcessStartInfo startInfo)
    {
        startInfo.Environment.Clear();
        foreach (var name in InheritedVariables)
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                startInfo.Environment[name] = value;
            }
        }
    }

    private static async Task ReadLinesAsync(StreamReader reader, Action<string> handle)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            handle(line);
        }
    }

    private static void Collect(StringBuilder output, string line, Action<string>? onOutputLine)
    {
        if (onOutputLine is not null)
        {
            onOutputLine(line);
        }
        else if (output.Length < MaxOutputChars)
        {
            output.AppendLine(line);
        }
    }

    private static void Keep(Queue<string> errors, string line)
    {
        errors.Enqueue(line);
        if (errors.Count > MaxErrorLines)
        {
            errors.Dequeue();
        }
    }
}
