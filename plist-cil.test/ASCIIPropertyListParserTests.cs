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
