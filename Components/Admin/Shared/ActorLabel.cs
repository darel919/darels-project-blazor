namespace dpOnDotnet.Components.Admin.Shared;

public static class ActorLabel
{
    public static string For(string actor, string viewer)
    {
        if (actor == viewer)
        {
            return "You";
        }

        return actor.StartsWith("system:", StringComparison.Ordinal) ? "System" : "Another user";
    }
}
