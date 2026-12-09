using System;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class NSStringTests
{
    const string START_TOKEN = "<string>";
    const string END_TOKEN   = "</string>";

    [InlineData("abc", "abc")]
    [InlineData("a>b", "a&gt;b")]
    [InlineData("a<b", "a&lt;b")]
    [InlineData("a&b", "a&amp;b")]
    [Theory]
    public void Content_IsEscaped(string value, string content)
    {
        var    element = new NSString(value);
        string xml     = element.ToXmlPropertyList();

        // Strip the leading and trailing data, so we just get the string element itself
        int    start         = xml.IndexOf(START_TOKEN) + START_TOKEN.Length;
        int    end           = xml.IndexOf(END_TOKEN);
        string actualContent = xml.Substring(start, end - start);

        Assert.Equal(content, actualContent);
    }

    [Fact]
    public void CompareTo_ObjectOfOtherType_OrdersByTypeName()
    {
        object number = new NSNumber(1);

        Assert.True(new NSString("a").CompareTo(number)                  > 0);
        Assert.True(((IComparable)new NSNumber(1)).CompareTo(new NSString("a")) < 0);
    }

    [Theory]
    [InlineData("42",                                      42)]
    [InlineData("-42",                                     -42)]
    [InlineData("42.87654",                                42)]
    [InlineData("  42",                                    42)]
    [InlineData("  42 is the meaning of life. 12345678.", 42)]
    [InlineData("1234five",                                1234)]
    [InlineData("2147483647",                              int.MaxValue)]
    [InlineData("2147483648",                              int.MaxValue)]
    [InlineData("-2147483648",                             int.MinValue)]
    [InlineData("-2147483649",                             int.MinValue)]
    [InlineData("five",                                    0)]
    public void ToInt_ParsesLikeCocoa(string text, int expected) => Assert.Equal(expected, new NSString(text).ToInt());

    [Theory]
    [InlineData("42",                                         42)]
    [InlineData("-42",                                        -42)]
    [InlineData("42.87654",                                   42.87654)]
    [InlineData("  42.1234",                                  42.1234)]
    [InlineData("  42.5 is the meaning of life. 12345678.",   42.5)]
    [InlineData("1234five",                                   1234)]
    [InlineData("340282350000000000000000000000000000000",    float.MaxValue)]
    [InlineData("340282350000000000000000000000000000000.1",  float.MaxValue)]
    [InlineData("-340282350000000000000000000000000000000",   -float.MaxValue)]
    [InlineData("-340282350000000000000000000000000000000.1", -float.MaxValue)]
    public void ToFloat_ParsesLikeCocoa(string text, float expected) =>
        Assert.Equal(expected, new NSString(text).ToFloat(), 5);

    [Theory]
    [InlineData("42",                                       42)]
    [InlineData("-42",                                      -42)]
    [InlineData("42.87654",                                 42.87654)]
    [InlineData("  42.1234",                                42.1234)]
    [InlineData("  42.5 is the meaning of life. 12345678.", 42.5)]
    [InlineData("123.4five678",                             123.4)]
    [InlineData("1e3",                                      1000)]
    [InlineData(".5",                                       0.5)]
    [InlineData("",                                         0)]
    public void ToDouble_ParsesLikeCocoa(string text, double expected) =>
        Assert.Equal(expected, new NSString(text).ToDouble());

    [Theory]
    [InlineData("YES")]
    [InlineData("yes")]
    [InlineData("TRUE")]
    [InlineData("true")]
    [InlineData("1")]
    [InlineData(" YES")]
    [InlineData(" 1")]
    [InlineData("0YES")]
    [InlineData("0true")]
    [InlineData("01")]
    [InlineData("+YES")]
    [InlineData("-yes")]
    [InlineData("+1")]
    [InlineData("002")]
    [InlineData("+03")]
    [InlineData("  04")]
    [InlineData("5")]
    [InlineData("   +00000000006")]
    [InlineData("7NO")]
    [InlineData("-80000")]
    [InlineData("9FALSE")]
    public void ToBool_IsTrueLikeCocoa(string text) => Assert.True(new NSString(text).ToBool());

    [Theory]
    [InlineData("NO")]
    [InlineData("no")]
    [InlineData("FALSE")]
    [InlineData("false")]
    [InlineData("0")]
    [InlineData(" NO")]
    [InlineData(" 0")]
    [InlineData("0NO")]
    [InlineData("0false")]
    [InlineData("00")]
    [InlineData("-NO")]
    [InlineData("+no")]
    [InlineData("-0")]
    [InlineData("")]
    public void ToBool_IsFalseLikeCocoa(string text) => Assert.False(new NSString(text).ToBool());

    [Fact]
    public void ToXml_RemovesIllegalCharacters()
    {
        const string text = "\u0002Hello\0World\u0003\r\n\tHow are you?\uFFFF\uFFFEI am a \ud83d\udc3b.\ud800";
        var          nsString = new NSString(text);

        var array = (NSArray)XmlPropertyListParser.ParseString(new NSArray(nsString).ToXmlPropertyList());

        Assert.Equal("HelloWorld\n\tHow are you?I am a \ud83d\udc3b.", array[0].ToString());

        // Writing does not change the string
        Assert.Equal(text, nsString.Content);
    }

    [Fact]
    public void ToXml_RemovesIllegalCharactersFromKeys()
    {
        var dict = new NSDictionary
        {
            { "a\u0001b<c", new NSString("d") }
        };

        var parsed = (NSDictionary)XmlPropertyListParser.ParseString(dict.ToXmlPropertyList());

        Assert.Equal("d", parsed["ab<c"].ToString());
    }
}
