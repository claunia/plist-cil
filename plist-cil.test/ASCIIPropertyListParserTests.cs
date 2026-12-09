// plist-cil - An open source library to parse and generate property lists for .NET
// Copyright (C) 2015-2026 Natalia Portillo
//
// This code is based on:
// plist - An open source library to parse and generate property lists
// Copyright (C) 2014 Daniel Dreibrodt
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System;
using System.IO;
using System.Text;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class ASCIIPropertyListParserTests
{
    [Fact]
    public void Parse_RejectsExcessivelyNestedStructures()
    {
        byte[] plist = Encoding.ASCII.GetBytes(BuildDeeplyNestedArrayPlist(100_000, "leaf"));

        FormatException ex = Assert.Throws<FormatException>(() => ASCIIPropertyListParser.Parse(plist));

        Assert.Contains("nesting depth", ex.Message);

        byte[] dictPlist = Encoding.ASCII.GetBytes(BuildNestedDicts(100_000));

        Assert.Throws<FormatException>(() => ASCIIPropertyListParser.Parse(dictPlist));
    }

    [Fact]
    public void Parse_AllowsDeeplyNestedStructuresWithinLimit()
    {
        NSObject current = ASCIIPropertyListParser.Parse(Encoding.ASCII.GetBytes(BuildDeeplyNestedArrayPlist(400, "leaf")));
        int      depth   = 0;

        while(current is NSArray array)
        {
            current = array[0];
            depth++;
        }

        Assert.Equal(400,                  depth);
        Assert.Equal(new NSString("leaf"), current);
    }

    [Fact]
    public void Parse_EnforcesNestingDepthLimitBoundary()
    {
        Assert.IsType<NSArray>(ASCIIPropertyListParser.Parse(Encoding.ASCII.GetBytes(BuildDeeplyNestedArrayPlist(512,
                                                                 ""))));

        Assert.Throws<FormatException>(() =>
                                           ASCIIPropertyListParser.Parse(Encoding.ASCII.GetBytes(BuildDeeplyNestedArrayPlist(513,
                                               ""))));
    }

    [Theory]
    [InlineData("<-1>")]
    [InlineData("<+f>")]
    [InlineData("<0g>")]
    [InlineData("<zz>")]
    public void Parse_RejectsNonHexadecimalData(string data) =>
        Assert.Throws<FormatException>(() => ASCIIPropertyListParser.ParseString("(" + data + ")"));

    [Fact]
    public void Parse_ReadsHexadecimalData()
    {
        var array = (NSArray)ASCIIPropertyListParser.ParseString("(<00 1f A0 fF>)");

        Assert.Equal(new byte[] { 0x00, 0x1F, 0xA0, 0xFF }, ((NSData)array[0]).Bytes);
    }

    [Theory]
    [InlineData("<*Ixyz>")]
    [InlineData("<*R1.2.3>")]
    public void Parse_RejectsInvalidGnuStepNumbers(string number) =>
        Assert.Throws<FormatException>(() => ASCIIPropertyListParser.ParseString("(" + number + ")"));

    [Fact]
    public void Parse_RejectsAsciiNullCharactersInString() =>
        Assert.Throws<FormatException>(() =>
                                           PropertyListParser.Parse(new FileInfo("test-files/test2-ascii-null-char-in-string.plist")));

    [Fact]
    public void ToASCIIPropertyList_EscapesSpecialAndNonAsciiCharacters()
    {
        var array = new NSArray(new NSString("a\\b\"c\bd\ne\rf\tg\u00e9h\u5e78"));

        Assert.Equal("(\"a\\\\b\\\"c\\bd\\ne\\rf\\tg\\U00e9h\\U5e78\")\n", array.ToASCIIPropertyList());
    }

    [Fact]
    public void Parse_CanHandleComments()
    {
        const string stringFileContent = "/* Menu item to make the current document plain text */\n"   +
                                         "\"Make Plain Text\" = \"In reinen Text umwandeln\";\n"         +
                                         "/* Menu item to make the current document rich text */\n"    +
                                         "\"Make Rich Text\" = \"In formatierten Text umwandeln\";\n";

        var dict = (NSDictionary)ASCIIPropertyListParser.Parse(Encoding.UTF8.GetBytes("{" + stringFileContent + "}"));

        Assert.True(dict.ContainsKey("Make Plain Text"));
        Assert.Equal("In reinen Text umwandeln", dict["Make Plain Text"].ToString());
    }

    [Fact]
    public void Parse_CanHandleEscapedCharacters()
    {
        const string asciiPropertyList = "{\n"                             +
                                         "a = \"abc \\n def\";\n"          +
                                         "b = \"\\r\";\n"                  +
                                         "c = \"xyz\\b\";\n"               +
                                         "d = \"\\tasdf\";\n"              +
                                         "e = \"\\\\ \\\"\";\n"           +
                                         "f = \"a \\' b\";\n"              +
                                         "g = \"\\u07F7\";"                 +
                                         "h = \"\\775\";"                   +
                                         "i = \"trailing\\\\\";"            +
                                         "j = \"\\U00FC\\U5e78\";"          +
                                         "\"key\\101\" = \"escaped key\";" +
                                         "}";

        var dict = (NSDictionary)ASCIIPropertyListParser.Parse(Encoding.ASCII.GetBytes(asciiPropertyList));

        Assert.Equal("abc \n def",  dict["a"].ToString());
        Assert.Equal("\r",          dict["b"].ToString());
        Assert.Equal("xyz\b",       dict["c"].ToString());
        Assert.Equal("\tasdf",      dict["d"].ToString());
        Assert.Equal("\\ \"",       dict["e"].ToString());
        Assert.Equal("a ' b",       dict["f"].ToString());
        Assert.Equal("\u07F7",      dict["g"].ToString());
        Assert.Equal("\u01FD",      dict["h"].ToString());
        Assert.Equal("trailing\\", dict["i"].ToString());
        Assert.Equal("\u00FC\u5E78", dict["j"].ToString());
        Assert.Equal("escaped key", dict["keyA"].ToString());
    }

    [Fact]
    public void Parse_CanHandleIncompleteEscapeSequence()
    {
        const string asciiPropertyList = "{\na = \"\\u123\";\n}";

        FormatException ex =
            Assert.Throws<FormatException>(() =>
                                               ASCIIPropertyListParser.Parse(Encoding.ASCII.GetBytes(asciiPropertyList)));

        Assert.Contains($"at {asciiPropertyList.IndexOf('\\')}.", ex.Message);
    }

    [Fact]
    public void Parse_CommentsAreNotIncludedInStrings()
    {
        var dict = (NSDictionary)ASCIIPropertyListParser.ParseString("{ a = \"b\"/* comment */; c = \"d\"// comment\n; }");

        Assert.Equal("b", dict["a"].ToString());
        Assert.Equal("d", dict["c"].ToString());
    }

    [Fact]
    public void Parse_RoundtripsNonAsciiCharacters()
    {
        var array = new NSArray(new NSString("\u00e9\u5e78\U0001F600 \\ \" \n"));

        Assert.Equal(array, ASCIIPropertyListParser.ParseString(array.ToASCIIPropertyList()));
    }

    [Fact]
    public void ParseQuotedString_UnescapesEscapeSequences() =>
        Assert.Equal("a\"b\\c\u00FC", ASCIIPropertyListParser.ParseQuotedString("a\\\"b\\\\c\\U00fc"));

    static string BuildDeeplyNestedArrayPlist(int depth, string leaf) =>
        new string('(', depth) + leaf + new string(')', depth);

    static string BuildNestedDicts(int depth)
    {
        var builder = new StringBuilder();

        for(int i = 0; i < depth; i++) builder.Append("{a=");

        builder.Append("leaf");

        for(int i = 0; i < depth; i++) builder.Append(";}");

        return builder.ToString();
    }
}
