using System.Globalization;
using System.Text;
using System.Xml;
using dpOnDotnet.Media;
using dpOnDotnet.Projects;

using dpOnDotnet.Components.Formatting;

namespace dpOnDotnet.Seo;

internal static class SitemapDocument
{
    private const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private const string VideoNamespace = "http://www.google.com/schemas/sitemap-video/1.1";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ssK";
    private const int MaxVideoTitleLength = 100;
    private const int MaxVideoDescriptionLength = 2048;

    public static byte[] Build(PublicOrigin origin, IReadOnlyList<Category> categories, IReadOnlyList<Project> projects, IMediaStorage storage)
    {
        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false };
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("urlset", SitemapNamespace);
            writer.WriteAttributeString("xmlns", "video", XmlnsNamespace, VideoNamespace);
            WriteUrl(writer, origin.Absolute("/"), null);
            WriteUrl(writer, origin.Absolute("/categories"), null);
            WriteUrl(writer, origin.Absolute("/about"), null);
            foreach (var category in categories)
            {
                WriteUrl(writer, origin.Absolute($"/category?id={Uri.EscapeDataString(category.Id)}"), category.UpdatedAt);
            }

            foreach (var project in projects)
            {
                WriteProject(writer, origin, project, storage);
            }

            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        return buffer.ToArray();
    }

    private static void WriteUrl(XmlWriter writer, string location, DateTimeOffset? lastModified)
    {
        writer.WriteStartElement("url");
        writer.WriteElementString("loc", location);
        if (lastModified is { } date)
        {
            writer.WriteElementString("lastmod", FormatDate(date));
        }

        writer.WriteEndElement();
    }

    private static void WriteProject(XmlWriter writer, PublicOrigin origin, Project project, IMediaStorage storage)
    {
        var watchUrl = origin.Absolute($"/watch?v={Uri.EscapeDataString(project.Id)}");
        writer.WriteStartElement("url");
        writer.WriteElementString("loc", watchUrl);
        writer.WriteElementString("lastmod", FormatDate(project.UpdatedAt));
        if (HasVideoFacts(project) && storage.ResolveThumbnail(project.Id) is not null)
        {
            WriteVideo(writer, origin, project, watchUrl);
        }

        writer.WriteEndElement();
    }

    private static void WriteVideo(XmlWriter writer, PublicOrigin origin, Project project, string watchUrl)
    {
        writer.WriteStartElement("video", "video", VideoNamespace);
        writer.WriteElementString("video", "thumbnail_loc", VideoNamespace, origin.Absolute($"/thumb?id={Uri.EscapeDataString(project.Id)}"));
        writer.WriteElementString("video", "title", VideoNamespace, Truncate(project.Title.Trim(), MaxVideoTitleLength));
        writer.WriteElementString("video", "description", VideoNamespace, Truncate(DescriptionText.Plain(project.Description).Trim(), MaxVideoDescriptionLength));
        writer.WriteElementString("video", "player_loc", VideoNamespace, watchUrl);
        writer.WriteElementString("video", "publication_date", VideoNamespace, FormatDate(project.CreatedAt));
        writer.WriteElementString("video", "view_count", VideoNamespace, Math.Max(0, project.TotalViews).ToString(CultureInfo.InvariantCulture));
        writer.WriteEndElement();
    }

    private static bool HasVideoFacts(Project project) =>
        !string.IsNullOrWhiteSpace(project.Title) && !string.IsNullOrWhiteSpace(project.Description);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string FormatDate(DateTimeOffset value) =>
        value.ToString(DateFormat, CultureInfo.InvariantCulture);
}
