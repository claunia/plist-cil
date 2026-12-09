using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class PropertyListParserTests
{
    static void ParseEmptyStreamTestDelegate()
    {
        using var stream = new MemoryStream();

        PropertyListParser.Parse(stream);
    }

    [Fact]
    public static void ParseEmptyStreamTest() =>
        Assert.Throws<PropertyListFormatException>(ParseEmptyStreamTestDelegate);

    [Theory]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF })]
    [InlineData(new byte[] { 0xFE, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xFE })]
    [InlineData(new byte[] { 0x00, 0x00, 0xFE, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00 })]
    public void Parse_RejectsFileThatOnlyContainsByteOrderMarkAndWhitespace(byte[] bytes) =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(bytes));
}
