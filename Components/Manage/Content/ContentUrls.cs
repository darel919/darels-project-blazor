namespace dpOnDotnet.Components.Manage.Content;

public static class ContentUrls
{
    public static string Edit(string projectId, string? notice = null)
    {
        var url = $"/manage/content/edit?id={Uri.EscapeDataString(projectId)}";
        return notice is null ? url : $"{url}&notice={Uri.EscapeDataString(notice)}";
    }

    public static string Watch(string projectId) => $"/watch?v={Uri.EscapeDataString(projectId)}";

    public static string Upload(string jobId) => $"/manage/content/upload?job={Uri.EscapeDataString(jobId)}";
}
