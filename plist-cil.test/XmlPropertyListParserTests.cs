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
using System.Xml;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class XmlPropertyListParserTests
{
    /// <summary>
    ///     Verifies that an excessively (or maliciously) nested XML property list is rejected with a
    ///     <see cref="PropertyListFormatException" /> instead of overflowing the stack.
    /// </summary>
    [Fact]
    public void Parse_RejectsExcessivelyNestedStructures()
    {
        byte[] plist = Encoding.UTF8.GetBytes(BuildDeeplyNestedArrayPlist(50000));

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() => XmlPropertyListParser.Parse(plist));

        Assert.Contains("nesting depth", ex.Message);
    }

    /// <summary>
    ///     Verifies that a legitimately deeply nested XML property list within the supported depth limit can still be
    ///     parsed.
    /// </summary>
    [Fact]
    public void Parse_AllowsDeeplyNestedStructuresWithinLimit()
    {
        NSObject current = XmlPropertyListParser.Parse(Encoding.UTF8.GetBytes(BuildDeeplyNestedArrayPlist(400)));
        int      depth   = 0;

        while(current is NSArray array)
        {
            Assert.Equal(1, array.Count);
            current = array[0];
            depth++;
        }

        Assert.Equal(400,                  depth);
        Assert.Equal(new NSString("leaf"), current);
    }

    [Theory]
    [InlineData("<integer>99999999999999999999999</integer>")] // overflows a long
    [InlineData("<integer>12a</integer>")]
    [InlineData("<real>1.2.3</real>")]
    [InlineData("<date>yesterday</date>")]
    [InlineData("<data>!!!</data>")]
    [InlineData("<dict><key>a</key></dict>")] // a key without a value
    [InlineData("<array><dict><key>a</key><integer>x</integer></dict></array>")]
    public void Parse_WrapsInvalidNodesInPropertyListFormatException(string root) =>
        Assert.Throws<PropertyListFormatException>(() => XmlPropertyListParser.ParseString("<plist version=\"1.0\">" +
                                                       root + "</plist>"));

    [Fact]
    public void Parse_ReportsTheInvalidNode()
    {
        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           XmlPropertyListParser.ParseString("<plist><array><string>a</string><integer>x</integer></array></plist>"));

        Assert.Contains("/plist/array/*[2]", ex.Message);
    }

    [Theory]
    [InlineData("<html/>")]
    [InlineData("<!DOCTYPE html><html/>")]
    public void Parse_RejectsDocumentsThatAreNoPropertyLists(string document) =>
        Assert.Throws<PropertyListFormatException>(() => XmlPropertyListParser.ParseString(document));

    const string BillionLaughs = "<?xml version=\"1.0\"?>\n"                                                         +
                                 "<!DOCTYPE lolz [\n"                                                                 +
                                 " <!ENTITY lol \"lol\">\n"                                                          +
                                 " <!ELEMENT lolz (#PCDATA)>\n"                                                       +
                                 " <!ENTITY lol1 \"&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;\">\n"          +
                                 " <!ENTITY lol2 \"&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;\">\n" +
                                 " <!ENTITY lol3 \"&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;\">\n" +
                                 " <!ENTITY lol4 \"&lol3;&lol3;&lol3;&lol3;&lol3;&lol3;&lol3;&lol3;&lol3;&lol3;\">\n" +
                                 " <!ENTITY lol5 \"&lol4;&lol4;&lol4;&lol4;&lol4;&lol4;&lol4;&lol4;&lol4;&lol4;\">\n" +
                                 " <!ENTITY lol6 \"&lol5;&lol5;&lol5;&lol5;&lol5;&lol5;&lol5;&lol5;&lol5;&lol5;\">\n" +
                                 " <!ENTITY lol7 \"&lol6;&lol6;&lol6;&lol6;&lol6;&lol6;&lol6;&lol6;&lol6;&lol6;\">\n" +
                                 " <!ENTITY lol8 \"&lol7;&lol7;&lol7;&lol7;&lol7;&lol7;&lol7;&lol7;&lol7;&lol7;\">\n" +
                                 " <!ENTITY lol9 \"&lol8;&lol8;&lol8;&lol8;&lol8;&lol8;&lol8;&lol8;&lol8;&lol8;\">\n" +
                                 "]>\n"                                                                               +
                                 "<lolz>&lol9;</lolz>";

    /// <summary>The entities of a billion laughs attack must not be expanded.</summary>
    [Fact]
    public void Parse_DoesNotExpandEntities()
    {
        Assert.Throws<XmlException>(() => XmlPropertyListParser.Parse(Encoding.UTF8.GetBytes(BillionLaughs)));
        Assert.Throws<XmlException>(() => XmlPropertyListParser.ParseString(BillionLaughs));
    }

    [Fact]
    public void ParseString_IgnoresTheDocumentTypeDefinition()
    {
        const string plist = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"                                               +
                             "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://invalid.invalid/plist.dtd\">\n" +
                             "<plist version=\"1.0\"><string>a</string></plist>";

        Assert.Equal(new NSString("a"), XmlPropertyListParser.ParseString(plist));
    }

    [Theory]
    [InlineData("utf-16be")]
    [InlineData("utf-16be-bom")]
    [InlineData("utf-16le")]
    [InlineData("utf-16le-bom")]
    [InlineData("utf-32be")]
    [InlineData("utf-32be-bom")]
    [InlineData("utf-32le")]
    [InlineData("utf-32le-bom")]
    public void Parse_CanHandleUnicodeEncodings(string encoding)
    {
        var file = new FileInfo($"test-files/test-xml-{encoding}.plist");

        AssertTestXmlContent(PropertyListParser.Parse(file));
        AssertTestXmlContent(XmlPropertyListParser.Parse(file));
    }

    [Fact]
    public void Parse_CanReadFromTextReaderAndXmlDocument()
    {
        string text = File.ReadAllText("test-files/test1.plist");

        using(var reader = new StringReader(text)) AssertTestXmlContent(XmlPropertyListParser.Parse(reader), "value&B");

        var doc = new XmlDocument
        {
            XmlResolver = null
        };

        doc.Load(XmlReader.Create(new StringReader(text), new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore
        }));

        AssertTestXmlContent(XmlPropertyListParser.Parse(doc), "value&B");
    }

    static void AssertTestXmlContent(NSObject x, string valueB = "value&B \u2705")
    {
        var d = Assert.IsType<NSDictionary>(x);
        Assert.Equal(5,        d.Count);
        Assert.Equal("valueA", d["keyA"].ToString());
        Assert.Equal(valueB,   d["key&B"].ToString());
        Assert.Equal(new DateTime(2011, 11, 28, 9, 21, 30, DateTimeKind.Utc), ((NSDate)d["date"]).Date);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x04, 0x10, 0x41, 0x08, 0x20, 0x82 }, ((NSData)d["data"]).Bytes);

        var a = (NSArray)d["array"];
        Assert.Equal(4,                     a.Count);
        Assert.Equal(new NSNumber(true),    a[0]);
        Assert.Equal(new NSNumber(false),   a[1]);
        Assert.Equal(new NSNumber(87),      a[2]);
        Assert.Equal(new NSNumber(3.14159), a[3]);
    }

    /// <summary>
    ///     Builds an XML property list consisting of <paramref name="depth" /> nested arrays, each containing a single
    ///     child, with an innermost string leaf element.
    /// </summary>
    static string BuildDeeplyNestedArrayPlist(int depth)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        builder.Append("<plist version=\"1.0\">");

        for(int i = 0; i < depth; i++) builder.Append("<array>");

        builder.Append("<string>leaf</string>");

        for(int i = 0; i < depth; i++) builder.Append("</array>");

        builder.Append("</plist>");

        return builder.ToString();
    }
}
