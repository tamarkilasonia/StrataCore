using StrataCore.Domain.Common;

namespace StrataCore.Tests.Domain;

public sealed class TextAndIdsTests
{
    [Theory]
    [InlineData("  Quarterly   report  ", "Quarterly report")]
    [InlineData("A\tB", "A B")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Normalize_Input_CollapsesWhiteSpace(string? input, string? expected)
    {
        Assert.Equal(expected, Text.Normalize(input));
    }

    [Fact]
    public void Required_Empty_FailsWithRequiredCode()
    {
        var result = Text.Required(" ", "title", "Document.Title", 3, 10);

        Assert.Equal("Document.TitleRequired", result.FirstError.Code);
    }

    [Fact]
    public void Required_TooLong_FailsWithLengthCode()
    {
        var result = Text.Required(new string('a', 11), "title", "Document.Title", 3, 10);

        Assert.Equal("Document.TitleLength", result.FirstError.Code);
    }

    [Fact]
    public void Optional_KeepsLineBreaks_AndRejectsOtherControlCharacters()
    {
        Assert.Equal("a\nb", Text.Optional(" a\nb ", "description", "D", 100).Value);
        Assert.Equal("DInvalid", Text.Optional("a\u0007b", "description", "D", 100).FirstError.Code);
    }

    [Fact]
    public void New_GeneratesValidUniqueIds()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => Ids.New()).ToList();

        Assert.All(ids, id => Assert.True(Ids.IsValid(id)));
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("ABCDEFGHJKMNPQRSTVWXYZ0123")]
    [InlineData("../../../../etc/passwd00000")]
    public void IsValid_MalformedId_ReturnsFalse(string? id)
    {
        Assert.False(Ids.IsValid(id));
    }
}
