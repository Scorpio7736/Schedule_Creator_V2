using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2.Tests.Services.Email;

public class EmailPreviewImagesTests
{
    [Theory]
    [InlineData("""<img alt="Price > 0" src="https://example.test/image.png?a=1&amp;b=2">""")]
    [InlineData("""<IMG SRC='http://example.test/image.png' alt='Logo'>""")]
    [InlineData("""<img src=//example.test/image.png>""")]
    [InlineData("""<img src="&#104;ttps://example.test/image.png">""")]
    public void PreviewReplacesLinkedImagesWithPlaceholder(string image)
    {
        string rendered = $"<p>Content</p>{image}<a href='https://example.test'>Website</a>";
        string preview = EmailPreviewImages.HideLinkedImages(rendered);

        Assert.Contains("Linked image hidden in preview", preview);
        Assert.DoesNotContain("image.png", preview);
        Assert.Contains("<p>Content</p>", preview);
        Assert.Contains("href='https://example.test'", preview);
    }

    [Fact]
    public void PreviewKeepsEmbeddedImageAndRemovesAlternateSources()
    {
        const string image = """<img src="data:image/png;base64,AA==" alt="Logo">""";
        const string withAlternateSource = """<img src="data:image/png;base64,AA==" alt="Logo" srcset="https://example.test/image.png">""";

        Assert.Equal(image, EmailPreviewImages.HideLinkedImages(image));
        Assert.Equal(image, EmailPreviewImages.HideLinkedImages(withAlternateSource));
    }

    [Fact]
    public void DraftAcceptsHttpsAndRejectsHttp()
    {
        const string https = "https://example.test/logo.png";
        const string http = "http://example.test/logo.png";

        Assert.Equal(https, EmailContentService.ResolveImageSource(https));
        Assert.Equal(https, CustomEmailDraftService.NormalizeImageArgument(https));
        Assert.Throws<InvalidOperationException>(() => EmailContentService.ResolveImageSource(http));
        Assert.Throws<ArgumentException>(() => CustomEmailDraftService.NormalizeImageArgument(http));
    }
}
