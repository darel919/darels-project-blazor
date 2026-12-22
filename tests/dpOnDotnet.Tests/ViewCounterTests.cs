using System.Net;
using dpOnDotnet.Projects;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class ViewCounterTests
{
    [Fact]
    public async Task Repeat_views_from_one_viewer_count_once_while_other_viewers_count_separately()
    {
        var projects = new CountingProjects();
        var counter = new ViewCounter(projects, TimeProvider.System);
        var project = new Project { Id = "p1", Title = "Clip", UploadStatus = "done" };
        var first = IPAddress.Parse("203.0.113.1");
        var second = IPAddress.Parse("203.0.113.2");

        await counter.RecordAsync(project, first, "Mozilla/5.0", CancellationToken.None);
        await counter.RecordAsync(project, first, "Mozilla/5.0", CancellationToken.None);
        await counter.RecordAsync(project, second, "Mozilla/5.0", CancellationToken.None);

        Assert.Equal(2, projects.Increments);
    }

    private sealed class CountingProjects : IProjectStore
    {
        public int Increments { get; private set; }

        public Task IncrementViewsAsync(string id, CancellationToken ct)
        {
            Increments++;
            return Task.CompletedTask;
        }

        public Task<Page<Project>> ListAsync(ProjectQuery query, CancellationToken ct) => throw new NotSupportedException();

        public Task<Project?> FindAsync(string id, CancellationToken ct) => throw new NotSupportedException();

        public Task<Project?> FindByYouTubeIdAsync(string youTubeId, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> IsPubliclyVisibleAsync(string projectId, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<Project>> ListPublicForSitemapAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<Project> CreateAsync(Project project, CancellationToken ct) => throw new NotSupportedException();

        public Task<Project> UpdateAsync(Project project, CancellationToken ct) => throw new NotSupportedException();

        public Task SetAssetAsync(string id, int assetVersion, double? durationSeconds, int? width, int? height, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task SetUploadStatusAsync(string id, string status, CancellationToken ct) => throw new NotSupportedException();

        public Task ArchiveAsync(string id, int expectedVersion, CancellationToken ct) => throw new NotSupportedException();
    }
}
