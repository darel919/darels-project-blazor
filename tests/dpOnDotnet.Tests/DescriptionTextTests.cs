using dpOnDotnet.Components.Formatting;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class DescriptionTextTests
{
    [Fact]
    public void Markdown_and_basic_tags_render()
    {
        var html = DescriptionText.Html("**bold** <u>line</u>\n\n- [site](https://example.com)\n\n<i>open").Value;

        Assert.Contains("<strong>bold</strong> <u>line</u>", html);
        Assert.Contains("<li><a href=\"https://example.com\" rel=\"nofollow ugc noopener\">site</a></li>", html);
        Assert.EndsWith("</i>", html);
        Assert.Equal("bold line", DescriptionText.Plain("**bold** <u>line</u>"));
    }

    [Fact]
    public void Scripts_attributes_and_unsafe_links_are_neutralised()
    {
        var html = DescriptionText.Html("<script>x</script><b onclick=\"x\">y</b> [a](javascript:alert(1)) <javascript:x> ![i](data:text/html,x)").Value;

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<b ", html);
        Assert.DoesNotContain("href=\"javascript", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("data:text", html);
    }
}
