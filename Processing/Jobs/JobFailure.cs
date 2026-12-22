namespace dpOnDotnet.Processing.Jobs;

public sealed class JobFailure(string userMessage) : Exception(userMessage);
