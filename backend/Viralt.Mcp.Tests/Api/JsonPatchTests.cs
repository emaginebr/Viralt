using System.Text.Json.Nodes;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tests.Api;

/// <summary>T017 — patch helpers and the date rule (ISO 8601 with offset → UTC wall-clock without offset).</summary>
public class JsonPatchTests
{
    [Theory]
    [InlineData("2026-12-31T23:59:00Z", "2026-12-31T23:59:00")]
    [InlineData("2026-12-31T20:00:00-03:00", "2026-12-31T23:00:00")]
    [InlineData("2027-01-01T02:30:00+05:30", "2026-12-31T21:00:00")]
    [InlineData("2026-12-31T10:00:00", "2026-12-31T10:00:00")]
    public void ToApiDate_ShouldConvertToUtcWithoutOffset(string input, string expected)
    {
        JsonPatch.ToApiDate(input).Should().Be(expected);
    }

    [Fact]
    public void ToApiDate_ShouldRefuseInvalidDates()
    {
        var act = () => JsonPatch.ToApiDate("31/12/2026 às 10h");

        act.Should().Throw<ViraltApiException>().Which.Code.Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
    }

    [Fact]
    public void NormalizeDates_ShouldClearTheDate_WhenTheValueIsAnEmptyString()
    {
        var node = new JsonObject { ["endTime"] = "", ["startTime"] = "2026-12-01T00:00:00-03:00", ["other"] = "" };

        node.NormalizeDates("startTime", "endTime");

        node["endTime"].Should().BeNull();
        node.ContainsKey("endTime").Should().BeTrue();
        node["startTime"]!.GetValue<string>().Should().Be("2026-12-01T03:00:00");
        node["other"]!.GetValue<string>().Should().Be("");
    }

    [Fact]
    public void ToObject_ShouldOnlyKeepInformedFields_AndApplyShouldReplaceThem()
    {
        var current = new JsonObject { ["title"] = "Old", ["password"] = "segredo", ["winnerCount"] = 1 };
        var changes = JsonPatch.ToObject(new { Title = "New", WinnerCount = (int?)null });

        var result = JsonPatch.Apply(current, changes);

        changes.Select(c => c.Key).Should().Equal("title");
        result["title"]!.GetValue<string>().Should().Be("New");
        result["password"]!.GetValue<string>().Should().Be("segredo");
        result["winnerCount"]!.GetValue<int>().Should().Be(1);
        current["title"]!.GetValue<string>().Should().Be("Old");
    }
}
