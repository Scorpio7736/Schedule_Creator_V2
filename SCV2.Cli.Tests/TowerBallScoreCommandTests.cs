using System.Text.Json;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Email;

namespace SCV2.Cli.Tests;

public sealed class TowerBallScoreCommandTests
{
    private const string Template = CustomEmailDraftService.TowerBallTemplate;

    [Fact]
    public void DraftRendersScoresInCommandOrderWithEscapedText()
    {
        Assert.Equal(Template, CustomEmailDraftService.GetTemplateName("tower-ball-score-update"));
        var (draft, output) = CustomEmailCommand.Parse(Template,
            ["--to-id", "12", "--score", "57=14 < 20", "--score", "42=9", "--out", "scores.eml"], export: true);
        var prefill = JsonSerializer.Deserialize<CustomEmailDraft>(JsonSerializer.Serialize(draft))!;
        Assert.Equal("scores.eml", output);
        Assert.Equal(12, Assert.Single(prefill.To).StaffId);

        var email = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == Template);
        CustomEmailDraftService.Apply(email, prefill, [Player(42, "Alex"), Player(57, "Blair")]);

        string html = EmailContentService.BuildHtmlBody(email);
        Assert.Contains("Blair Player</td>", html);
        Assert.Contains("Alex Player</td>", html);
        Assert.True(html.IndexOf("Blair Player</td>", StringComparison.Ordinal)
            < html.IndexOf("Alex Player</td>", StringComparison.Ordinal));
        Assert.Contains("14 &lt; 20", html);
        Assert.Contains(">9</td>", html);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("0=9")]
    [InlineData("42= ")]
    public void InvalidScoreIsRejected(string score)
    {
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(Template, ["--score", score]));
    }

    [Fact]
    public void DuplicatePlayerIsRejected()
    {
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(Template, ["--score", "42=9", "--score", "42=10"]));
    }

    [Fact]
    public void EmptyScoresAreAllowedInEditorButRequiredForPreview()
    {
        Assert.Null(CustomEmailCommand.Parse(Template, []).Draft.TowerBallScores);
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(Template, [], launch: "--preview-only"));
    }

    [Fact]
    public void MissingPlayerIsReportedBeforeRendering()
    {
        var (draft, _) = CustomEmailCommand.Parse(Template, ["--score", "42=9"]);
        var email = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == Template);

        var error = Assert.Throws<KeyNotFoundException>(() => CustomEmailDraftService.Apply(email, draft, []));
        Assert.Contains("42", error.Message);
    }

    private static Staff Player(int id, string firstName) =>
        new(id, firstName, "", "Player", Positions.Unknown, "", false, null, null);
}
