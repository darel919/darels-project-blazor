namespace dpOnDotnet.Projects;

public static class StaleWrite
{
    public static Exception For(string entity, string id, bool exists) =>
        exists
            ? new ConflictException($"{entity} {id} was changed by someone else. Reload and try again.")
            : new KeyNotFoundException($"{entity} {id} was not found.");
}
